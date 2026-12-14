using System.Net.Http.Json;
using System.Text.Json;
using NovaWallet.Infrastructure.Contracts;

namespace NovaWallet.Infrastructure;

public sealed class PlatformLedgerClient(HttpClient httpClient) : IPlatformLedgerClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<CreateWalletResponse> CreateWalletAsync(CreateWalletRequest request, CancellationToken ct)
    {
        using var response = await httpClient.PostAsJsonAsync("/v1/wallets", request, JsonOptions, ct);
        await ThrowIfErrorAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<CreateWalletResponse>(JsonOptions, ct))!;
    }

    public async Task<WalletBalanceResponse> GetBalanceAsync(Guid walletId, CancellationToken ct)
    {
        using var response = await httpClient.GetAsync($"/v1/wallets/{walletId}/balance", ct);
        await ThrowIfErrorAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<WalletBalanceResponse>(JsonOptions, ct))!;
    }

    public async Task<(TransferResponse, bool)> CreditAsync(Guid walletId, CreditWalletRequest request, string idempotencyKey, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, $"/v1/wallets/{walletId}/credit")
        {
            Content = JsonContent.Create(request, options: JsonOptions)
        };
        message.Headers.Add("Idempotency-Key", idempotencyKey);
        using var response = await httpClient.SendAsync(message, ct);
        await ThrowIfErrorAsync(response, ct);
        var body = (await response.Content.ReadFromJsonAsync<TransferResponse>(JsonOptions, ct))!;
        return (body, response.Headers.Contains("Idempotent-Replayed"));
    }

    public async Task<(TransferResponse, bool)> TransferAsync(TransferRequest request, string idempotencyKey, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/v1/transfers")
        {
            Content = JsonContent.Create(request, options: JsonOptions)
        };
        message.Headers.Add("Idempotency-Key", idempotencyKey);
        using var response = await httpClient.SendAsync(message, ct);
        await ThrowIfErrorAsync(response, ct);
        var body = (await response.Content.ReadFromJsonAsync<TransferResponse>(JsonOptions, ct))!;
        return (body, response.Headers.Contains("Idempotent-Replayed"));
    }

    public async Task<StatementResponse> GetStatementAsync(Guid walletId, string? cursor, int pageSize, CancellationToken ct)
    {
        var query = cursor is null ? $"pageSize={pageSize}" : $"pageSize={pageSize}&cursor={Uri.EscapeDataString(cursor)}";
        using var response = await httpClient.GetAsync($"/v1/wallets/{walletId}/statement?{query}", ct);
        await ThrowIfErrorAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<StatementResponse>(JsonOptions, ct))!;
    }

    private static async Task ThrowIfErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
            return;

        string problemType = "internal-error";
        string title = $"The platform returned {(int)response.StatusCode}.";
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (problem.TryGetProperty("type", out var typeProp))
                problemType = typeProp.GetString()?.Split('/')[^1] ?? problemType;
            if (problem.TryGetProperty("title", out var titleProp))
                title = titleProp.GetString() ?? title;
        }
        catch (JsonException)
        {
            // Body wasn't Problem Details JSON (e.g. the platform is down and a proxy returned HTML) - fall back to the status line.
        }

        int? retryAfter = response.Headers.RetryAfter?.Delta?.Seconds;
        throw new PlatformApiException((int)response.StatusCode, problemType, title, retryAfter);
    }
}
