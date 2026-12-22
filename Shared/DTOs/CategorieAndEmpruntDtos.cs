using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs;

public record AuteurDto(int Id, string Nom, string Prenom, string Biographie);

public class UpsertAuteurRequest
{
    [Required, StringLength(120, MinimumLength = 1)]
    public string Nom { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 1)]
    public string Prenom { get; set; } = string.Empty;

    [StringLength(2000)]
    public string Biographie { get; set; } = string.Empty;
}

public record CategorieDto(int Id, string Libelle);

public class UpsertCategorieRequest
{
    [Required, StringLength(100, MinimumLength = 1)]
    public string Libelle { get; set; } = string.Empty;
}

public record EmpruntDto(
    int Id,
    int LivreId,
    string LivreTitre,
    string UtilisateurId,
    string UtilisateurNomComplet,
    DateTime DateEmprunt,
    DateTime DateRetourPrevue,
    DateTime? DateRetourEffective,
    bool EstEnRetard
);

public class CreateEmpruntRequest
{
    [Range(1, int.MaxValue)]
    public int LivreId { get; set; }

    public string? UtilisateurId { get; set; }
}
