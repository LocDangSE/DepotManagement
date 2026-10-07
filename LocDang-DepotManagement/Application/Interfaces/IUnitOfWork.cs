namespace LocDang_DepotManagement.Application.Interfaces;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> work,
        CancellationToken ct = default);
}
