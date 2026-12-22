using System.Security.Claims;
using Api.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Shared.DTOs;

namespace Api.Endpoints;

public static class EmpruntEndpoints
{
    public static IEndpointRouteBuilder MapEmpruntEndpoints(this IEndpointRouteBuilder app)
    {
        var emprunts = app.MapGroup("/api/emprunts").WithTags("Emprunts");

        emprunts
            .MapPost(
                "/",
                async Task<IResult> (
                    CreateEmpruntRequest request,
                    ClaimsPrincipal user,
                    IEmpruntService service,
                    CancellationToken ct
                ) =>
                {
                    var errors = EndpointResultMapper.ValidateDto(request);
                    if (errors is not null)
                        return TypedResults.ValidationProblem(errors);

                    var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (string.IsNullOrWhiteSpace(userId))
                    {
                        return TypedResults.Unauthorized();
                    }

                    var isStaff = user.IsInRole("Bibliothecaire") || user.IsInRole("Admin");
                    var res = await service.EmprunterLivresAsync(request, userId, isStaff, ct);
                    if (!res.IsSuccess || res.Value is null)
                    {
                        return EndpointResultMapper.ToErrorResult(res);
                    }

                    return TypedResults.Created($"/api/emprunts/{res.Value.Id}", res.Value);
                }
            )
            .RequireAuthorization("PeutEmprunter")
            .WithName("CreateEmprunt")
            .WithSummary(
                "Emprunter un livre (durée 21 jours, max 5 emprunts actifs, stock disponible requis)"
            )
            .Produces<EmpruntDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        emprunts
            .MapGet(
                "/moi",
                async Task<Results<Ok<IReadOnlyList<EmpruntDto>>, UnauthorizedHttpResult>> (
                    ClaimsPrincipal user,
                    IEmpruntService service,
                    CancellationToken ct
                ) =>
                {
                    var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (string.IsNullOrWhiteSpace(userId))
                    {
                        return TypedResults.Unauthorized();
                    }

                    var items = await service.GetMesEmpruntsAsync(userId, ct);
                    return TypedResults.Ok(items);
                }
            )
            .RequireAuthorization("PeutEmprunter")
            .WithName("GetMesEmprunts")
            .WithSummary("Liste des emprunts de l'utilisateur connecté (en cours et historique)")
            .Produces<IReadOnlyList<EmpruntDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized);

        emprunts
            .MapPost(
                "/{id:int}/retour",
                async Task<IResult> (int id, IEmpruntService service, CancellationToken ct) =>
                {
                    var res = await service.RetournerEmpruntsAsync(id, ct);
                    if (!res.IsSuccess || res.Value is null)
                    {
                        return EndpointResultMapper.ToErrorResult(res);
                    }

                    return TypedResults.Ok(res.Value);
                }
            )
            .RequireAuthorization("PeutGererCatalogue")
            .WithName("RetournerEmprunt")
            .WithSummary("Enregistrer le retour d'un emprunt")
            .Produces<EmpruntDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        emprunts
            .MapGet(
                "/",
                async Task<Ok<IReadOnlyList<EmpruntDto>>> (
                    IEmpruntService service,
                    CancellationToken ct,
                    bool? enRetard = null
                ) =>
                {
                    var items = await service.GetTousEmpruntsAsync(enRetard, ct);
                    return TypedResults.Ok(items);
                }
            )
            .RequireAuthorization("PeutGererCatalogue")
            .WithName("GetTousEmprunts")
            .WithSummary("Liste de tous les emprunts, filtrable avec ?enRetard=true")
            .Produces<IReadOnlyList<EmpruntDto>>(StatusCodes.Status200OK);

        return app;
    }
}
