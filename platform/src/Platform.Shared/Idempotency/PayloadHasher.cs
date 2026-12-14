using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Platform.Shared.Idempotency;

/// <summary>
/// Section 6.2: payload_hash is SHA-256 over a canonical JSON of the request body - sorted keys, no whitespace.
/// </summary>
public static class PayloadHasher
{
    public static string ComputeHashHex(string rawJsonBody)
    {
        var canonical = Canonicalize(JsonNode.Parse(rawJsonBody));
        var bytes = Encoding.UTF8.GetBytes(canonical);
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private static string Canonicalize(JsonNode? node) => node switch
    {
        JsonObject obj => "{" + string.Join(",", obj.OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => $"{JsonSerializer.Serialize(kv.Key)}:{Canonicalize(kv.Value)}")) + "}",
        JsonArray arr => "[" + string.Join(",", arr.Select(Canonicalize)) + "]",
        JsonValue => node.ToJsonString(),
        null => "null",
        _ => node.ToJsonString()
    };
}
