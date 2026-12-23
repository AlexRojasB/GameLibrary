using System.Net;
using System.Net.Http.Headers;
using System.Xml;
using System.Xml.Linq;
using GameLibrary.Core.CoverUploads;
using Microsoft.Extensions.Options;

namespace GameLibrary.Api.CoverUploads;

public sealed class S3CoverStorage(HttpClient http, IOptions<CoverUploadOptions> options,
    IHostEnvironment environment, ILogger<S3CoverStorage> logger) : ICoverStorage
{
    private const int MaxMetadataBytes = 16 * 1024;
    public string? StorageNamespace => options.Value.GetStorageConfiguration(environment)?.StorageNamespace;

    // Required primary handler for the typed client. Do not attach retry/resilience or credential loggers.
    public static SocketsHttpHandler CreateHttpMessageHandler() => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.None,
        ConnectTimeout = TimeSpan.FromSeconds(15)
    };

    public Task VerifyPrivateBucketAsync(CancellationToken ct) =>
        ExecuteAsync(null, null, (_, _) => Task.FromResult(true), ct, verifyOnly: true);

    public Task WriteAsync(string storageNamespace, string objectKey, byte[] jpeg, CancellationToken ct) =>
        ExecuteAsync(storageNamespace, objectKey, async (config, token) =>
        {
            CoverStorageSafety.CheckJpeg(jpeg, jpeg.Length);
            using var request = Request(config, HttpMethod.Put, $"{config.Bucket}/{objectKey}", jpeg);
            request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Any); // Never overwrite.
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (response.StatusCode != HttpStatusCode.OK) throw CoverStorageSafety.Unavailable();
            await ReadBoundedAsync(response.Content, MaxMetadataBytes, token);
            return true;
        }, ct);

    public Task<byte[]> ReadAsync(string storageNamespace, string objectKey, int expectedBytes, CancellationToken ct) =>
        ExecuteAsync(storageNamespace, objectKey, async (config, token) =>
        {
            if (expectedBytes is < 5 or > CoverLimits.MaxOutputBytes) throw CoverStorageSafety.Unavailable();
            using var request = Request(config, HttpMethod.Get, $"{config.Bucket}/{objectKey}");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (response.StatusCode != HttpStatusCode.OK
                || !string.Equals(response.Content.Headers.ContentType?.MediaType, "image/jpeg", StringComparison.OrdinalIgnoreCase)
                || response.Content.Headers.ContentEncoding.Count != 0
                || response.Content.Headers.ContentRange is not null
                || (response.Content.Headers.ContentLength is { } length && length != expectedBytes))
                throw CoverStorageSafety.Unavailable();
            var bytes = await ReadBoundedAsync(response.Content, expectedBytes, token);
            CoverStorageSafety.CheckJpeg(bytes, expectedBytes);
            return bytes;
        }, ct);

    public Task DeleteAsync(string storageNamespace, string objectKey, CancellationToken ct) =>
        ExecuteAsync(storageNamespace, objectKey, async (config, token) =>
        {
            using var request = Request(config, HttpMethod.Delete, $"{config.Bucket}/{objectKey}");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (response.StatusCode is HttpStatusCode.OK or HttpStatusCode.NoContent)
            {
                await ReadBoundedAsync(response.Content, MaxMetadataBytes, token);
                return true;
            }
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                // A route, branch or bucket 404 is not evidence that this object was deleted.
                if (ParseXml(await ReadBoundedAsync(response.Content, MaxMetadataBytes, token)) is { Name.LocalName: "Error" } error
                    && error.Elements().Any(element => element.Name.LocalName == "Code" && element.Value == "NoSuchKey"))
                    return true;
            }
            throw CoverStorageSafety.Unavailable();
        }, ct);

    private async Task<T> ExecuteAsync<T>(string? storageNamespace, string? objectKey,
        Func<CoverStorageConfiguration, CancellationToken, Task<T>> operation, CancellationToken ct, bool verifyOnly = false)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            ct.ThrowIfCancellationRequested();
            var config = options.Value.GetStorageConfiguration(environment) ?? throw CoverStorageSafety.Unavailable();
            if (http.DefaultRequestHeaders.Authorization is not null)
                throw CoverStorageSafety.Unavailable();
            if (!verifyOnly)
                CoverStorageSafety.CheckLocator(config.StorageNamespace, storageNamespace!, objectKey!);
            await VerifyBucketAsync(config, timeout.Token);
            return await operation(config, timeout.Token);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw new OperationCanceledException(ct);
        }
        catch (Exception ex) when (ex is CoverException or HttpRequestException or IOException
            or OperationCanceledException or XmlException or InvalidOperationException)
        {
            // Do not log exceptions, provider bodies, URLs, keys or configuration values.
            logger.LogWarning("Private cover storage operation failed; check trusted namespace, bucket configuration and provider availability.");
            throw CoverStorageSafety.Unavailable();
        }
    }

    private async Task VerifyBucketAsync(CoverStorageConfiguration config, CancellationToken ct)
    {
        using var request = Request(config, HttpMethod.Get, config.Bucket + "?acl");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode != HttpStatusCode.OK) throw CoverStorageSafety.Unavailable();
        var acl = ParseXml(await ReadBoundedAsync(response.Content, MaxMetadataBytes, ct));
        // Group grantees (AllUsers, AuthenticatedUsers) are how S3 expresses public access.
        if (acl.Name.LocalName != "AccessControlPolicy"
            || !acl.Elements().Any(element => element.Name.LocalName == "AccessControlList")
            || acl.Descendants().Any(element => element.Name.LocalName == "URI"))
            throw CoverStorageSafety.Unavailable();
    }

    // XmlReader's defaults prohibit DTDs and resolve nothing external.
    private static XElement ParseXml(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var reader = XmlReader.Create(stream);
        return XElement.Load(reader);
    }

    private static HttpRequestMessage Request(CoverStorageConfiguration config, HttpMethod method, string path, byte[]? jpeg = null)
    {
        var request = new HttpRequestMessage(method, new Uri(config.BaseUri, path));
        if (jpeg is not null)
            request.Content = new ByteArrayContent(jpeg) { Headers = { ContentType = new MediaTypeHeaderValue("image/jpeg") } };
        S3RequestSigner.Sign(request, jpeg ?? [], config, DateTimeOffset.UtcNow);
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
        return request;
    }

    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, int maxBytes, CancellationToken ct)
    {
        if (content.Headers.ContentLength is { } length && (length < 0 || length > maxBytes))
            throw CoverStorageSafety.Unavailable();
        await using var stream = await content.ReadAsStreamAsync(ct);
        var buffer = new byte[maxBytes + 1];
        var count = 0;
        while (count < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(count), ct);
            if (read == 0) break;
            count += read;
        }
        if (count > maxBytes || (content.Headers.ContentLength is { } declared && declared != count))
            throw CoverStorageSafety.Unavailable();
        return buffer[..count];
    }
}
