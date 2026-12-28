namespace QuoteDesk.Api.Domain;

public enum QuoteStatus { Draft, AwaitingApproval, Approved, Rejected }

/// <summary>A business rule was broken. The API turns this into a 422 response.</summary>
public class RuleException(string message) : Exception(message);

/// <summary>
/// A sales quote. Every status change goes through a method here, so no caller can skip a rule.
/// </summary>
public class Quote
{
    /// <summary>Up to this discount the seller decides alone.</summary>
    public const decimal SellerDiscountLimit = 5m;
    /// <summary>Above this discount nobody can approve.</summary>
    public const decimal MaxDiscount = 15m;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public int Number { get; private set; }
    public string Customer { get; private set; } = "";
    public decimal DiscountPercent { get; private set; }
    public QuoteStatus Status { get; private set; } = QuoteStatus.Draft;
    public string? RejectionReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    /// <summary>PostgreSQL's xmin column: it changes on every update and detects concurrent edits.</summary>
    public uint Version { get; private set; }

    private readonly List<QuoteItem> _items = [];
    public IReadOnlyList<QuoteItem> Items => _items;

    public decimal Subtotal => _items.Sum(i => i.UnitPrice * i.Quantity);
    public decimal Total => Math.Round(Subtotal * (1 - DiscountPercent / 100m), 2, MidpointRounding.AwayFromZero);

    private Quote() { } // used by EF Core

    public Quote(string customer, decimal discountPercent, IEnumerable<QuoteItem> items, DateTimeOffset now)
    {
        CreatedAt = now;
        Edit(customer, discountPercent, items);
    }

    public void Edit(string customer, decimal discountPercent, IEnumerable<QuoteItem> items)
    {
        Require(QuoteStatus.Draft, "edited");
        if (string.IsNullOrWhiteSpace(customer)) throw new RuleException("Customer is required.");
        if (discountPercent is < 0 or > MaxDiscount) throw new RuleException($"Discount must be between 0% and {MaxDiscount}%.");
        var list = items.ToList();
        if (list.Count == 0) throw new RuleException("A quote needs at least one truck.");

        Customer = customer.Trim();
        DiscountPercent = discountPercent;
        _items.Clear();
        _items.AddRange(list);
    }

    /// <summary>Small discounts are approved at once; larger ones wait for a manager.</summary>
    public void Submit()
    {
        Require(QuoteStatus.Draft, "submitted");
        Status = DiscountPercent <= SellerDiscountLimit ? QuoteStatus.Approved : QuoteStatus.AwaitingApproval;
    }

    public void Approve()
    {
        Require(QuoteStatus.AwaitingApproval, "approved");
        Status = QuoteStatus.Approved;
    }

    public void Reject(string reason)
    {
        Require(QuoteStatus.AwaitingApproval, "rejected");
        if (string.IsNullOrWhiteSpace(reason)) throw new RuleException("A rejection needs a reason.");
        Status = QuoteStatus.Rejected;
        RejectionReason = reason.Trim();
    }

    private void Require(QuoteStatus expected, string action)
    {
        if (Status != expected) throw new RuleException($"A quote in status {Status} cannot be {action}.");
    }
}

/// <summary>One line. Name and price are copied from the catalogue, so later price changes do not alter old quotes.</summary>
public class QuoteItem
{
    public int Id { get; private set; }
    public int TruckModelId { get; private set; }
    public string ModelName { get; private set; } = "";
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }

    private QuoteItem() { }

    public QuoteItem(TruckModel model, int quantity)
    {
        if (quantity is < 1 or > 500) throw new RuleException("Quantity must be between 1 and 500.");
        (TruckModelId, ModelName, UnitPrice, Quantity) = (model.Id, model.Name, model.Price, quantity);
    }
}

public class TruckModel
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public decimal Price { get; init; }
}
