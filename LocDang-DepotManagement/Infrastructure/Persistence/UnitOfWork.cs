using CleanArchitecture.Domain;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence;

public sealed class UnitOfWork(AppDbContext db) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            return await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new DomainException(ErrorCodes.InvalidValue,
                "Dữ liệu đã thay đổi, hãy tải lại.", ex);
        }
        catch (DbUpdateException ex) when (IsUniqueIndexViolation(ex, "UX_ContainerStays_OneOpenStay"))
        {
            throw new DomainException(ErrorCodes.BusinessRule12,
                "Container already has an active stay.", ex);
        }
        catch (DbUpdateException ex) when (IsUniqueIndexViolation(ex, "UX_YardSlots_BlockPosition"))
        {
            throw new DomainException(ErrorCodes.BusinessRule10,
                "A slot coordinate was claimed concurrently; placement must be recalculated.", ex);
        }
        catch (DbUpdateException ex)
        {
            throw new DomainException(ErrorCodes.InvalidValue,
                "Dữ liệu vi phạm ràng buộc duy nhất hoặc ràng buộc dữ liệu.", ex);
        }
    }

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> work, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            try
            {
                await work(ct);
                await SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            catch (DomainException ex) when (ex.ErrorCode == ErrorCodes.BusinessRule10)
            {
                await transaction.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                throw;
            }
            catch
            {
                await transaction.RollbackAsync(ct);
                throw;
            }
        });
    }

    private static bool IsUniqueIndexViolation(DbUpdateException exception, string indexName) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 } sqlException &&
        sqlException.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
}
