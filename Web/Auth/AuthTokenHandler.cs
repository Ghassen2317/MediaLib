using System.Net;
using System.Net.Http.Headers;

namespace Web.Auth;

public sealed class AuthTokenHandler : DelegatingHandler
{
    private readonly TokenSession _session;
    private readonly JwtAuthStateProvider _authState;
    private readonly ILogger<AuthTokenHandler> _logger;

    public AuthTokenHandler(
        TokenSession session,
        JwtAuthStateProvider authState,
        ILogger<AuthTokenHandler> logger
    )
    {
        _session = session;
        _authState = authState;
        _logger = logger;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var token = _session.AccessToken;

        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        _logger.LogDebug(
            "Sending {Method} {RequestUri} with Authorization scheme {AuthorizationScheme}",
            request.Method,
            request.RequestUri,
            request.Headers.Authorization?.Scheme ?? "(none)"
        );

        var response = await base.SendAsync(request, cancellationToken);
        _logger.LogDebug(
            "Received HTTP {StatusCode} for {Method} {RequestUri}",
            (int)response.StatusCode,
            request.Method,
            request.RequestUri
        );
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            var refreshed = await _authState.TryRefreshAsync(cancellationToken);
            if (refreshed && !string.IsNullOrWhiteSpace(_session.AccessToken))
            {
                response.Dispose();
                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Bearer",
                    _session.AccessToken
                );
                response = await base.SendAsync(request, cancellationToken);
                _logger.LogDebug(
                    "Retry received HTTP {StatusCode} for {Method} {RequestUri}",
                    (int)response.StatusCode,
                    request.Method,
                    request.RequestUri
                );
            }
        }

        return response;
    }
}
