using CleanArchitecture.Domain.Entities.Movements;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.ValueObjects;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IMovementRepository : IRepository<ContainerMovement>
{
    Task<ContainerMovement?> GetPendingAsync(Guid containerId, CancellationToken ct = default);
    Task<IReadOnlyList<ContainerMovement>> ListByContainerAsync(Guid containerId, CancellationToken ct = default);
    Task<IReadOnlyList<YardPosition>> GetBlockingOptionsAsync(string blockCode, ContainerSize size, CancellationToken ct = default);
}
