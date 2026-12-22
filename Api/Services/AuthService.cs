using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Api.Data;
using Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Shared.DTOs;

namespace Api.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<Utilisateur> _userManager;
    private readonly SignInManager<Utilisateur> _signInManager;
    private readonly MediaLibDbContext _context;
    private readonly IConfiguration _config;

    public AuthService(
        UserManager<Utilisateur> userManager,
        SignInManager<Utilisateur> signInManager,
        MediaLibDbContext context,
        IConfiguration config
    )
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
        _config = config;
    }

    public async Task<ServiceResult<UserProfileDto>> RegisterAsync(
        RegisterRequest request,
        CancellationToken ct = default
    )
    {
        var email = request.Email.Trim();
        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            return ServiceResult<UserProfileDto>.Fail(
                "Un compte avec cet e-mail existe déjà.",
                ServiceErrorType.Conflict
            );
        }

        var user = new Utilisateur
        {
            UserName = email,
            Email = email,
            Nom = request.Nom.Trim(),
            Prenom = request.Prenom.Trim(),
            DateInscription = DateTime.UtcNow,
            LockoutEnabled = true,
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);

        if (!createResult.Succeeded)
        {
            var errors = string.Join(" ", createResult.Errors.Select(e => e.Description));
            return ServiceResult<UserProfileDto>.Fail(errors, ServiceErrorType.Validation);
        }

        await _userManager.AddToRoleAsync(user, "Membre");

        var profile = new UserProfileDto(
            user.Id,
            user.Email!,
            user.Nom,
            user.Prenom,
            user.DateInscription,
            ["Membre"]
        );

        return ServiceResult<UserProfileDto>.Ok(profile);
    }

    public async Task<ServiceResult<AuthResponseDto>> LoginAsync(
        LoginRequest request,
        CancellationToken ct = default
    )
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());

        if (user is null)
        {
            return ServiceResult<AuthResponseDto>.Fail(
                "Identifiants invalides.",
                ServiceErrorType.Validation
            );
        }

        var signInResult = await _signInManager.CheckPasswordSignInAsync(
            user,
            request.Password,
            lockoutOnFailure: true
        );

        if (signInResult.IsLockedOut)
            return ServiceResult<AuthResponseDto>.Fail(
                "Compte temporairement verrouillé après plusieurs tentatives infructueuses.",
                ServiceErrorType.Forbidden
            );

        if (!signInResult.Succeeded)
        {
            return ServiceResult<AuthResponseDto>.Fail(
                "Identifiants invalides.",
                ServiceErrorType.Validation
            );
        }

        var authResponse = await IssueTokensAsync(user, ct);
        return ServiceResult<AuthResponseDto>.Ok(authResponse);
    }

    public async Task<ServiceResult<AuthResponseDto>> RefreshAsync(
        string refreshToken,
        CancellationToken ct = default
    )
    {
        var hash = HashToken(refreshToken.Trim());
        var stored = await _context
            .RefreshTokens.Include(rt => rt.Utilisateur)
            .FirstOrDefaultAsync(rt => rt.TokenHash == hash, ct);

        if (stored is null || !stored.IsActive)
        {
            return ServiceResult<AuthResponseDto>.Fail(
                "Refresh token invalide ou expiré.",
                ServiceErrorType.Validation
            );
        }

        if (await _userManager.IsLockedOutAsync(stored.Utilisateur))
        {
            return ServiceResult<AuthResponseDto>.Fail(
                "Compte verrouillé ou désactivé.",
                ServiceErrorType.Forbidden
            );
        }

        stored.RevokedAt = DateTime.UtcNow;
        var authResponse = await IssueTokensAsync(stored.Utilisateur, ct);
        return ServiceResult<AuthResponseDto>.Ok(authResponse);
    }

    public async Task<ServiceResult<bool>> LogoutAsync(
        string refreshToken,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return ServiceResult<bool>.Ok(true);
        }

        var hash = HashToken(refreshToken.Trim());
        var stored = await _context.RefreshTokens.FirstOrDefaultAsync(
            rt => rt.TokenHash == hash,
            ct
        );
        if (stored is not null && stored.RevokedAt is null)
        {
            stored.RevokedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(ct);
        }

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<UserProfileDto?> GetProfileAsync(
        string userId,
        CancellationToken ct = default
    )
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return null;

        var roles = await _userManager.GetRolesAsync(user);

        return new UserProfileDto(
            user.Id,
            user.Email ?? string.Empty,
            user.Nom,
            user.Prenom,
            user.DateInscription,
            roles.ToList()
        );
    }

    public async Task<ServiceResult<UserProfileDto>> UpdateProfileAsync(
        string userId,
        UpdateProfileRequest request,
        CancellationToken ct = default
    )
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult<UserProfileDto>.Fail(
                "Utilisateur introuvable.",
                ServiceErrorType.NotFound
            );

        user.Nom = request.Nom.Trim();
        user.Prenom = request.Prenom.Trim();

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            return ServiceResult<UserProfileDto>.Fail(
                string.Join(" ", updateResult.Errors.Select(e => e.Description)),
                ServiceErrorType.Validation
            );
        }

        return ServiceResult<UserProfileDto>.Ok(
            (await GetProfileAsync(userId, ct))!
        );
    }

    private async Task<AuthResponseDto> IssueTokensAsync(Utilisateur user, CancellationToken ct)
    {
        var jwtKey = _config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
        {
            throw new InvalidOperationException(
                "Jwt:Key doit etre configure et au moinsde longueur 32 bytes."
            );
        }

        var roles = await _userManager.GetRolesAsync(user);
        var now = DateTime.UtcNow;

        var accessMinutes = _config.GetValue("Jwt:AccessTokenMinutes", 15);
        var refreshDays = _config.GetValue("Jwt:RefreshTokenDays", 7);

        var accessExpires = now.AddMinutes(accessMinutes);
        var refreshExpires = now.AddDays(refreshDays);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Name, $"{user.Prenom} {user.Nom}".Trim()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var keyBytes = Encoding.UTF8.GetBytes(jwtKey);
        var creds = new SigningCredentials(
            new SymmetricSecurityKey(keyBytes),
            SecurityAlgorithms.HmacSha256
        );

        var jwt = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            notBefore: now,
            expires: accessExpires,
            signingCredentials: creds
        );

        var accessToken = new JwtSecurityTokenHandler().WriteToken(jwt);
        var rawRefreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        _context.RefreshTokens.Add(
            new RefreshToken
            {
                TokenHash = HashToken(rawRefreshToken),
                UtilisateurId = user.Id,
                CreatedAt = now,
                ExpiresAt = refreshExpires,
            }
        );

        await _context.SaveChangesAsync(ct);

        var profile = new UserProfileDto(
            user.Id,
            user.Email ?? string.Empty,
            user.Nom,
            user.Prenom,
            user.DateInscription,
            roles.ToList()
        );

        return new AuthResponseDto(
            accessToken,
            accessExpires,
            rawRefreshToken,
            refreshExpires,
            profile
        );
    }

    private static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }
}
