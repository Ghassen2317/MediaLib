namespace Shared.DTOs;

public sealed class AdminUserDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string NomComplet { get; set; } = string.Empty;
    public string Role { get; set; } = "Membre";
    public bool EstActif { get; set; } = true;
}

public sealed class UpdateUserRoleRequest
{
    public string Role { get; set; } = "Membre";
}

public sealed class ToggleUserStatusRequest
{
    public bool EstActif { get; set; }
}
