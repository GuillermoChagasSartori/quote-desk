using System.Globalization;
using System.Net;
using QuoteDesk.Api.Domain;

namespace QuoteDesk.Api.Documents;

public static class Proposal
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    public static string Key(Quote q) => $"proposals/{q.Id}.html";

    /// <summary>User text is encoded, so a customer name can never inject HTML into the document.</summary>
    public static string Render(Quote q)
    {
        var rows = string.Concat(q.Items.Select(i =>
            $"<tr><td>{WebUtility.HtmlEncode(i.ModelName)}</td><td>{i.Quantity}</td><td>{Money(i.UnitPrice)}</td><td>{Money(i.UnitPrice * i.Quantity)}</td></tr>"));
        return $"""
            <!doctype html><html lang="en"><meta charset="utf-8"><title>Proposal {q.Number}</title>
            <style>body{"{"}font:16px system-ui;max-width:720px;margin:40px auto{"}"}td,th{"{"}padding:8px;text-align:left;border-bottom:1px solid #ccc{"}"}table{"{"}width:100%{"}"}</style>
            <h1>Proposal {q.Number}</h1><p>Customer: {WebUtility.HtmlEncode(q.Customer)}</p>
            <table><tr><th>Truck</th><th>Qty</th><th>Unit price</th><th>Amount</th></tr>{rows}</table>
            <p>Discount: {q.DiscountPercent.ToString("0.##", Br)}%</p><p><strong>Total: {Money(q.Total)}</strong></p></html>
            """;
    }

    private static string Money(decimal value) => "R$ " + value.ToString("N2", Br);
}
