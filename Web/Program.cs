using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using Web.Auth;
using Web.Components;

var builder = WebApplication.CreateBuilder(args);

var apiBaseUrl =
    builder.Configuration["ApiBaseUrl"]
    ?? throw new InvalidOperationException("ApiBaseUrl est manquant.");

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthorizationCore();

builder.Services.AddHttpClient(
    "MediaLibAuthApi",
    client => client.BaseAddress = new Uri(apiBaseUrl)
);

builder.Services.AddScoped<TokenSession>();

builder.Services.AddScoped<JwtAuthStateProvider>(sp =>
{
    var authHttp = sp.GetRequiredService<IHttpClientFactory>().CreateClient("MediaLibAuthApi");
    var js = sp.GetRequiredService<IJSRuntime>();
    var session = sp.GetRequiredService<TokenSession>();
    return new JwtAuthStateProvider(authHttp, js, session);
});

builder.Services.AddScoped<AuthenticationStateProvider>(sp =>
    sp.GetRequiredService<JwtAuthStateProvider>()
);

builder.Services.AddScoped(sp =>
{
    var handler = new AuthTokenHandler(
        sp.GetRequiredService<TokenSession>(),
        sp.GetRequiredService<JwtAuthStateProvider>(),
        sp.GetRequiredService<ILogger<AuthTokenHandler>>()
    )
    {
        InnerHandler = new HttpClientHandler(),
    };

    return new HttpClient(handler) { BaseAddress = new Uri(apiBaseUrl) };
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
