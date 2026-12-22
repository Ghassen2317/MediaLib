namespace Web.Auth;

public sealed class TokenSession
{
    public Guid SessionId { get; } = Guid.NewGuid();
    public string? AccessToken { get; private set; }
    public string? RefreshToken { get; private set; }
    public DateTimeOffset? ExpiresAtUtc { get; private set; }
    public bool IsHydrated { get; private set; }

    public void SetTokens(string? accessToken, string? refreshToken, DateTimeOffset? expiresAtUtc)
    {
        AccessToken = accessToken;
        RefreshToken = refreshToken;
        ExpiresAtUtc = expiresAtUtc;
        IsHydrated = true;
    }

    public void Clear()
    {
        AccessToken = null;
        RefreshToken = null;
        ExpiresAtUtc = null;
        IsHydrated = true;
    }

    public void ResetHydration()
    {
        IsHydrated = false;
    }
}
