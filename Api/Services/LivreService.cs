using Api.Data;
using Api.Entities;
using Microsoft.EntityFrameworkCore;
using Shared.DTOs;

namespace Api.Services;

public class LivreService : ILivreService
{
    private readonly MediaLibDbContext _context;

    public LivreService(MediaLibDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<LivreSummaryDto>> GetLivresAsync(
        string? search,
        int? categorieId,
        string? sortBy,
        bool descending,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 10 : pageSize;

        var query = _context
            .Livres.AsNoTracking()
            .Include(l => l.Auteur)
            .Include(l => l.Categorie)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(l =>
                l.Titre.ToLower().Contains(term)
                || l.Auteur.Nom.ToLower().Contains(term)
                || l.Auteur.Prenom.ToLower().Contains(term)
                || l.ISBN.ToLower().Contains(term)
            );
        }

        if (categorieId is > 0)
        {
            query = query.Where(l => l.CategorieId == categorieId.Value);
        }

        query = (sortBy?.Trim().ToLower(), descending) switch
        {
            ("auteur", false) => query
                .OrderBy(l => l.Auteur.Nom)
                .ThenBy(l => l.Auteur.Prenom)
                .ThenBy(l => l.Titre),
            ("auteur", true) => query
                .OrderByDescending(l => l.Auteur.Nom)
                .ThenByDescending(l => l.Auteur.Prenom),
            ("annee", false) => query.OrderBy(l => l.AnneePublication).ThenBy(l => l.Titre),
            ("annee", true) => query
                .OrderByDescending(l => l.AnneePublication)
                .ThenBy(l => l.Titre),
            ("disponibilite", false) => query
                .OrderBy(l => l.NombreDisponibles)
                .ThenBy(l => l.Titre),
            ("disponibilite", true) => query
                .OrderByDescending(l => l.NombreDisponibles)
                .ThenBy(l => l.Titre),
            ("titre", true) => query.OrderByDescending(l => l.Titre),
            _ => query.OrderBy(l => l.Titre),
        };

        var totalCount = await query.CountAsync(ct);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new LivreSummaryDto(
                l.Id,
                l.Titre,
                l.ISBN,
                l.AnneePublication,
                l.NombreExemplaires,
                l.NombreDisponibles,
                l.CouvertureUrl,
                l.AuteurId,
                $"{l.Auteur.Prenom} {l.Auteur.Nom}".Trim(),
                l.CategorieId,
                l.Categorie.Libelle
            ))
            .ToListAsync(ct);

        return new PagedResult<LivreSummaryDto>(items, page, pageSize, totalCount, totalPages);
    }

    public async Task<LivreDetailDto?> GetLivreByIdAsync(int id, CancellationToken ct = default)
    {
        return await _context
            .Livres.AsNoTracking()
            .Include(l => l.Auteur)
            .Include(l => l.Categorie)
            .Where(l => l.Id == id)
            .Select(l => new LivreDetailDto(
                l.Id,
                l.Titre,
                l.ISBN,
                l.Resume,
                l.AnneePublication,
                l.NombreExemplaires,
                l.NombreDisponibles,
                l.CouvertureUrl,
                l.AuteurId,
                $"{l.Auteur.Prenom} {l.Auteur.Nom}".Trim(),
                l.CategorieId,
                l.Categorie.Libelle
            ))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ServiceResult<LivreDetailDto>> CreateLivreAsync(
        CreateLivreRequest request,
        CancellationToken ct = default
    )
    {
        if (request.NombreDisponibles > request.NombreExemplaires)
        {
            return ServiceResult<LivreDetailDto>.Fail(
                "Le nombre d'exemplaires disponibles ne peut pas dépasser le nombre total d'exemplaires.",
                ServiceErrorType.Validation
            );
        }

        if (!await _context.Auteurs.AnyAsync(a => a.Id == request.AuteurId, ct))
        {
            return ServiceResult<LivreDetailDto>.Fail(
                "L'auteur spécifié est introuvable.",
                ServiceErrorType.NotFound
            );
        }
        if (!await _context.Categories.AnyAsync(c => c.Id == request.CategorieId, ct))
        {
            return ServiceResult<LivreDetailDto>.Fail(
                "La catégorie spécifiée est introuvable.",
                ServiceErrorType.NotFound
            );
        }

        var isbnNormalized = request.ISBN.Trim();
        if (await _context.Livres.AnyAsync(l => l.ISBN == isbnNormalized, ct))
        {
            return ServiceResult<LivreDetailDto>.Fail(
                "Un livre avec cet ISBN existe déjà.",
                ServiceErrorType.Conflict
            );
        }

        var livre = new Livre
        {
            Titre = request.Titre.Trim(),
            ISBN = isbnNormalized,
            Resume = request.Resume.Trim(),
            AnneePublication = request.AnneePublication,
            NombreExemplaires = request.NombreExemplaires,
            NombreDisponibles = request.NombreDisponibles,
            CouvertureUrl = string.IsNullOrWhiteSpace(request.CouvertureUrl)
                ? null
                : request.CouvertureUrl.Trim(),
            AuteurId = request.AuteurId,
            CategorieId = request.CategorieId,
        };

        _context.Livres.Add(livre);
        await _context.SaveChangesAsync(ct);

        var detail = await GetLivreByIdAsync(livre.Id, ct);
        return ServiceResult<LivreDetailDto>.Ok(detail!);
    }

    public async Task<ServiceResult<LivreDetailDto>> UpdateLivreAsync(
        int id,
        UpdateLivreRequest request,
        CancellationToken ct = default
    )
    {
        var livre = await _context.Livres.FindAsync([id], ct);

        if (livre is null)
        {
            return ServiceResult<LivreDetailDto>.Fail(
                "Livre introuvable",
                ServiceErrorType.NotFound
            );
        }

        if (request.NombreDisponibles > request.NombreExemplaires)
        {
            return ServiceResult<LivreDetailDto>.Fail(
                "Le nombre d'exemplaires disponibles ne peut pas dépasser le nombre total d'exemplaires.",
                ServiceErrorType.Validation
            );
        }

        if (!await _context.Auteurs.AnyAsync(a => a.Id == request.AuteurId, ct))
        {
            return ServiceResult<LivreDetailDto>.Fail(
                "L'auteur spécifié est introuvable.",
                ServiceErrorType.NotFound
            );
        }

        if (!await _context.Categories.AnyAsync(c => c.Id == request.CategorieId, ct))
        {
            return ServiceResult<LivreDetailDto>.Fail(
                "La catégorie spécifiée est introuvable.",
                ServiceErrorType.NotFound
            );
        }

        var isbnNormalized = request.ISBN.Trim();
        if (await _context.Livres.AnyAsync(l => l.ISBN == isbnNormalized && l.Id != id, ct))
        {
            return ServiceResult<LivreDetailDto>.Fail(
                "Un autre livre utilise déjà cet ISBN.",
                ServiceErrorType.Conflict
            );
        }

        livre.Titre = request.Titre.Trim();
        livre.ISBN = isbnNormalized;
        livre.Resume = request.Resume.Trim();
        livre.AnneePublication = request.AnneePublication;
        livre.NombreExemplaires = request.NombreExemplaires;
        livre.NombreDisponibles = request.NombreDisponibles;
        livre.CouvertureUrl = string.IsNullOrWhiteSpace(request.CouvertureUrl)
            ? null
            : request.CouvertureUrl.Trim();
        livre.AuteurId = request.AuteurId;
        livre.CategorieId = request.CategorieId;

        await _context.SaveChangesAsync(ct);

        var detail = await GetLivreByIdAsync(id, ct);

        return ServiceResult<LivreDetailDto>.Ok(detail!);
    }

    public async Task<ServiceResult<bool>> DeleteLivreAsync(int id, CancellationToken ct = default)
    {
        var livre = await _context.Livres.FindAsync([id], ct);

        if (livre is null)
            return ServiceResult<bool>.Fail("Livre introuvable", ServiceErrorType.NotFound);

        var hasActiveEmprunts = await _context.Emprunts.AnyAsync(
            e => e.LivreId == id && e.DateRetourEffective == null,
            ct
        );

        if (hasActiveEmprunts)
        {
            return ServiceResult<bool>.Fail(
                "Impossible de supprimer un livre ayant des emprunts en cours.",
                ServiceErrorType.Conflict
            );
        }

        _context.Livres.Remove(livre);
        await _context.SaveChangesAsync(ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<IReadOnlyList<AuteurDto>> GetAuteursAsync(CancellationToken ct = default)
    {
        return await _context
            .Auteurs.AsNoTracking()
            .OrderBy(a => a.Nom)
            .ThenBy(a => a.Prenom)
            .Select(a => new AuteurDto(a.Id, a.Nom, a.Prenom, a.Biographie))
            .ToListAsync(ct);
    }

    public async Task<AuteurDto?> GetAuteurByIdAsync(int id, CancellationToken ct = default)
    {
        return await _context
            .Auteurs.AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new AuteurDto(a.Id, a.Nom, a.Prenom, a.Biographie))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ServiceResult<AuteurDto>> CreateAuteurAsync(
        UpsertAuteurRequest request,
        CancellationToken ct = default
    )
    {
        var auteur = new Auteur
        {
            Nom = request.Nom.Trim(),
            Prenom = request.Prenom.Trim(),
            Biographie = request.Biographie.Trim(),
        };

        _context.Auteurs.Add(auteur);
        await _context.SaveChangesAsync(ct);

        return ServiceResult<AuteurDto>.Ok(
            new AuteurDto(auteur.Id, auteur.Nom, auteur.Prenom, auteur.Biographie)
        );
    }

    public async Task<ServiceResult<AuteurDto>> UpdateAuteurAsync(
        int id,
        UpsertAuteurRequest request,
        CancellationToken ct = default
    )
    {
        var auteur = await _context.Auteurs.FindAsync([id], ct);
        if (auteur is null)
        {
            return ServiceResult<AuteurDto>.Fail("Auteur introuvable", ServiceErrorType.NotFound);
        }

        auteur.Nom = request.Nom.Trim();
        auteur.Prenom = request.Prenom.Trim();
        auteur.Biographie = request.Biographie.Trim();

        await _context.SaveChangesAsync(ct);
        return ServiceResult<AuteurDto>.Ok(
            new AuteurDto(auteur.Id, auteur.Nom, auteur.Prenom, auteur.Biographie)
        );
    }

    public async Task<ServiceResult<bool>> DeleteAuteurAsync(int id, CancellationToken ct = default)
    {
        var auteur = await _context.Auteurs.FindAsync([id], ct);

        if (auteur is null)
        {
            return ServiceResult<bool>.Fail("Auteur introuvable.", ServiceErrorType.NotFound);
        }

        var hasLivres = await _context.Livres.AnyAsync(l => l.AuteurId == id, ct);
        if (hasLivres)
            return ServiceResult<bool>.Fail(
                "Impossible de supprimer un auteur lié à au moins un livre",
                ServiceErrorType.Conflict
            );

        _context.Auteurs.Remove(auteur);
        await _context.SaveChangesAsync(ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<IReadOnlyList<CategorieDto>> GetCategoriesAsync(
        CancellationToken ct = default
    )
    {
        return await _context
            .Categories.AsNoTracking()
            .OrderBy(c => c.Libelle)
            .Select(c => new CategorieDto(c.Id, c.Libelle))
            .ToListAsync(ct);
    }

    public async Task<CategorieDto?> GetCategorieByIdAsync(int id, CancellationToken ct = default)
    {
        return await _context
            .Categories.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategorieDto(c.Id, c.Libelle))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ServiceResult<CategorieDto>> CreateCategorieAsync(
        UpsertCategorieRequest request,
        CancellationToken ct = default
    )
    {
        var libelle = request.Libelle.Trim();
        if (await _context.Categories.AnyAsync(c => c.Libelle.ToLower() == libelle.ToLower(), ct))
        {
            return ServiceResult<CategorieDto>.Fail(
                "Cette catégorie existe déjà.",
                ServiceErrorType.Conflict
            );
        }

        var categorie = new Categorie { Libelle = libelle };
        _context.Categories.Add(categorie);
        await _context.SaveChangesAsync(ct);

        return ServiceResult<CategorieDto>.Ok(new CategorieDto(categorie.Id, categorie.Libelle));
    }

    public async Task<ServiceResult<CategorieDto>> UpdateCategorieAsync(
        int id,
        UpsertCategorieRequest request,
        CancellationToken ct = default
    )
    {
        var categorie = await _context.Categories.FindAsync([id], ct);
        if (categorie is null)
        {
            return ServiceResult<CategorieDto>.Fail(
                "Catégorie introuvable.",
                ServiceErrorType.NotFound
            );
        }

        var libelle = request.Libelle.Trim();
        if (
            await _context.Categories.AnyAsync(
                c => c.Libelle.ToLower() == libelle.ToLower() && c.Id != id,
                ct
            )
        )
        {
            return ServiceResult<CategorieDto>.Fail(
                "Une autre catégorie porte déjà ce libellé.",
                ServiceErrorType.Conflict
            );
        }

        categorie.Libelle = libelle;
        await _context.SaveChangesAsync(ct);

        return ServiceResult<CategorieDto>.Ok(new CategorieDto(categorie.Id, categorie.Libelle));
    }

    public async Task<ServiceResult<bool>> DeleteCategorieAsync(
        int id,
        CancellationToken ct = default
    )
    {
        var categorie = await _context.Categories.FindAsync([id], ct);
        if (categorie is null)
        {
            return ServiceResult<bool>.Fail("Catégorie introuvable.", ServiceErrorType.NotFound);
        }

        var hasLivres = await _context.Livres.AnyAsync(l => l.CategorieId == id, ct);
        if (hasLivres)
        {
            return ServiceResult<bool>.Fail(
                "Impossible de supprimer une catégorie liée à au moins un livre.",
                ServiceErrorType.Conflict
            );
        }

        _context.Categories.Remove(categorie);
        await _context.SaveChangesAsync(ct);
        return ServiceResult<bool>.Ok(true);
    }
}
