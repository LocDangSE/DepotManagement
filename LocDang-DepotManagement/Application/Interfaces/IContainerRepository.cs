using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.ValueObjects;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IContainerRepository : IRepository<Container>
{
    Task<Container?> FindByNumberAsync(string containerNumber, CancellationToken ct = default);
    Task<Container?> GetForUpdateByNumberAsync(string containerNumber, CancellationToken ct = default);
    Task<bool> ExistsByNumberAsync(string containerNumber, CancellationToken ct = default);
    Task<IReadOnlyList<Container>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
    Task<ContainerStay?> GetOpenStayAsync(Guid containerId, CancellationToken ct = default);
    Task<bool> HasOpenStayAsync(Guid containerId, CancellationToken ct = default);
    Task<IReadOnlyList<Container>> GetInYardByBlockAsync(
        string blockCode,
        int page,
        int pageSize,
        CancellationToken ct = default);
    Task<Container?> GetAtPositionAsync(
        string blockCode,
        int bay,
        int row,
        int tier,
        CancellationToken ct = default);
    Task<int> AssignSlotsAsync(
        IReadOnlyCollection<Guid> slotIds,
        Guid containerId,
        ContainerSize size,
        CancellationToken ct = default);
}
