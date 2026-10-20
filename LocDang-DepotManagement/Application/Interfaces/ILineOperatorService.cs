using LocDang_DepotManagement.Application.DTOs.LineOperators;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface ILineOperatorService
{
    Task<IReadOnlyList<LineOperatorDto>> ListAsync(string? search = null, CancellationToken ct = default);
    Task<LineOperatorDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<LineOperatorDto> CreateAsync(LineOperatorCreateRequest request, CancellationToken ct = default);
}

