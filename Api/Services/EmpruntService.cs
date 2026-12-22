using Api.Data;
using Api.Entities;
using Microsoft.EntityFrameworkCore;
using Shared.DTOs;

namespace Api.Services;

public class EmpruntService : IEmpruntService
{
    private const int MaxEmpruntsActifs = 5;
    private const int DureeEmpruntsJours = 21;

    private readonly MediaLibDbContext _context;

    public EmpruntService(MediaLibDbContext context)
    {
        _context = context;
    }

    public async Task<ServiceResult<EmpruntDto>> EmprunterLivresAsync(
        CreateEmpruntRequest request,
        string callerUserId,
        bool isStaff,
        CancellationToken ct = default
    )
    {
        var userIdCible =
            isStaff && !string.IsNullOrWhiteSpace(request.UtilisateurId)
                ? request.UtilisateurId.Trim()
                : callerUserId;

        var utilisateur = await _context.Users.FindAsync([userIdCible], ct);

        if (utilisateur is null)
            return ServiceResult<EmpruntDto>.Fail(
                "Utilisateur introuvable",
                ServiceErrorType.NotFound
            );

        var activeCount = await _context.Emprunts.CountAsync(
            e => e.UtilisateurId == userIdCible && e.DateRetourEffective == null,
            ct
        );

        if (activeCount >= MaxEmpruntsActifs)
            return ServiceResult<EmpruntDto>.Fail(
                $"L'utilisateur a déjà atteint la limite de {MaxEmpruntsActifs} emprunts en cours.",
                ServiceErrorType.Conflict
            );

        await using var tx = await _context.Database.BeginTransactionAsync(ct);

        var livre = await _context.Livres.FindAsync([request.LivreId], ct);
        if (livre is null)
        {
            return ServiceResult<EmpruntDto>.Fail("Livre introuvable.", ServiceErrorType.NotFound);
        }

        if (livre.NombreDisponibles <= 0)
            return ServiceResult<EmpruntDto>.Fail(
                "Aucun exemplaire disponible pour ce livre.",
                ServiceErrorType.Conflict
            );

        var now = DateTime.UtcNow;
        var emprunt = new Emprunt
        {
            LivreId = livre.Id,
            UtilisateurId = utilisateur.Id,
            DateEmprunt = now,
            DateRetourPrevue = now.AddDays(DureeEmpruntsJours),
            DateRetourEffective = null,
        };

        livre.NombreDisponibles -= 1;

        _context.Emprunts.Add(emprunt);
        await _context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceResult<EmpruntDto>.Ok(ToDto(emprunt, livre, utilisateur, now));
    }

    public async Task<IReadOnlyList<EmpruntDto>> GetMesEmpruntsAsync(
        string userId,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        return await _context
            .Emprunts.AsNoTracking()
            .Include(e => e.Livre)
            .Include(e => e.Utilisateur)
            .Where(e => e.UtilisateurId == userId)
            .OrderByDescending(e => e.DateEmprunt)
            .Select(e => new EmpruntDto(
                e.Id,
                e.LivreId,
                e.Livre.Titre,
                e.UtilisateurId,
                $"{e.Utilisateur.Prenom} {e.Utilisateur.Nom}".Trim(),
                e.DateEmprunt,
                e.DateRetourPrevue,
                e.DateRetourEffective,
                e.DateRetourEffective == null && e.DateRetourPrevue < now
            ))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<EmpruntDto>> GetTousEmpruntsAsync(
        bool? enRetard,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        var query = _context
            .Emprunts.AsNoTracking()
            .Include(e => e.Livre)
            .Include(e => e.Utilisateur)
            .AsQueryable();

        if (enRetard == true)
        {
            query = query.Where(e => e.DateRetourEffective == null && e.DateRetourPrevue < now);
        }

        return await query
            .OrderByDescending(e => e.DateEmprunt)
            .Select(e => new EmpruntDto(
                e.Id,
                e.LivreId,
                e.Livre.Titre,
                e.UtilisateurId,
                $"{e.Utilisateur.Prenom} {e.Utilisateur.Nom}".Trim(),
                e.DateEmprunt,
                e.DateRetourPrevue,
                e.DateRetourEffective,
                e.DateRetourEffective == null && e.DateRetourPrevue < now
            ))
            .ToListAsync(ct);
    }

    public async Task<ServiceResult<EmpruntDto>> RetournerEmpruntsAsync(
        int empruntId,
        CancellationToken ct = default
    )
    {
        await using var tx = await _context.Database.BeginTransactionAsync(ct);

        var emprunt = await _context
            .Emprunts.Include(e => e.Livre)
            .Include(e => e.Utilisateur)
            .FirstOrDefaultAsync(e => e.Id == empruntId, ct);

        if (emprunt is null)
        {
            return ServiceResult<EmpruntDto>.Fail(
                "Emprunt introuvable.",
                ServiceErrorType.NotFound
            );
        }

        if (emprunt.DateRetourEffective is not null)
        {
            return ServiceResult<EmpruntDto>.Fail(
                "Ce livre a déjà été retourné.",
                ServiceErrorType.Conflict
            );
        }

        var now = DateTime.UtcNow;
        emprunt.DateRetourEffective = now;
        emprunt.Livre.NombreDisponibles = Math.Min(
            emprunt.Livre.NombreExemplaires,
            emprunt.Livre.NombreDisponibles + 1
        );

        await _context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceResult<EmpruntDto>.Ok(
            ToDto(emprunt, emprunt.Livre, emprunt.Utilisateur, now)
        );
    }

    private static EmpruntDto ToDto(Emprunt emprunt, Livre livre, Utilisateur user, DateTime now) =>
        new(
            emprunt.Id,
            emprunt.LivreId,
            livre.Titre,
            user.Id,
            $"{user.Prenom} {user.Nom}".Trim(),
            emprunt.DateEmprunt,
            emprunt.DateRetourPrevue,
            emprunt.DateRetourEffective,
            emprunt.DateRetourEffective == null && emprunt.DateRetourPrevue < now
        );
}
