using System.Net.Http.Json;

namespace MiniBP.Samples.Cartable.Services;

public sealed class AuthApiClient(CartableApiTransport api, CartableState state)
{
    public async Task RegisterAsync(string email, string password)
    {
        using var response = await api.PostAsJsonAsync("auth/register", new { Email = email, Password = password });
        await EnsureSuccessAsync(response);
    }

    public async Task LoginAsync(string email, string password)
    {
        using var response = await api.PostAsJsonAsync("auth/login", new { Email = email, Password = password });
        await EnsureSuccessAsync(response);

        var tokens = await response.Content.ReadFromJsonAsync<TokenResponse>()
            ?? throw new InvalidOperationException("The authentication API returned no bearer token.");
        if (string.IsNullOrWhiteSpace(tokens.AccessToken))
        {
            throw new InvalidOperationException("The authentication API returned an empty bearer token.");
        }

        state.SetAccessToken(tokens.AccessToken, tokens.RefreshToken);
        try
        {
            using var profileResponse = await api.GetAsync("auth/me");
            await EnsureSuccessAsync(profileResponse);
            var profile = await profileResponse.Content.ReadFromJsonAsync<UserProfile>()
                ?? throw new InvalidOperationException("The authentication API returned no user profile.");
            if (string.IsNullOrWhiteSpace(profile.Id))
            {
                throw new InvalidOperationException("The authentication API returned an empty user ID.");
            }

            state.SetAuthenticated(
                tokens.AccessToken,
                tokens.RefreshToken,
                profile.Id,
                profile.Email ?? email,
                profile.IsSupervisor);
        }
        catch
        {
            state.Clear();
            throw;
        }
    }

    public void Logout() => state.Clear();

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            var details = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(details)
                    ? $"The API returned HTTP {(int)response.StatusCode}."
                    : details);
        }
    }

    private sealed record TokenResponse(string TokenType, string AccessToken, int ExpiresIn, string RefreshToken);
    private sealed record UserProfile(string? Id, string? Email, bool IsSupervisor);
}
