using Shared.DTOs;

namespace Api.Services;

public interface ILivreService
{
    Task<PagedResult<LivreSummaryDto>> GetLivresAsync(
        string? search,
        int? categorieId,
        string? sortBy,
        bool descending,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    Task<LivreDetailDto?> GetLivreByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<LivreDetailDto>> CreateLivreAsync(
        CreateLivreRequest request,
        CancellationToken ct = default
    );
    Task<ServiceResult<LivreDetailDto>> UpdateLivreAsync(
        int id,
        UpdateLivreRequest request,
        CancellationToken ct = default
    );
    Task<ServiceResult<bool>> DeleteLivreAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<AuteurDto>> GetAuteursAsync(CancellationToken ct = default);
    Task<AuteurDto?> GetAuteurByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<AuteurDto>> CreateAuteurAsync(
        UpsertAuteurRequest request,
        CancellationToken ct = default
    );
    Task<ServiceResult<AuteurDto>> UpdateAuteurAsync(
        int id,
        UpsertAuteurRequest request,
        CancellationToken ct = default
    );
    Task<ServiceResult<bool>> DeleteAuteurAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<CategorieDto>> GetCategoriesAsync(CancellationToken ct = default);
    Task<CategorieDto?> GetCategorieByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<CategorieDto>> CreateCategorieAsync(
        UpsertCategorieRequest request,
        CancellationToken ct = default
    );
    Task<ServiceResult<CategorieDto>> UpdateCategorieAsync(
        int id,
        UpsertCategorieRequest request,
        CancellationToken ct = default
    );
    Task<ServiceResult<bool>> DeleteCategorieAsync(int id, CancellationToken ct = default);
}
