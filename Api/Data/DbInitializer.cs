using Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Api.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<MediaLibDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Utilisateur>>();

        await context.Database.MigrateAsync();

        string[] roles = ["Membre", "Bibliothecaire", "Admin"];

        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        await EnsureUserAsync(
            userManager,
            "membre@medialib.local",
            "MediaLib#2026",
            "Ben Ali",
            "Youssef",
            "Membre"
        );
        await EnsureUserAsync(
            userManager,
            "bibliothecaire@medialib.local",
            "MediaLib#2026",
            "Trabelsi",
            "Amire",
            "Bibliothecaire"
        );
        await EnsureUserAsync(
            userManager,
            "admin@medialib.local",
            "MediaLib#2026",
            "Mansouri",
            "Karim",
            "Admin"
        );

        if (!await context.Categories.AnyAsync())
        {
            var categories = new List<Categorie>
            {
                new() { Libelle = "Roman" },
                new() { Libelle = "Science-Fiction" },
                new() { Libelle = "Histoire" },
                new() { Libelle = "Informatique" },
                new() { Libelle = "Jeunesse" },
            };

            context.Categories.AddRange(categories);
            await context.SaveChangesAsync();
        }

        if (!await context.Auteurs.AnyAsync())
        {
            var auteurs = new List<Auteur>
            {
                new()
                {
                    Nom = "Camus",
                    Prenom = "Albert",
                    Biographie = "Écrivain et philosophe français, prix Nobel de littérature.",
                },
                new()
                {
                    Nom = "Herbert",
                    Prenom = "Frank",
                    Biographie = "Auteur américain célèbre pour le cycle de Dune.",
                },
                new()
                {
                    Nom = "Asimov",
                    Prenom = "Isaac",
                    Biographie =
                        "Écrivain prolifique de science-fiction et de vulgarisation scientifique.",
                },
                new()
                {
                    Nom = "Braudel",
                    Prenom = "Fernand",
                    Biographie = "Historien français majeur de l'école des Annales.",
                },
                new()
                {
                    Nom = "Kleppmann",
                    Prenom = "Martin",
                    Biographie =
                        "Chercheur et ingénieur spécialisé dans les systèmes distribués et les données.",
                },
                new()
                {
                    Nom = "Saint-Exupéry",
                    Prenom = "Antoine de",
                    Biographie = "Écrivain et aviateur français, auteur du Petit Prince.",
                },
                new()
                {
                    Nom = "Orwell",
                    Prenom = "George",
                    Biographie =
                        "Romancier et essayiste britannique connu pour 1984 et La Ferme des animaux.",
                },
                new()
                {
                    Nom = "Tolkien",
                    Prenom = "J.R.R.",
                    Biographie =
                        "Écrivain et philologue britannique, auteur du Seigneur des anneaux.",
                },
                new()
                {
                    Nom = "Harari",
                    Prenom = "Yuval Noah",
                    Biographie = "Historien et essayiste spécialisé dans l'histoire globale.",
                },
                new()
                {
                    Nom = "Martin",
                    Prenom = "Robert C.",
                    Biographie =
                        "Ingénieur logiciel et auteur d'ouvrages sur l'architecture et la qualité du code.",
                },
            };

            context.Auteurs.AddRange(auteurs);
            await context.SaveChangesAsync();
        }

        if (!await context.Livres.AnyAsync())
        {
            var categories = await context.Categories.OrderBy(c => c.Id).ToListAsync();
            var auteurs = await context.Auteurs.OrderBy(a => a.Id).ToListAsync();

            var livres = new List<Livre>();

            for (var i = 1; i <= 30; i++)
            {
                var auteur = auteurs[(i - 1) % auteurs.Count];
                var categorie = categories[(i - 1) % categories.Count];
                var totalCopies = (i % 4) + 2;
                var availableCopies = i % 6 == 0 ? 0 : totalCopies - (i % 2);

                var isbn = $"978000000{i:D4}";

                livres.Add(
                    new Livre
                    {
                        Titre = $"Ouvrage MediaLib #{i:D2}",
                        ISBN = isbn,
                        Resume =
                            $"Résumé détaillé de l'ouvrage #{i:D2} classé dans la catégorie {categorie.Libelle}.",
                        AnneePublication = 1950 + (i * 2),
                        NombreExemplaires = totalCopies,
                        NombreDisponibles = availableCopies,
                        CouvertureUrl = null,
                        AuteurId = auteur.Id,
                        CategorieId = categorie.Id,
                    }
                );
            }

            context.Livres.AddRange(livres);
            await context.SaveChangesAsync();
        }
    }

    private static async Task EnsureUserAsync(
        UserManager<Utilisateur> userManager,
        string email,
        string password,
        string nom,
        string prenom,
        string role
    )
    {
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (!await userManager.IsInRoleAsync(existing, role))
            {
                await userManager.AddToRoleAsync(existing, role);
            }
            return;
        }

        var user = new Utilisateur
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Nom = nom,
            Prenom = prenom,
            DateInscription = DateTime.UtcNow,
        };

        var result = await userManager.CreateAsync(user, password);

        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException(
                $"Erreur lors de la seeding de l'utilisateur '{email}': {errors}"
            );
        }

        await userManager.AddToRoleAsync(user, role);
    }
}
