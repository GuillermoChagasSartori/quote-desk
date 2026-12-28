using QuoteDesk.Api.Documents;
using QuoteDesk.Api.Domain;

namespace QuoteDesk.Tests;

public class QuoteTests
{
    private static readonly TruckModel Truck = new() { Id = 1, Name = "Urban 4x2", Price = 420_000m };
    private static Quote Make(decimal discount = 0, int quantity = 1, string customer = "Transportes Exemplo") =>
        new(customer, discount, [new QuoteItem(Truck, quantity)], DateTimeOffset.UnixEpoch);

    [Theory]
    [InlineData(0, QuoteStatus.Approved)]
    [InlineData(5, QuoteStatus.Approved)]
    [InlineData(5.01, QuoteStatus.AwaitingApproval)]
    [InlineData(15, QuoteStatus.AwaitingApproval)]
    public void Discount_decides_who_approves(decimal discount, QuoteStatus expected)
    {
        var quote = Make(discount);
        quote.Submit();
        Assert.Equal(expected, quote.Status);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(15.01)]
    public void Discount_outside_the_limits_is_refused(decimal discount) => Assert.Throws<RuleException>(() => Make(discount));

    [Fact]
    public void Total_applies_the_discount_to_the_whole_quote()
    {
        var quote = Make(discount: 7.5m, quantity: 3);
        Assert.Equal(1_260_000m, quote.Subtotal);
        Assert.Equal(1_165_500m, quote.Total);
    }

    [Fact]
    public void A_submitted_quote_cannot_be_edited()
    {
        var quote = Make();
        quote.Submit();
        Assert.Throws<RuleException>(() => quote.Edit("Other", 0, [new QuoteItem(Truck, 1)]));
    }

    [Fact]
    public void A_rejection_needs_a_reason()
    {
        var quote = Make(10);
        quote.Submit();
        Assert.Throws<RuleException>(() => quote.Reject(" "));
        Assert.Equal(QuoteStatus.AwaitingApproval, quote.Status);
    }

    [Fact]
    public void The_proposal_encodes_customer_text() =>
        Assert.DoesNotContain("<script>", Proposal.Render(Make(customer: "<script>alert(1)</script>")));
}
