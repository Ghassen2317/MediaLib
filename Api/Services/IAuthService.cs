using Shared.DTOs;

namespace Api.Services;

public interface IAuthService
{
    Task<ServiceResult<UserProfileDto>> RegisterAsync(
        RegisterRequest request,
        CancellationToken ct = default
    );
    Task<ServiceResult<AuthResponseDto>> LoginAsync(
        LoginRequest request,
        CancellationToken ct = default
    );
    Task<ServiceResult<AuthResponseDto>> RefreshAsync(
        string refreshToken,
        CancellationToken ct = default
    );
    Task<ServiceResult<bool>> LogoutAsync(string refreshToken, CancellationToken ct = default);
    Task<UserProfileDto?> GetProfileAsync(string userId, CancellationToken ct = default);
    Task<ServiceResult<UserProfileDto>> UpdateProfileAsync(
        string userId,
        UpdateProfileRequest request,
        CancellationToken ct = default
    );
}
