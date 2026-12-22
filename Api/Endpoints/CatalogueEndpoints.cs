using Api.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Shared.DTOs;

namespace Api.Endpoints;

public static class CatalogueEndpoints
{
    public static IEndpointRouteBuilder MapCatalogueEndpoints(this IEndpointRouteBuilder app)
    {
        var livres = app.MapGroup("api/livres").WithTags("Livres");

        livres
            .MapGet(
                "/",
                async Task<Ok<PagedResult<LivreSummaryDto>>> (
                    ILivreService livreService,
                    CancellationToken ct,
                    string? recherche = null,
                    int? categorieId = null,
                    string? tri = null,
                    bool desc = false,
                    int page = 1,
                    int pageSize = 10
                ) =>
                {
                    var result = await livreService.GetLivresAsync(
                        recherche,
                        categorieId,
                        tri,
                        desc,
                        page,
                        pageSize,
                        ct
                    );
                    return TypedResults.Ok(result);
                }
            )
            .WithName("GetLivres")
            .WithSummary("Liste paginée des livres avec recherche, filtre par catégorie et tri")
            .Produces<PagedResult<LivreSummaryDto>>(StatusCodes.Status200OK);

        livres
            .MapGet(
                "/{id:int}",
                async Task<Results<Ok<LivreDetailDto>, NotFound<ProblemDetails>>> (
                    int id,
                    ILivreService livreService,
                    CancellationToken ct
                ) =>
                {
                    var livre = await livreService.GetLivreByIdAsync(id, ct);
                    return livre is not null
                        ? TypedResults.Ok(livre)
                        : TypedResults.NotFound(
                            new ProblemDetails
                            {
                                Title = "Livre introuvable",
                                Detail = $"Aucun livre trouvé avec l'identifiant {id}.",
                                Status = StatusCodes.Status404NotFound,
                            }
                        );
                }
            )
            .WithName("GetLivreById")
            .WithSummary("Détail d'un livre")
            .Produces<LivreDetailDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        livres
            .MapPost(
                "/",
                async Task<IResult> (
                    CreateLivreRequest request,
                    ILivreService livreService,
                    CancellationToken ct
                ) =>
                {
                    var errors = EndpointResultMapper.ValidateDto(request);
                    if (errors is not null)
                    {
                        return TypedResults.ValidationProblem(errors);
                    }

                    var result = await livreService.CreateLivreAsync(request, ct);
                    if (!result.IsSuccess || result.Value is null)
                    {
                        return EndpointResultMapper.ToErrorResult(result);
                    }

                    return TypedResults.Created($"/api/livres/{result.Value.Id}", result.Value);
                }
            )
            .RequireAuthorization("PeutGererCatalogue")
            .WithName("CreateLivre")
            .WithSummary("Créer un livre")
            .Produces<LivreDetailDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        livres
            .MapPut(
                "/{id:int}",
                async Task<IResult> (
                    int id,
                    UpdateLivreRequest request,
                    ILivreService livreService,
                    CancellationToken ct
                ) =>
                {
                    var errors = EndpointResultMapper.ValidateDto(request);
                    if (errors is not null)
                    {
                        return TypedResults.ValidationProblem(errors);
                    }

                    var result = await livreService.UpdateLivreAsync(id, request, ct);
                    if (!result.IsSuccess || result.Value is null)
                    {
                        return EndpointResultMapper.ToErrorResult(result);
                    }

                    return TypedResults.Ok(result.Value);
                }
            )
            .RequireAuthorization("PeutGererCatalogue")
            .WithName("UpdateLivre")
            .WithSummary("Modifier un livre existant")
            .Produces<LivreDetailDto>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        livres
            .MapDelete(
                "/{id:int}",
                async Task<IResult> (int id, ILivreService livreService, CancellationToken ct) =>
                {
                    var result = await livreService.DeleteLivreAsync(id, ct);
                    if (!result.IsSuccess)
                    {
                        return EndpointResultMapper.ToErrorResult(result);
                    }

                    return TypedResults.NoContent();
                }
            )
            .RequireAuthorization("PeutGererCatalogue")
            .WithName("DeleteLivre")
            .WithSummary("Supprimer un livre")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        // partie auteurs

        var auteurs = app.MapGroup("/api/auteurs").WithTags("Auteurs");

        auteurs
            .MapGet(
                "/",
                async Task<Ok<IReadOnlyList<AuteurDto>>> (
                    ILivreService service,
                    CancellationToken ct
                ) => TypedResults.Ok(await service.GetAuteursAsync(ct))
            )
            .WithName("GetAuteurs")
            .WithSummary("Liste des auteurs")
            .Produces<IReadOnlyList<AuteurDto>>(StatusCodes.Status200OK);

        auteurs
            .MapGet(
                "/{id:int}",
                async Task<Results<Ok<AuteurDto>, NotFound<ProblemDetails>>> (
                    int id,
                    ILivreService service,
                    CancellationToken ct
                ) =>
                {
                    var auteur = await service.GetAuteurByIdAsync(id, ct);
                    return auteur is not null
                        ? TypedResults.Ok(auteur)
                        : TypedResults.NotFound(
                            new ProblemDetails
                            {
                                Title = "Auteur introuvable",
                                Detail = $"Aucun auteur avec l'identifiant {id}.",
                                Status = StatusCodes.Status404NotFound,
                            }
                        );
                }
            )
            .WithName("GetAuteurById")
            .WithSummary("Détail d'un auteur")
            .Produces<AuteurDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        auteurs
            .MapPost(
                "/",
                async Task<IResult> (
                    UpsertAuteurRequest request,
                    ILivreService service,
                    CancellationToken ct
                ) =>
                {
                    var errors = EndpointResultMapper.ValidateDto(request);
                    if (errors is not null)
                        return TypedResults.ValidationProblem(errors);

                    var res = await service.CreateAuteurAsync(request, ct);
                    if (!res.IsSuccess || res.Value is null)
                        return EndpointResultMapper.ToErrorResult(res);

                    return TypedResults.Created($"/api/auteurs/{res.Value.Id}", res.Value);
                }
            )
            .RequireAuthorization("PeutGererCatalogue")
            .WithName("CreateAuteur")
            .WithSummary("Créer un auteur")
            .Produces<AuteurDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        auteurs
            .MapPut(
                "/{id:int}",
                async Task<IResult> (
                    int id,
                    UpsertAuteurRequest request,
                    ILivreService service,
                    CancellationToken ct
                ) =>
                {
                    var errors = EndpointResultMapper.ValidateDto(request);
                    if (errors is not null)
                        return TypedResults.ValidationProblem(errors);

                    var res = await service.UpdateAuteurAsync(id, request, ct);
                    if (!res.IsSuccess || res.Value is null)
                        return EndpointResultMapper.ToErrorResult(res);

                    return TypedResults.Ok(res.Value);
                }
            )
            .RequireAuthorization("PeutGererCatalogue")
            .WithName("UpdateAuteur")
            .WithSummary("Modifier un auteur")
            .Produces<AuteurDto>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        auteurs
            .MapDelete(
                "/{id:int}",
                async Task<IResult> (int id, ILivreService service, CancellationToken ct) =>
                {
                    var res = await service.DeleteAuteurAsync(id, ct);
                    if (!res.IsSuccess)
                        return EndpointResultMapper.ToErrorResult(res);

                    return TypedResults.NoContent();
                }
            )
            .RequireAuthorization("PeutGererCatalogue")
            .WithName("DeleteAuteur")
            .WithSummary("Supprimer un auteur (interdit si lié à au moins un livre)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        // partie categories

        var categories = app.MapGroup("/api/categories").WithTags("Categories");

        categories
            .MapGet(
                "/",
                async Task<Ok<IReadOnlyList<CategorieDto>>> (
                    ILivreService service,
                    CancellationToken ct
                ) => TypedResults.Ok(await service.GetCategoriesAsync(ct))
            )
            .WithName("GetCategories")
            .WithSummary("Liste des catégories")
            .Produces<IReadOnlyList<CategorieDto>>(StatusCodes.Status200OK);

        categories
            .MapGet(
                "/{id:int}",
                async Task<Results<Ok<CategorieDto>, NotFound<ProblemDetails>>> (
                    int id,
                    ILivreService service,
                    CancellationToken ct
                ) =>
                {
                    var cat = await service.GetCategorieByIdAsync(id, ct);
                    return cat is not null
                        ? TypedResults.Ok(cat)
                        : TypedResults.NotFound(
                            new ProblemDetails
                            {
                                Title = "Catégorie introuvable",
                                Detail = $"Aucune catégorie avec l'identifiant {id}.",
                                Status = StatusCodes.Status404NotFound,
                            }
                        );
                }
            )
            .WithName("GetCategorieById")
            .WithSummary("Détail d'une catégorie")
            .Produces<CategorieDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        categories
            .MapPost(
                "/",
                async Task<IResult> (
                    UpsertCategorieRequest request,
                    ILivreService service,
                    CancellationToken ct
                ) =>
                {
                    var errors = EndpointResultMapper.ValidateDto(request);
                    if (errors is not null)
                        return TypedResults.ValidationProblem(errors);

                    var res = await service.CreateCategorieAsync(request, ct);
                    if (!res.IsSuccess || res.Value is null)
                        return EndpointResultMapper.ToErrorResult(res);

                    return TypedResults.Created($"/api/categories/{res.Value.Id}", res.Value);
                }
            )
            .RequireAuthorization("PeutGererCatalogue")
            .WithName("CreateCategorie")
            .WithSummary("Créer une catégorie")
            .Produces<CategorieDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        categories
            .MapPut(
                "/{id:int}",
                async Task<IResult> (
                    int id,
                    UpsertCategorieRequest request,
                    ILivreService service,
                    CancellationToken ct
                ) =>
                {
                    var errors = EndpointResultMapper.ValidateDto(request);
                    if (errors is not null)
                        return TypedResults.ValidationProblem(errors);

                    var res = await service.UpdateCategorieAsync(id, request, ct);
                    if (!res.IsSuccess || res.Value is null)
                        return EndpointResultMapper.ToErrorResult(res);

                    return TypedResults.Ok(res.Value);
                }
            )
            .RequireAuthorization("PeutGererCatalogue")
            .WithName("UpdateCategorie")
            .WithSummary("Modifier une catégorie")
            .Produces<CategorieDto>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        categories
            .MapDelete(
                "/{id:int}",
                async Task<IResult> (int id, ILivreService service, CancellationToken ct) =>
                {
                    var res = await service.DeleteCategorieAsync(id, ct);
                    if (!res.IsSuccess)
                        return EndpointResultMapper.ToErrorResult(res);

                    return TypedResults.NoContent();
                }
            )
            .RequireAuthorization("PeutGererCatalogue")
            .WithName("DeleteCategorie")
            .WithSummary("Supprimer une catégorie (interdit si liée à au moins un livre)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        return app;
    }
}
