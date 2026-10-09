using LocDang_DepotManagement.Application.DTOs.Containers;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.DTOs.Audits;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface ILifecycleService
{
    Task<LifecycleSummaryDto?> GetAsync(string containerNo, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogDto>> GetHistoryAsync(string containerNo, CancellationToken ct = default);
    Task<LifecycleSummaryDto> GateInAsync(GateInRequest request, string? ipAddress, CancellationToken ct = default);
    Task<LifecycleSummaryDto> GateOutAsync(GateOutRequest request, string? ipAddress, CancellationToken ct = default);
    Task<LifecycleSummaryDto?> UpdateConditionAsync(string containerNo, ConditionUpdateRequest request, string? ipAddress, CancellationToken ct = default);
    Task<LifecycleSummaryDto?> UpdateGradeAsync(string containerNo, GradeUpdateRequest request, string? ipAddress, CancellationToken ct = default);
    Task<LifecycleSummaryDto?> MoveAsync(string containerNo, MoveRequest request, string? ipAddress, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogDto>> GetConditionHistoryAsync(string containerNo, CancellationToken ct = default);
}
