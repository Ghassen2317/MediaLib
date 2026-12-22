using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using Shared.DTOs;

namespace Web.Auth;

public class JwtAuthStateProvider : AuthenticationStateProvider
{
    private const string AccessTokenKey = "medialib_access_token";
    private const string RefreshTokenKey = "medialib_refresh_token";
    private const string ExpiresAtKey = "medialib_access_exp";

    private readonly HttpClient _http;
    private readonly IJSRuntime _js;
    private readonly TokenSession _session;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private static readonly ClaimsPrincipal Anonymous = new(new ClaimsIdentity());

    public JwtAuthStateProvider(
        HttpClient http,
        IJSRuntime js,
        TokenSession session
    )
    {
        _http = http;
        _js = js;
        _session = session;
    }

    public Task NotifyFromSessionAsync()
    {
        var principal = BuildPrincipalFromJwt(_session.AccessToken);
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(principal)));
        return Task.CompletedTask;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (_session.IsHydrated)
        {
            return new AuthenticationState(BuildPrincipalFromJwt(_session.AccessToken));
        }

        var token = await GetStoredTokenAsync(AccessTokenKey);
        if (string.IsNullOrWhiteSpace(token))
            return new AuthenticationState(Anonymous);

        var principal = BuildPrincipalFromJwt(token);
        if (principal.Identity?.IsAuthenticated != true)
        {
            await ClearTokensAsync();
            return new AuthenticationState(Anonymous);
        }

        var exp = ParseExpiresAt(await GetStoredTokenAsync(ExpiresAtKey));
        var refresh = await GetStoredTokenAsync(RefreshTokenKey);
        StoreSessionTokens(token, refresh, exp);

        return new AuthenticationState(principal);
    }

    public async Task HydrateFromBrowserAsync(CancellationToken ct = default)
    {
        if (_session.IsHydrated)
        {
            await NotifyFromSessionAsync();
            return;
        }

        var access = await GetStoredTokenAsync(AccessTokenKey);
        var refresh = await GetStoredTokenAsync(RefreshTokenKey);
        var exp = ParseExpiresAt(await GetStoredTokenAsync(ExpiresAtKey));

        if (string.IsNullOrWhiteSpace(access) && !string.IsNullOrWhiteSpace(refresh))
        {
            StoreSessionTokens(null, refresh, exp);
            await TryRefreshAsync(ct);
            return;
        }

        var principal = BuildPrincipalFromJwt(access);
        if (principal.Identity?.IsAuthenticated != true && !string.IsNullOrWhiteSpace(refresh))
        {
            StoreSessionTokens(null, refresh, exp);
            await TryRefreshAsync(ct);
            return;
        }

        if (principal.Identity?.IsAuthenticated != true)
        {
            ClearSessionTokens();
            await NotifyFromSessionAsync();
            return;
        }

        StoreSessionTokens(access, refresh, exp);
        await NotifyFromSessionAsync();
    }

    public async Task<string?> GetValidAccessTokenAsync(CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(_session.AccessToken))
        {
            if (
                _session.ExpiresAtUtc is not null
                && _session.ExpiresAtUtc.Value.UtcDateTime <= DateTime.UtcNow.AddSeconds(30)
            )
            {
                var refreshed = await TryRefreshAsync(ct);
                return refreshed ? _session.AccessToken : null;
            }

            return _session.AccessToken;
        }

        var token = await GetStoredTokenAsync(AccessTokenKey);
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var exp = ParseExpiresAt(await GetStoredTokenAsync(ExpiresAtKey));
        var refresh = await GetStoredTokenAsync(RefreshTokenKey);
        StoreSessionTokens(token, refresh, exp);

        if (exp is not null && exp.Value.UtcDateTime <= DateTime.UtcNow.AddSeconds(30))
        {
            var refreshed = await TryRefreshAsync(ct);
            return refreshed ? _session.AccessToken : null;
        }

        return token;
    }

    public async Task<(bool Ok, string? Error)> LoginAsync(
        LoginRequest request,
        CancellationToken ct = default
    )
    {
        var response = await _http.PostAsJsonAsync("/api/auth/connexion", request, ct);
        if (!response.IsSuccessStatusCode)
            return (false, await ReadErrorAsync(response, ct));

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>(cancellationToken: ct);
        if (auth is null || string.IsNullOrWhiteSpace(auth.AccessToken))
            return (false, "Réponse d'authentification invalide.");

        var expUtc = new DateTimeOffset(auth.AccessTokenExpiresAt.ToUniversalTime(), TimeSpan.Zero);
        StoreSessionTokens(auth.AccessToken, auth.RefreshToken, expUtc);
        await SaveTokensAsync(auth);
        await NotifyFromSessionAsync();

        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> RegisterAsync(
        RegisterRequest request,
        CancellationToken ct = default
    )
    {
        var response = await _http.PostAsJsonAsync("/api/auth/inscription", request, ct);
        if (!response.IsSuccessStatusCode)
            return (false, await ReadErrorAsync(response, ct));

        return (true, null);
    }

    public async Task<bool> TryRefreshAsync(CancellationToken ct = default)
    {
        await _refreshLock.WaitAsync(ct);
        try
        {
            var refreshToken = _session.RefreshToken ?? await GetStoredTokenAsync(RefreshTokenKey);
            if (string.IsNullOrWhiteSpace(refreshToken))
                return false;

            var response = await _http.PostAsJsonAsync(
                "/api/auth/refresh",
                new RefreshTokenRequest { RefreshToken = refreshToken },
                ct
            );

            if (!response.IsSuccessStatusCode)
            {
                ClearSessionTokens();
                await ClearTokensAsync();
                await NotifyFromSessionAsync();
                return false;
            }

            var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>(
                cancellationToken: ct
            );
            if (auth is null || string.IsNullOrWhiteSpace(auth.AccessToken))
                return false;

            var expUtc = new DateTimeOffset(
                auth.AccessTokenExpiresAt.ToUniversalTime(),
                TimeSpan.Zero
            );
            StoreSessionTokens(auth.AccessToken, auth.RefreshToken, expUtc);
            await SaveTokensAsync(auth);
            await NotifyFromSessionAsync();
            return true;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task LogoutAsync(CancellationToken ct = default)
    {
        var refreshToken = _session.RefreshToken ?? await GetStoredTokenAsync(RefreshTokenKey);
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            try
            {
                await _http.PostAsJsonAsync(
                    "/api/auth/deconnexion",
                    new RefreshTokenRequest { RefreshToken = refreshToken },
                    ct
                );
            }
            catch { }
        }

        ClearSessionTokens();
        await ClearTokensAsync();
        await NotifyFromSessionAsync();
    }

    public async Task RehydrateAsync()
    {
        _session.ResetHydration();
        await HydrateFromBrowserAsync();
    }

    private void StoreSessionTokens(string? access, string? refresh, DateTimeOffset? expiresAtUtc)
    {
        _session.SetTokens(access, refresh, expiresAtUtc);
    }

    private void ClearSessionTokens()
    {
        _session.Clear();
    }

    private static DateTimeOffset? ParseExpiresAt(string? expRaw)
    {
        if (string.IsNullOrWhiteSpace(expRaw))
            return null;

        return DateTimeOffset.TryParse(
            expRaw,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var parsed
        )
            ? parsed.ToUniversalTime()
            : null;
    }

    private static ClaimsPrincipal BuildPrincipalFromJwt(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return Anonymous;

        try
        {
            var handler = new JwtSecurityTokenHandler();
            if (!handler.CanReadToken(token))
                return Anonymous;

            var jwt = handler.ReadJwtToken(token);
            if (jwt.ValidTo <= DateTime.UtcNow)
                return Anonymous;

            var claims = jwt.Claims.ToList();
            if (!claims.Any(c => c.Type == ClaimTypes.Role))
            {
                foreach (var roleClaim in claims.Where(c => c.Type == "role").ToList())
                {
                    claims.Add(new Claim(ClaimTypes.Role, roleClaim.Value));
                }
            }

            return new ClaimsPrincipal(new ClaimsIdentity(claims, "jwt"));
        }
        catch
        {
            return Anonymous;
        }
    }

    private async Task SaveTokensAsync(AuthResponseDto auth)
    {
        try
        {
            await _js.InvokeVoidAsync("localStorage.setItem", AccessTokenKey, auth.AccessToken);
            await _js.InvokeVoidAsync("localStorage.setItem", RefreshTokenKey, auth.RefreshToken);
            await _js.InvokeVoidAsync(
                "localStorage.setItem",
                ExpiresAtKey,
                auth.AccessTokenExpiresAt.ToUniversalTime().ToString("O")
            );
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSDisconnectedException)
        {
            Console.WriteLine($"[SaveTokensAsync] skipped: {ex.GetType().Name}");
        }
    }

    private async Task ClearTokensAsync()
    {
        try
        {
            await _js.InvokeVoidAsync("localStorage.removeItem", AccessTokenKey);
            await _js.InvokeVoidAsync("localStorage.removeItem", RefreshTokenKey);
            await _js.InvokeVoidAsync("localStorage.removeItem", ExpiresAtKey);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSDisconnectedException)
        {
            Console.WriteLine($"[ClearTokensAsync] skipped: {ex.GetType().Name}");
        }
    }

    private async Task<string?> GetStoredTokenAsync(string key)
    {
        try
        {
            return await _js.InvokeAsync<string?>("localStorage.getItem", key);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSDisconnectedException)
        {
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[GetStoredTokenAsync] key={key} failed: {ex.GetType().Name}: {ex.Message}"
            );
            return null;
        }
    }

    private static async Task<string> ReadErrorAsync(
        HttpResponseMessage response,
        CancellationToken ct
    )
    {
        try
        {
            var doc = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(ct),
                cancellationToken: ct
            );
            if (doc.RootElement.TryGetProperty("detail", out var detail))
                return detail.GetString() ?? "Erreur d'authentification.";
        }
        catch { }

        return $"Erreur HTTP {(int)response.StatusCode}.";
    }
}
