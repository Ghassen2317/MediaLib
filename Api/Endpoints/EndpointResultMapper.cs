using System.ComponentModel.DataAnnotations;
using Api.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Validation;

namespace Api.Endpoints;

internal static class EndpointResultMapper
{
    public static IDictionary<string, string[]>? ValidateDto<T>(T model)
    {
        var context = new ValidationContext(model!);
        var results = new List<ValidationResult>();

        if (Validator.TryValidateObject(model!, context, results, validateAllProperties: true))
        {
            return null;
        }

        return results
            .SelectMany(r =>
                r.MemberNames.DefaultIfEmpty(string.Empty)
                    .Select(member => (Member: member, Error: r.ErrorMessage ?? "Valeur invalide"))
            )
            .GroupBy(x => x.Member)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Error).ToArray());
    }

    public static IResult ToErrorResult<T>(ServiceResult<T> result)
    {
        var message = result.ErrorMessage ?? "Erreur métier";

        return result.ErrorType switch
        {
            ServiceErrorType.NotFound => TypedResults.NotFound(
                new ProblemDetails
                {
                    Title = "Ressource introuvable",
                    Detail = message,
                    Status = StatusCodes.Status404NotFound,
                }
            ),
            ServiceErrorType.Conflict => TypedResults.Conflict(
                new ProblemDetails
                {
                    Title = "Conflit avec une règle métier",
                    Detail = message,
                    Status = StatusCodes.Status409Conflict,
                }
            ),
            ServiceErrorType.Forbidden => TypedResults.Forbid(),
            _ => TypedResults.BadRequest(
                new ProblemDetails
                {
                    Title = "Requête invalide",
                    Detail = message,
                    Status = StatusCodes.Status400BadRequest,
                }
            ),
        };
    }
}
