using System.Security.Claims;
using Api.Services;
using Microsoft.AspNetCore.Mvc;
using Shared.DTOs;

namespace Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth")
            .WithTags("Authentification")
            .RequireRateLimiting("AuthRateLimit");

        auth.MapPost(
                "/inscription",
                async Task<IResult> (
                    RegisterRequest request,
                    IAuthService authService,
                    CancellationToken ct
                ) =>
                {
                    var errors = EndpointResultMapper.ValidateDto(request);
                    if (errors is not null)
                        return TypedResults.ValidationProblem(errors);

                    var res = await authService.RegisterAsync(request, ct);
                    if (!res.IsSuccess || res.Value is null)
                    {
                        return EndpointResultMapper.ToErrorResult(res);
                    }

                    return TypedResults.Created($"/api/auth/moi", res.Value);
                }
            )
            .WithName("Inscription")
            .WithSummary("Créer un nouveau compte avec le rôle Membre")
            .Produces<UserProfileDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        auth.MapPost(
                "/connexion",
                async Task<IResult> (
                    LoginRequest request,
                    IAuthService authService,
                    CancellationToken ct
                ) =>
                {
                    var errors = EndpointResultMapper.ValidateDto(request);
                    if (errors is not null)
                        return TypedResults.ValidationProblem(errors);

                    var res = await authService.LoginAsync(request, ct);
                    if (!res.IsSuccess || res.Value is null)
                    {
                        return EndpointResultMapper.ToErrorResult(res);
                    }

                    return TypedResults.Ok(res.Value);
                }
            )
            .WithName("Connexion")
            .WithSummary(
                "Authentifier un utilisateur et renvoyer un access token JWT + refresh token"
            )
            .Produces<AuthResponseDto>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden);

        auth.MapPost(
                "/refresh",
                async Task<IResult> (
                    RefreshTokenRequest request,
                    IAuthService authService,
                    CancellationToken ct
                ) =>
                {
                    var errors = EndpointResultMapper.ValidateDto(request);
                    if (errors is not null)
                        return TypedResults.ValidationProblem(errors);

                    var res = await authService.RefreshAsync(request.RefreshToken, ct);
                    if (!res.IsSuccess || res.Value is null)
                    {
                        return EndpointResultMapper.ToErrorResult(res);
                    }

                    return TypedResults.Ok(res.Value);
                }
            )
            .WithName("RefreshToken")
            .WithSummary("Renouveler l'access token à partir d'un refresh token valide")
            .Produces<AuthResponseDto>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

        auth.MapPost(
                "/deconnexion",
                async Task<IResult> (
                    RefreshTokenRequest request,
                    IAuthService authService,
                    CancellationToken ct
                ) =>
                {
                    await authService.LogoutAsync(request.RefreshToken, ct);
                    return TypedResults.NoContent();
                }
            )
            .WithName("Deconnexion")
            .WithSummary("Révoquer le refresh token")
            .Produces(StatusCodes.Status204NoContent);

        auth.MapGet(
                "/moi",
                async Task<IResult> (
                    ClaimsPrincipal user,
                    IAuthService authService,
                    CancellationToken ct
                ) =>
                {
                    var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (string.IsNullOrWhiteSpace(userId))
                    {
                        return TypedResults.Unauthorized();
                    }

                    var profile = await authService.GetProfileAsync(userId, ct);
                    return profile is not null
                        ? TypedResults.Ok(profile)
                        : TypedResults.NotFound(
                            new ProblemDetails
                            {
                                Title = "Utilisateur introuvable",
                                Status = StatusCodes.Status404NotFound,
                            }
                        );
                }
            )
            .RequireAuthorization()
            .WithName("GetProfilMoi")
            .WithSummary("Consulter le profil de l'utilisateur connecté")
            .Produces<UserProfileDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized);

        auth.MapPut(
                "/moi",
                async Task<IResult> (
                    UpdateProfileRequest request,
                    ClaimsPrincipal user,
                    IAuthService authService,
                    CancellationToken ct
                ) =>
                {
                    var errors = EndpointResultMapper.ValidateDto(request);
                    if (errors is not null)
                        return TypedResults.ValidationProblem(errors);

                    var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (string.IsNullOrWhiteSpace(userId))
                        return TypedResults.Unauthorized();

                    var result = await authService.UpdateProfileAsync(userId, request, ct);
                    if (!result.IsSuccess || result.Value is null)
                        return EndpointResultMapper.ToErrorResult(result);

                    return TypedResults.Ok(result.Value);
                }
            )
            .RequireAuthorization()
            .WithName("UpdateProfilMoi")
            .WithSummary("Modifier le nom et le prénom de l'utilisateur connecté")
            .Produces<UserProfileDto>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return app;
    }
}
