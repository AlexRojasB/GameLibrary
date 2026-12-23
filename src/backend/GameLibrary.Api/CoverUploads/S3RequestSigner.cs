using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace GameLibrary.Api.CoverUploads;

/// <summary>
/// AWS Signature Version 4 for the few S3 requests covers need. It covers only what
/// <see cref="S3CoverStorage"/> sends: paths made of unreserved characters and at most
/// one query parameter without a value.
/// </summary>
internal static class S3RequestSigner
{
    private const string SignedHeaders = "host;x-amz-content-sha256;x-amz-date";

    internal static void Sign(HttpRequestMessage request, byte[] body, CoverStorageConfiguration config, DateTimeOffset now)
    {
        var uri = request.RequestUri!;
        var timestamp = now.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var date = timestamp[..8];
        var bodyHash = Hex(SHA256.HashData(body));
        var query = uri.Query.Length == 0 ? "" : uri.Query[1..] + "=";
        var canonical = string.Join('\n', request.Method.Method, uri.AbsolutePath, query,
            "host:" + uri.Authority, "x-amz-content-sha256:" + bodyHash, "x-amz-date:" + timestamp, "",
            SignedHeaders, bodyHash);
        var scope = $"{date}/{config.Region}/s3/aws4_request";
        var toSign = string.Join('\n', "AWS4-HMAC-SHA256", timestamp, scope, Hex(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))));

        var key = Encoding.UTF8.GetBytes("AWS4" + config.SecretAccessKey);
        foreach (var part in new[] { date, config.Region, "s3", "aws4_request" })
            key = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(part));
        var signature = Hex(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(toSign)));

        request.Headers.Add("x-amz-content-sha256", bodyHash);
        request.Headers.Add("x-amz-date", timestamp);
        request.Headers.TryAddWithoutValidation("Authorization",
            $"AWS4-HMAC-SHA256 Credential={config.AccessKeyId}/{scope}, SignedHeaders={SignedHeaders}, Signature={signature}");
    }

    private static string Hex(byte[] bytes) => Convert.ToHexStringLower(bytes);
}
