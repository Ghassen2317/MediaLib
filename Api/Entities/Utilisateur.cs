using Microsoft.AspNetCore.Identity;

namespace Api.Entities;

public class Utilisateur : IdentityUser
{
    public string Nom { get; set; } = string.Empty;
    public string Prenom { get; set; } = string.Empty;
    public DateTime DateInscription { get; set; } = DateTime.UtcNow;

    public ICollection<Emprunt> Emprunts { get; set; } = new List<Emprunt>();
}