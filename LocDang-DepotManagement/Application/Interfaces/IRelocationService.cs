using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.DTOs.Rehandle;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IRelocationService
{
    Task<IReadOnlyList<RelocationOptionDto>> GetOptionsAsync(string containerNo, CancellationToken ct = default);
    Task<MovementDto?> GetPendingAsync(string containerNo, CancellationToken ct = default);
    Task<MovementDto> CreateAsync(string containerNo, RelocationRequest request, string? ipAddress, CancellationToken ct = default);
    Task<MovementDto?> CompleteAsync(string containerNo, Guid movementId, string? ipAddress, CancellationToken ct = default);
    Task<IReadOnlyList<BlockingContainerDto>> GetBlockingAsync(string containerNo, CancellationToken ct = default);
    Task<RetrievalPlanDto?> GetPlanAsync(string containerNo, CancellationToken ct = default);
    Task<RehandleContextDto?> GetRehandleContextAsync(string? containerNumber, string? orderNumber, Guid? deliveryOrderId, CancellationToken ct = default);
}
