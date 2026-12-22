using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs;

public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages
);

public record LivreSummaryDto(
    int Id,
    string Titre,
    string ISBN,
    int AnneePublication,
    int NombreExemplaires,
    int NombreDisponibles,
    string? CouvertureUrl,
    int AuteurId,
    string AuteurNomComplet,
    int CategorieId,
    string CategorieLibelle
);

public record LivreDetailDto(
    int Id,
    string Titre,
    string ISBN,
    string Resume,
    int AnneePublication,
    int NombreExemplaires,
    int NombreDisponibles,
    string? CouvertureUrl,
    int AuteurId,
    string AuteurNomComplet,
    int CategorieId,
    string CategorieLibelle
);

public class CreateLivreRequest
{
    [Required, StringLength(200, MinimumLength = 1)]
    public string Titre { get; set; } = string.Empty;

    [Required]
    [RegularExpression(
        @"^(?:\d{10}|\d{13})$",
        ErrorMessage = "L'ISBN doit contenir exactement 10 ou 13 chiffres."
    )]
    public string ISBN { get; set; } = string.Empty;

    [Required, StringLength(2000, MinimumLength = 1)]
    public string Resume { get; set; } = string.Empty;

    [Range(1000, 2100)]
    public int AnneePublication { get; set; }

    [Range(0, 1000)]
    public int NombreExemplaires { get; set; }

    [Range(0, 1000)]
    public int NombreDisponibles { get; set; }

    [StringLength(500)]
    public string? CouvertureUrl { get; set; }

    [Range(1, int.MaxValue)]
    public int AuteurId { get; set; }

    [Range(1, int.MaxValue)]
    public int CategorieId { get; set; }
}

public class UpdateLivreRequest : CreateLivreRequest;
