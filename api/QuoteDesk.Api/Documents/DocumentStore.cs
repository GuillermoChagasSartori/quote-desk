using Amazon.S3;
using Amazon.S3.Model;

namespace QuoteDesk.Api.Documents;

/// <summary>Where approved proposals are kept. The rest of the code does not know which one is in use.</summary>
public interface IDocumentStore
{
    Task SaveAsync(string key, string html, CancellationToken ct);
    Task<string?> ReadAsync(string key, CancellationToken ct);
}

/// <summary>Used on AWS. Credentials come from the task's IAM role, never from configuration.</summary>
public class S3DocumentStore(IAmazonS3 s3, string bucket) : IDocumentStore
{
    public Task SaveAsync(string key, string html, CancellationToken ct) => s3.PutObjectAsync(
        new PutObjectRequest { BucketName = bucket, Key = key, ContentBody = html, ContentType = "text/html; charset=utf-8" }, ct);

    public async Task<string?> ReadAsync(string key, CancellationToken ct)
    {
        try
        {
            using var response = await s3.GetObjectAsync(bucket, key, ct);
            using var reader = new StreamReader(response.ResponseStream);
            return await reader.ReadToEndAsync(ct);
        }
        catch (AmazonS3Exception e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound) { return null; }
    }
}

/// <summary>Used on a developer's machine: no AWS account needed.</summary>
public class LocalDocumentStore(string folder) : IDocumentStore
{
    public async Task SaveAsync(string key, string html, CancellationToken ct)
    {
        var path = Path.Combine(folder, key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, html, ct);
    }

    public async Task<string?> ReadAsync(string key, CancellationToken ct)
    {
        var path = Path.Combine(folder, key);
        return File.Exists(path) ? await File.ReadAllTextAsync(path, ct) : null;
    }
}
