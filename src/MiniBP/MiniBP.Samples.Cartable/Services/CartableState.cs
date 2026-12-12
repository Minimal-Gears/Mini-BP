namespace MiniBP.Samples.Cartable.Services;

public sealed class CartableState
{
    public string? AccessToken { get; private set; }
    public string? RefreshToken { get; private set; }
    public string? UserId { get; private set; }
    public string? Email { get; private set; }
    public bool IsSupervisor { get; private set; }
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(AccessToken) && !string.IsNullOrWhiteSpace(UserId);

    public event Action? Changed;

    public void SetAccessToken(string accessToken, string refreshToken)
    {
        AccessToken = accessToken;
        RefreshToken = refreshToken;
    }

    public void SetAuthenticated(
        string accessToken,
        string refreshToken,
        string userId,
        string email,
        bool isSupervisor)
    {
        AccessToken = accessToken;
        RefreshToken = refreshToken;
        UserId = userId;
        Email = email;
        IsSupervisor = isSupervisor;
        Changed?.Invoke();
    }

    public void Clear()
    {
        AccessToken = null;
        RefreshToken = null;
        UserId = null;
        Email = null;
        IsSupervisor = false;
        Changed?.Invoke();
    }
}
