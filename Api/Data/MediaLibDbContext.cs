using Api.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Api.Data;

public class MediaLibDbContext : IdentityDbContext<Utilisateur>
{
    public MediaLibDbContext(DbContextOptions<MediaLibDbContext> options)
        : base(options) { }

    public DbSet<Livre> Livres => Set<Livre>();
    public DbSet<Auteur> Auteurs => Set<Auteur>();
    public DbSet<Categorie> Categories => Set<Categorie>();
    public DbSet<Emprunt> Emprunts => Set<Emprunt>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Livre>(entity =>
        {
            entity.Property(l => l.Titre).HasMaxLength(200).IsRequired();
            entity.Property(l => l.ISBN).HasMaxLength(20).IsRequired();
            entity.HasIndex(l => l.ISBN).IsUnique();
            entity.Property(l => l.Resume).HasMaxLength(2000).IsRequired();
            entity.Property(l => l.CouvertureUrl).HasMaxLength(500);

            entity
                .HasOne(l => l.Auteur)
                .WithMany(a => a.Livres)
                .HasForeignKey(l => l.AuteurId)
                .OnDelete(DeleteBehavior.Restrict);

            entity
                .HasOne(l => l.Categorie)
                .WithMany(c => c.Livres)
                .HasForeignKey(l => l.CategorieId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Auteur>(entity =>
        {
            entity.Property(a => a.Nom).HasMaxLength(120).IsRequired();
            entity.Property(a => a.Prenom).HasMaxLength(120).IsRequired();
            entity.Property(a => a.Biographie).HasMaxLength(2000);
        });

        builder.Entity<Categorie>(entity =>
        {
            entity.Property(c => c.Libelle).HasMaxLength(100).IsRequired();
            entity.HasIndex(c => c.Libelle).IsUnique();
        });

        builder.Entity<Emprunt>(entity =>
        {
            entity
                .HasOne(e => e.Livre)
                .WithMany(l => l.Emprunts)
                .HasForeignKey(e => e.LivreId)
                .OnDelete(DeleteBehavior.Restrict);

            entity
                .HasOne(e => e.Utilisateur)
                .WithMany(u => u.Emprunts)
                .HasForeignKey(e => e.UtilisateurId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Utilisateur>(entity =>
        {
            entity.Property(u => u.Nom).HasMaxLength(120).IsRequired();
            entity.Property(u => u.Prenom).HasMaxLength(120).IsRequired();
        });

        builder.Entity<RefreshToken>(entity =>
        {
            entity.Property(rt => rt.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(rt => rt.TokenHash).IsUnique();

            entity
                .HasOne(rt => rt.Utilisateur)
                .WithMany()
                .HasForeignKey(rt => rt.UtilisateurId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
