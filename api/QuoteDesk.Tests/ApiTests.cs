using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using QuoteDesk.Api.Data;
using QuoteDesk.Api.Endpoints;

namespace QuoteDesk.Tests;

/// <summary>Starts the real API against a real PostgreSQL, in a database created for this run.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _server = Environment.GetEnvironmentVariable("TEST_DB") ?? "Host=localhost;Port=5544;Username=quotes;Password=local-only";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Quotes", $"{_server};Database=test_{Guid.NewGuid():N}");
        builder.UseSetting("Database:MigrateOnStart", "true");
        builder.UseContentRoot(Directory.CreateTempSubdirectory("quotedesk-").FullName);
    }

    public override async ValueTask DisposeAsync()
    {
        using (var scope = Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<QuoteDb>().Database.EnsureDeletedAsync();
        await base.DisposeAsync();
    }
}

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _http = factory.CreateClient();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<QuoteView> Create(decimal discount, int modelId = 2) =>
        await Read(await _http.PostAsJsonAsync("/api/quotes", new QuoteInput("Transportes Exemplo", discount, [new(modelId, 2)], null), Ct), HttpStatusCode.Created);

    private Task<HttpResponseMessage> Act(QuoteView q, string action, string? reason = null) =>
        _http.PostAsJsonAsync($"/api/quotes/{q.Id}/{action}", new ActionInput(q.Version, reason), Ct);

    private static async Task<QuoteView> Read(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<QuoteView>(Ct))!;
    }

    [Fact]
    public async Task Large_discount_waits_for_approval_and_then_has_a_proposal()
    {
        var quote = await Read(await Act(await Create(10), "submit"));
        Assert.Equal("AwaitingApproval", quote.Status);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"/api/quotes/{quote.Id}/proposal", Ct)).StatusCode);

        quote = await Read(await Act(quote, "approve"));
        Assert.Equal("Approved", quote.Status);
        Assert.Contains("1.404.000,00", await _http.GetStringAsync($"/api/quotes/{quote.Id}/proposal", Ct));
    }

    [Fact]
    public async Task The_second_person_to_save_gets_a_conflict()
    {
        var opened = await Create(0);
        QuoteInput Edit(string customer, int quantity) => new(customer, 0, [new(1, quantity)], opened.Version);

        await Read(await _http.PutAsJsonAsync($"/api/quotes/{opened.Id}", Edit("Transportes Exemplo", 7), Ct)); // only the items changed
        var second = await _http.PutAsJsonAsync($"/api/quotes/{opened.Id}", Edit("Second", 9), Ct);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var saved = await _http.GetFromJsonAsync<QuoteView>($"/api/quotes/{opened.Id}", Ct);
        Assert.Equal(7, Assert.Single(saved!.Items).Quantity);
    }

    [Fact]
    public async Task Broken_rules_return_422_with_the_reason()
    {
        var response = await _http.PostAsJsonAsync("/api/quotes", new QuoteInput("X", 40, [new(1, 1)], null), Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("Discount must be between", await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _http.PostAsJsonAsync("/api/quotes", new QuoteInput("X", 0, [new(99, 1)], null), Ct)).StatusCode);
    }

    [Fact]
    public async Task List_filters_by_status_and_report_adds_up()
    {
        await Read(await Act(await Read(await Act(await Create(12), "submit")), "reject", "Margin too low"));
        var list = await _http.GetFromJsonAsync<Page<QuoteRow>>("/api/quotes?status=Rejected", Ct);
        Assert.All(list!.Items, r => Assert.Equal("Rejected", r.Status));
        var report = await _http.GetFromJsonAsync<List<StatusSummary>>("/api/reports/by-status", Ct);
        Assert.Equal(list.Items.Sum(r => r.Total), report!.Single(r => r.Status == "Rejected").Total);
    }

    [Fact]
    public async Task Unknown_quote_is_404_and_health_is_ok()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"/api/quotes/{Guid.NewGuid()}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync("/health", Ct)).StatusCode);
    }
}
