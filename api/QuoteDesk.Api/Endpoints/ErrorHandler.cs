using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using QuoteDesk.Api.Domain;

namespace QuoteDesk.Api.Endpoints;

/// <summary>Turns known errors into clear HTTP answers. Anything else stays a 500 with no internal details.</summary>
public class ErrorHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception error, CancellationToken ct)
    {
        (int status, string? detail) = error switch
        {
            RuleException e => (422, e.Message),
            DbUpdateConcurrencyException => (409, "Someone else changed this quote. Reload it and try again."),
            _ => (0, null)
        };
        if (status == 0) return false;
        http.Response.StatusCode = status;
        return await problems.TryWriteAsync(new() { HttpContext = http, ProblemDetails = { Status = status, Detail = detail } });
    }
}
