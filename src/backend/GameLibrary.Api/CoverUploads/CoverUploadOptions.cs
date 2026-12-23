using System.Net;

namespace GameLibrary.Api.CoverUploads;

public sealed class CoverUploadOptions
{
    public bool Enabled { get; set; }
    public string? StorageBaseUrl { get; set; }
    public string StorageRegion { get; set; } = "us-east-2";
    public string? StorageAccessKeyId { get; set; }
    public string? StorageSecretAccessKey { get; set; }
    public string Bucket { get; set; } = "game-covers";
    public bool AllowLocalHttp { get; set; }

    internal CoverStorageConfiguration? GetStorageConfiguration(IHostEnvironment environment)
    {
        var value = StorageBaseUrl;
        if (Bucket != "game-covers" || string.IsNullOrWhiteSpace(value) || value.Length > 900
            || value.Any(char.IsWhiteSpace) || value.IndexOfAny(['?', '#', '\\', '%']) >= 0
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo) || string.IsNullOrEmpty(uri.Host))
            return null;

        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            if (uri.Scheme != Uri.UriSchemeHttp || !AllowLocalHttp
                || !(environment.IsDevelopment() || environment.IsEnvironment("Test"))
                || !IPAddress.TryParse(uri.Host.Trim('[', ']'), out var address)
                || !IPAddress.IsLoopback(address)
                // Reject names and alternate numeric spellings normalized by System.Uri.
                || !value.StartsWith("http://" + uri.Authority, StringComparison.OrdinalIgnoreCase))
                return null;
        }

        var authorityEnd = value.IndexOf('/', value.IndexOf("://", StringComparison.Ordinal) + 3);
        var path = authorityEnd < 0 ? "" : value[authorityEnd..].TrimEnd('/');
        if (path.Split('/').Skip(1).Any(segment => segment.Length == 0 || segment is "." or ".."
            || segment.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_' and not '.')))
            return null;

        if (!IsToken(StorageRegion, 64) || !IsToken(StorageAccessKeyId, 256) || !IsToken(StorageSecretAccessKey, 256)
            || value.Contains(StorageSecretAccessKey!, StringComparison.Ordinal))
            return null;

        var baseUri = new Uri(uri.GetLeftPart(UriPartial.Authority) + path + "/");
        return new CoverStorageConfiguration(baseUri, baseUri.AbsoluteUri + Bucket, Bucket,
            StorageRegion, StorageAccessKeyId!, StorageSecretAccessKey!);
    }

    private static bool IsToken(string? value, int maxLength) =>
        !string.IsNullOrEmpty(value) && value.Length <= maxLength
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
}

// Not a record: generated ToString output must never include a credential.
internal sealed class CoverStorageConfiguration(Uri baseUri, string storageNamespace, string bucket,
    string region, string accessKeyId, string secretAccessKey)
{
    internal Uri BaseUri { get; } = baseUri;
    internal string StorageNamespace { get; } = storageNamespace;
    internal string Bucket { get; } = bucket;
    internal string Region { get; } = region;
    internal string AccessKeyId { get; } = accessKeyId;
    internal string SecretAccessKey { get; } = secretAccessKey;
}
