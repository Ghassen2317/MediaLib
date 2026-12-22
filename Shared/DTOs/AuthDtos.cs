using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs;

public class RegisterRequest
{
    [Required, StringLength(120, MinimumLength = 1)]
    public string Nom { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 1)]
    public string Prenom { get; set; } = string.Empty;

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8, ErrorMessage = "Le mot de passe doit contenir au moins 8 caractères.")]
    public string Password { get; set; } = string.Empty;
}

public class LoginRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}

public class RefreshTokenRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;
}

public record UserProfileDto(
    string Id,
    string Email,
    string Nom,
    string Prenom,
    DateTime DateInscription,
    IReadOnlyList<string> Roles
);

public class UpdateProfileRequest
{
    [Required, StringLength(120, MinimumLength = 1)]
    public string Nom { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 1)]
    public string Prenom { get; set; } = string.Empty;
}

public record AuthResponseDto(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    UserProfileDto User
);
