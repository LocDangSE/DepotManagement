using CleanArchitecture.Domain.Constants.Enums;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.DTOs.Yards;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IPlacementService
{
    Task<LocationCandidateDto?> GetCandidateAsync(ContainerSize size, string? blockCode, CancellationToken ct = default);
}
