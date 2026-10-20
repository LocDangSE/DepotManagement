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
                "Dữ liệu đã thay đổi đồng thời bởi tác vụ khác, vui lòng tải lại.", ex);
        }
        catch (DbUpdateException ex) when (IsUniqueIndexViolation(ex, "UX_ContainerStays_OneOpenStay"))
        {
            throw new DomainException(ErrorCodes.BusinessRule12,
                "Container đã có một lượt lưu bãi (Stay) đang hoạt động.", ex);
        }
        catch (DbUpdateException ex) when (IsUniqueIndexViolation(ex, "UX_YardSlots_BlockPosition"))
        {
            throw new DomainException(ErrorCodes.BusinessRule10,
                "Tọa độ vị trí slot đã bị chiếm đồng thời; cần tính toán lại vị trí xếp dỡ.", ex);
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
