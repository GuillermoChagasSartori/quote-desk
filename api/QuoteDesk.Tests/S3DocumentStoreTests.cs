using Amazon.Runtime;
using Amazon.S3;
using QuoteDesk.Api.Documents;

namespace QuoteDesk.Tests;

/// <summary>Runs the real AWS SDK against Moto, an S3 emulator. Skipped when S3_ENDPOINT is not set.</summary>
public class S3DocumentStoreTests
{
    [Fact]
    public async Task Saves_reads_and_reports_a_missing_document()
    {
        var endpoint = Environment.GetEnvironmentVariable("S3_ENDPOINT");
        Assert.SkipWhen(string.IsNullOrEmpty(endpoint), "S3_ENDPOINT is not set");
        using var s3 = new AmazonS3Client(new BasicAWSCredentials("test", "test"),
            new AmazonS3Config { ServiceURL = endpoint, ForcePathStyle = true, AuthenticationRegion = "us-east-1" });
        var bucket = $"docs-{Guid.NewGuid():N}";
        await s3.PutBucketAsync(bucket, TestContext.Current.CancellationToken);
        var store = new S3DocumentStore(s3, bucket);

        await store.SaveAsync("proposals/a.html", "<p>olá</p>", CancellationToken.None);

        Assert.Equal("<p>olá</p>", await store.ReadAsync("proposals/a.html", CancellationToken.None));
        Assert.Null(await store.ReadAsync("proposals/missing.html", CancellationToken.None));
    }
}
