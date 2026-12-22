using Shared.DTOs;

namespace Api.Services;

public interface IEmpruntService
{
    Task<ServiceResult<EmpruntDto>> EmprunterLivresAsync(
        CreateEmpruntRequest request,
        string callerUserId,
        bool isStaff,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<EmpruntDto>> GetMesEmpruntsAsync(
        string userId,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<EmpruntDto>> GetTousEmpruntsAsync(
        bool? enRetard,
        CancellationToken ct = default
    );
    Task<ServiceResult<EmpruntDto>> RetournerEmpruntsAsync(
        int empruntId,
        CancellationToken ct = default
    );
}
