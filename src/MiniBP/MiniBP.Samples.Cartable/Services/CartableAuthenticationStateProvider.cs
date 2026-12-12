using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace MiniBP.Samples.Cartable.Services;

public sealed class CartableAuthenticationStateProvider : AuthenticationStateProvider, IDisposable
{
    private readonly CartableState _state;

    public CartableAuthenticationStateProvider(CartableState state)
    {
        _state = state;
        _state.Changed += OnStateChanged;
    }

    public override Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (!_state.IsAuthenticated)
        {
            return Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity())));
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, _state.UserId!),
            new(ClaimTypes.Name, _state.Email ?? _state.UserId!)
        };
        if (_state.IsSupervisor)
        {
            claims.Add(new Claim(ClaimTypes.Role, "Supervisor"));
        }
        else
        {
            claims.Add(new Claim(ClaimTypes.Role, "User"));
        }

        return Task.FromResult(new AuthenticationState(
            new ClaimsPrincipal(new ClaimsIdentity(claims, "MiniBP.Bearer"))));
    }

    public void Dispose() => _state.Changed -= OnStateChanged;

    private void OnStateChanged() =>
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
}
