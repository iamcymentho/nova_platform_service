using System.Text.Json;
using Platform.Shared.Errors;

namespace Platform.Api.Common;

/// <summary>
/// Reads the raw JSON body alongside the deserialized request, because section 6.2's payload_hash is
/// computed over the raw body text, not over a re-serialized model (which could reorder or reformat it).
/// </summary>
public static class RequestBodyReader
{
    public static async Task<(string rawBody, T request)> ReadAsync<T>(HttpRequest httpRequest, CancellationToken ct)
    {
        httpRequest.EnableBuffering();
        using var reader = new StreamReader(httpRequest.Body, leaveOpen: true);
        var rawBody = await reader.ReadToEndAsync(ct);
        httpRequest.Body.Position = 0;

        var request = JsonSerializer.Deserialize<T>(rawBody, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new ValidationFailedException("Request body is required.", new Dictionary<string, string[]> { ["body"] = ["Required."] });
        return (rawBody, request);
    }

    public static string RequireIdempotencyKey(HttpRequest request)
    {
        if (!request.Headers.TryGetValue("Idempotency-Key", out var value) || string.IsNullOrWhiteSpace(value) || value.ToString().Length > 255)
        {
            throw new ValidationFailedException(
                "Idempotency-Key header is required and must be at most 255 characters.",
                new Dictionary<string, string[]> { ["Idempotency-Key"] = ["Required, up to 255 characters."] });
        }
        return value.ToString();
    }
}
