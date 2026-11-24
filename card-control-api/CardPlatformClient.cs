using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;

namespace CardControlApi;

public sealed class CardPlatformClient
{
    private readonly HttpClient _http;

    public CardPlatformClient(HttpClient http) => _http = http;

    public Task<CardResponse> GetAsync(string cardToken, CancellationToken cancellationToken) =>
        ReadCardAsync(HttpMethod.Get, $"/cards/{Uri.EscapeDataString(cardToken)}", null, cancellationToken);

    public Task<CardResponse> LockAsync(string cardToken, string initiatingUser, CancellationToken cancellationToken) =>
        ReadCardAsync(HttpMethod.Post, $"/cards/{Uri.EscapeDataString(cardToken)}/lock",
            new ChangeRequest(initiatingUser, "partner-api"), cancellationToken);

    public Task<CardResponse> UnlockAsync(string cardToken, string initiatingUser, CancellationToken cancellationToken) =>
        ReadCardAsync(HttpMethod.Post, $"/cards/{Uri.EscapeDataString(cardToken)}/unlock",
            new ChangeRequest(initiatingUser, "partner-api"), cancellationToken);

    private async Task<CardResponse> ReadCardAsync(HttpMethod method, string path, object? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body);

        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            var card = await response.Content.ReadFromJsonAsync<CardResponse>(cancellationToken);
            return card ?? throw new InvalidOperationException("Card platform returned no card.");
        }

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        var code = problem?.Extensions.TryGetValue("code", out var value) == true
            ? value?.ToString() ?? "DownstreamError"
            : "DownstreamError";
        throw new DownstreamProblemException((int)response.StatusCode, code,
            problem?.Detail ?? "The card platform returned an error.");
    }
}
