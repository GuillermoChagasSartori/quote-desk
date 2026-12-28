using Microsoft.EntityFrameworkCore;
using QuoteDesk.Api.Data;
using QuoteDesk.Api.Documents;
using QuoteDesk.Api.Domain;

namespace QuoteDesk.Api.Endpoints;

public record ItemInput(int ModelId, int Quantity);
public record QuoteInput(string Customer, decimal DiscountPercent, List<ItemInput> Items, uint? Version);
public record ActionInput(uint Version, string? Reason);
public record ItemView(int ModelId, string ModelName, decimal UnitPrice, int Quantity);
public record QuoteView(Guid Id, int Number, string Customer, decimal DiscountPercent, string Status, string? RejectionReason,
    DateTimeOffset CreatedAt, decimal Subtotal, decimal Total, uint Version, IEnumerable<ItemView> Items);
public record QuoteRow(Guid Id, int Number, string Customer, string Status, decimal Total);
public record Page<T>(IEnumerable<T> Items, int Total);
public record StatusSummary(string Status, int Quotes, decimal Total);

public static class QuoteEndpoints
{
    private const int PageSize = 20;

    public static void MapQuotes(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/models", (QuoteDb db, CancellationToken ct) => db.Models.AsNoTracking().OrderBy(m => m.Id).ToListAsync(ct));
        api.MapGet("/quotes", List);
        api.MapGet("/quotes/{id:guid}", async (Guid id, QuoteDb db, CancellationToken ct) =>
            await Find(db, id, ct) is { } q ? Results.Ok(View(q)) : Results.NotFound());
        api.MapPost("/quotes", Create);
        api.MapPut("/quotes/{id:guid}", Update);
        api.MapPost("/quotes/{id:guid}/submit", (Guid id, ActionInput input, QuoteDb db, IDocumentStore docs, CancellationToken ct) =>
            Change(id, input.Version, q => q.Submit(), db, docs, ct));
        api.MapPost("/quotes/{id:guid}/approve", (Guid id, ActionInput input, QuoteDb db, IDocumentStore docs, CancellationToken ct) =>
            Change(id, input.Version, q => q.Approve(), db, docs, ct));
        api.MapPost("/quotes/{id:guid}/reject", (Guid id, ActionInput input, QuoteDb db, IDocumentStore docs, CancellationToken ct) =>
            Change(id, input.Version, q => q.Reject(input.Reason ?? ""), db, docs, ct));
        api.MapGet("/quotes/{id:guid}/proposal", ReadProposal);
        api.MapGet("/reports/by-status", Report);
    }

    private static async Task<IResult> List(QuoteDb db, CancellationToken ct, QuoteStatus? status = null, int page = 1)
    {
        if (page < 1) return Results.Problem("Page starts at 1.", statusCode: 400);
        var query = db.Quotes.AsNoTracking().Where(q => status == null || q.Status == status);
        var total = await query.CountAsync(ct);
        var quotes = await query.OrderByDescending(q => q.Number).Skip((page - 1) * PageSize).Take(PageSize).Include(q => q.Items).ToListAsync(ct);
        return Results.Ok(new Page<QuoteRow>(quotes.Select(q => new QuoteRow(q.Id, q.Number, q.Customer, q.Status.ToString(), q.Total)), total));
    }

    private static async Task<IResult> Create(QuoteInput input, QuoteDb db, TimeProvider clock, CancellationToken ct)
    {
        var quote = new Quote(input.Customer, input.DiscountPercent, await BuildItems(input, db, ct), clock.GetUtcNow());
        db.Quotes.Add(quote);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/quotes/{quote.Id}", View(quote));
    }

    private static async Task<IResult> Update(Guid id, QuoteInput input, QuoteDb db, IDocumentStore docs, CancellationToken ct)
    {
        if (input.Version is null) return Results.Problem("Version is required.", statusCode: 400);
        var items = await BuildItems(input, db, ct);
        return await Change(id, input.Version.Value, q => q.Edit(input.Customer, input.DiscountPercent, items), db, docs, ct);
    }

    /// <summary>Loads, applies one domain action and saves, refusing the change if someone else saved first.</summary>
    private static async Task<IResult> Change(Guid id, uint version, Action<Quote> action, QuoteDb db, IDocumentStore docs, CancellationToken ct)
    {
        if (await Find(db, id, ct) is not { } quote) return Results.NotFound();
        // Compare with the version the user was looking at, not the one just read.
        db.Entry(quote).Property(q => q.Version).OriginalValue = version;
        db.Entry(quote).Property(q => q.Customer).IsModified = true; // updates the row even if only the items changed
        action(quote);

        // The document goes first: if the save fails, an unused file is harmless.
        // The other order could leave an approved quote without its proposal.
        if (quote.Status == QuoteStatus.Approved) await docs.SaveAsync(Proposal.Key(quote), Proposal.Render(quote), ct);
        await db.SaveChangesAsync(ct);
        return Results.Ok(View(quote));
    }

    private static async Task<IResult> ReadProposal(Guid id, QuoteDb db, IDocumentStore docs, CancellationToken ct)
    {
        if (await Find(db, id, ct) is not { Status: QuoteStatus.Approved } quote) return Results.NotFound();
        return await docs.ReadAsync(Proposal.Key(quote), ct) is { } html ? Results.Content(html, "text/html; charset=utf-8") : Results.NotFound();
    }

    /// <summary>Written in SQL on purpose: grouping and summing belongs in the database.</summary>
    private static Task<List<StatusSummary>> Report(QuoteDb db, CancellationToken ct) => db.Database.SqlQuery<StatusSummary>($"""
        SELECT t."Status", COUNT(*)::int AS "Quotes", SUM(t.total) AS "Total"
        FROM (
            SELECT q."Id", q."Status", ROUND(SUM(i."UnitPrice" * i."Quantity") * (1 - q."DiscountPercent" / 100), 2) AS total
            FROM "Quotes" q
            JOIN "QuoteItems" i ON i."QuoteId" = q."Id"
            GROUP BY q."Id"
        ) t
        GROUP BY t."Status"
        ORDER BY t."Status"
        """).ToListAsync(ct);

    private static async Task<List<QuoteItem>> BuildItems(QuoteInput input, QuoteDb db, CancellationToken ct)
    {
        var wanted = input.Items ?? [];
        var ids = wanted.Select(i => i.ModelId).ToList();
        var models = await db.Models.AsNoTracking().Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct);
        return wanted.Select(i => models.TryGetValue(i.ModelId, out var model)
            ? new QuoteItem(model, i.Quantity) : throw new RuleException($"Truck model {i.ModelId} does not exist.")).ToList();
    }

    private static Task<Quote?> Find(QuoteDb db, Guid id, CancellationToken ct) =>
        db.Quotes.Include(q => q.Items).FirstOrDefaultAsync(q => q.Id == id, ct);

    private static QuoteView View(Quote q) => new(q.Id, q.Number, q.Customer, q.DiscountPercent, q.Status.ToString(), q.RejectionReason,
        q.CreatedAt, q.Subtotal, q.Total, q.Version, q.Items.Select(i => new ItemView(i.TruckModelId, i.ModelName, i.UnitPrice, i.Quantity)));
}
