using Amazon.S3;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuoteDesk.Api.Data;
using QuoteDesk.Api.Documents;
using QuoteDesk.Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

if (!builder.Environment.IsDevelopment()) builder.Logging.ClearProviders().AddJsonConsole(); // CloudWatch can search JSON fields

builder.Services.AddDbContext<QuoteDb>((services, options) =>
{
    var c = services.GetRequiredService<IConfiguration>();
    var connection = new NpgsqlConnectionStringBuilder(c.GetConnectionString("Quotes"));
    if (c["Database:Password"] is { Length: > 0 } password) connection.Password = password; // injected from Secrets Manager on AWS
    options.UseNpgsql(connection.ConnectionString);
});

if (config["Documents:Bucket"] is { Length: > 0 } bucket)
{
    builder.Services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client());
    builder.Services.AddSingleton<IDocumentStore>(s => new S3DocumentStore(s.GetRequiredService<IAmazonS3>(), bucket));
}
else builder.Services.AddSingleton<IDocumentStore>(new LocalDocumentStore(Path.Combine(builder.Environment.ContentRootPath, "documents")));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ErrorHandler>();
builder.Services.AddHealthChecks();

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapHealthChecks("/health");
app.MapQuotes();

if (config.GetValue<bool>("Database:MigrateOnStart"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<QuoteDb>().Database.MigrateAsync();
}
app.Run();

public partial class Program; // lets the tests start the real application
