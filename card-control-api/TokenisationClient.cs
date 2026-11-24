using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;

namespace CardControlApi;

public sealed class TokenisationClient
{
    private readonly HttpClient _http;

    public TokenisationClient(HttpClient http) => _http = http;

    public async Task<string> TokeniseAsync(string pan, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync("/tokens", new { pan }, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadFromJsonAsync<TokeniseResponse>(cancellationToken);
            return body?.CardToken ?? throw new InvalidOperationException("Tokenisation returned no card token.");
        }

        await ThrowProblemAsync(response, cancellationToken);
        throw new InvalidOperationException("Unreachable");
    }

    private static async Task ThrowProblemAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        var code = problem?.Extensions.TryGetValue("code", out var value) == true
            ? value?.ToString() ?? "DownstreamError"
            : "DownstreamError";
        throw new DownstreamProblemException((int)response.StatusCode, code,
            problem?.Detail ?? "A downstream service returned an error.");
    }
}
