using Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Shared.DTOs;

namespace Api.Endpoints;

public static class UtilisateurEndpoints
{
    private static readonly string[] AllowedRoles = ["Membre", "Bibliothecaire", "Admin"];

    public static IEndpointRouteBuilder MapUtilisateurEndpoints(
        this IEndpointRouteBuilder app
    )
    {
        var group = app.MapGroup("/api/utilisateurs")
            .WithTags("Administration")
            .RequireAuthorization("EstAdmin");

        group.MapGet(
            "/",
            async Task<IResult> (UserManager<Utilisateur> userManager, CancellationToken ct) =>
            {
                var users = await userManager.Users.OrderBy(u => u.Email).ToListAsync(ct);
                var result = new List<AdminUserDto>(users.Count);

                foreach (var u in users)
                {
                    var roles = await userManager.GetRolesAsync(u);
                    var isLocked =
                        u.LockoutEnd.HasValue && u.LockoutEnd.Value > DateTimeOffset.UtcNow;

                    result.Add(
                        new AdminUserDto()
                        {
                            Id = u.Id,
                            Email = u.Email ?? string.Empty,
                            NomComplet = u.Prenom + " " + u.Nom,
                            Role = roles.FirstOrDefault() ?? "Membre",
                            EstActif = !isLocked,
                        }
                    );
                }

                return TypedResults.Ok(result);
            }
        )
        .WithName("GetUsers")
        .WithSummary("Lister les utilisateurs et leurs rôles (administrateurs uniquement)")
        .Produces<List<AdminUserDto>>(StatusCodes.Status200OK);

        group.MapPut(
            "/{id}/role",
            async Task<IResult> (
                string id,
                UpdateUserRoleRequest request,
                UserManager<Utilisateur> userManager,
                CancellationToken ct
            ) =>
            {
                if (!AllowedRoles.Contains(request.Role))
                {
                    return TypedResults.ValidationProblem(
                        new Dictionary<string, string[]> { ["role"] = ["Rôle invalide."] }
                    );
                }

                var user = await userManager.FindByIdAsync(id);
                if (user is null)
                    return TypedResults.NotFound();

                var currentRoles = await userManager.GetRolesAsync(user);
                var removeResult = await userManager.RemoveFromRolesAsync(user, currentRoles);
                if (!removeResult.Succeeded)
                    return TypedResults.Conflict(
                        new ProblemDetails
                        {
                            Title = "Impossible de modifier le rôle.",
                            Detail = string.Join(" ", removeResult.Errors.Select(e => e.Description)),
                            Status = StatusCodes.Status409Conflict,
                        }
                    );

                var addResult = await userManager.AddToRoleAsync(user, request.Role);
                if (!addResult.Succeeded)
                    return TypedResults.Conflict(
                        new ProblemDetails
                        {
                            Title = "Impossible de modifier le rôle.",
                            Detail = string.Join(" ", addResult.Errors.Select(e => e.Description)),
                            Status = StatusCodes.Status409Conflict,
                        }
                    );

                return TypedResults.NoContent();
            }
        )
        .WithName("UpdateUserRole")
        .WithSummary("Modifier le rôle d'un utilisateur")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status404NotFound)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapPut(
            "/{id}/statut",
            async Task<IResult> (
                string id,
                ToggleUserStatusRequest request,
                UserManager<Utilisateur> userManager,
                CancellationToken ct
            ) =>
            {
                var user = await userManager.FindByIdAsync(id);
                if (user is null)
                    return TypedResults.NotFound();

                user.LockoutEnd = request.EstActif ? null : DateTimeOffset.UtcNow.AddYears(100);

                var updateResult = await userManager.UpdateAsync(user);
                if (!updateResult.Succeeded)
                    return TypedResults.Conflict(
                        new ProblemDetails
                        {
                            Title = "Impossible de modifier le statut.",
                            Detail = string.Join(" ", updateResult.Errors.Select(e => e.Description)),
                            Status = StatusCodes.Status409Conflict,
                        }
                    );

                return TypedResults.NoContent();
            }
        )
        .WithName("UpdateUserStatus")
        .WithSummary("Activer ou désactiver un compte")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        return app;
    }
}
