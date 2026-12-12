using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MiniBP.Samples.Cartable.Services;

public sealed class CartableApiTransport(HttpClient http, CartableState state)
{
    public Task<HttpResponseMessage> GetAsync(string uri) =>
        SendAsync(() => new HttpRequestMessage(HttpMethod.Get, uri));

    public Task<HttpResponseMessage> PostAsJsonAsync<T>(string uri, T body) =>
        SendAsync(() => new HttpRequestMessage(HttpMethod.Post, uri) {
            Content = JsonContent.Create(body)
        });

    public Task<HttpResponseMessage> PostAsync(string uri) =>
        SendAsync(() => new HttpRequestMessage(HttpMethod.Post, uri));

    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> createRequest)
    {
        var accessToken = state.AccessToken;
        var response = await SendWithTokenAsync(createRequest, accessToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized
            || string.IsNullOrWhiteSpace(state.RefreshToken)
            || !await RefreshAsync(accessToken))
        {
            return response;
        }

        response.Dispose();
        return await SendWithTokenAsync(createRequest, state.AccessToken);
    }

    private async Task<HttpResponseMessage> SendWithTokenAsync(
        Func<HttpRequestMessage> createRequest,
        string? accessToken)
    {
        using var request = createRequest();
        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return await http.SendAsync(request);
    }

    private async Task<bool> RefreshAsync(string? expiredAccessToken)
    {
        await _refreshLock.WaitAsync();
        try
        {
            if (!string.Equals(state.AccessToken, expiredAccessToken, StringComparison.Ordinal))
            {
                return !string.IsNullOrWhiteSpace(state.AccessToken);
            }

            if (string.IsNullOrWhiteSpace(state.RefreshToken))
            {
                return false;
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, "auth/refresh") {
                Content = JsonContent.Create(new { RefreshToken = state.RefreshToken })
            };
            using var response = await http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                state.Clear();
                return false;
            }

            var tokens = await response.Content.ReadFromJsonAsync<TokenResponse>();
            if (tokens is null
                || string.IsNullOrWhiteSpace(tokens.AccessToken)
                || string.IsNullOrWhiteSpace(tokens.RefreshToken))
            {
                state.Clear();
                return false;
            }

            state.SetAccessToken(tokens.AccessToken, tokens.RefreshToken);
            return true;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private sealed record TokenResponse(string TokenType, string AccessToken, int ExpiresIn, string RefreshToken);
}
