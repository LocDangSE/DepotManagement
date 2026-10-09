using LocDang_DepotManagement.Application.DTOs.Common;
using LocDang_DepotManagement.Application.DTOs.Containers;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IContainerService
{
    Task<PagedResult<ContainerSummaryDto>> SearchAsync(string? status, string? ownerCode, string? type, CancellationToken ct = default);
    Task<ContainerDetailsDto?> GetAsync(string containerNo, CancellationToken ct = default);
    Task<ContainerDetailsDto> CreateAsync(ContainerCreateRequest request, CancellationToken ct = default);
    Task<ContainerDetailsDto?> UpdateAsync(string containerNo, ContainerUpdateRequest request, CancellationToken ct = default);
}
