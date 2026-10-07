using CleanArchitecture.Domain.Entities.LineOperators;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence.Repositories;

public sealed class LineOperatorRepository(AppDbContext db)
    : Repository<LineOperator>(db), ILineOperatorRepository
{
    public async Task<LineOperator?> FindByCodeAsync(string code, CancellationToken ct = default) =>
        await Db.LineOperators.AsNoTracking()
            .SingleOrDefaultAsync(o => o.Code == code.Trim().ToUpper(), ct);

    public async Task<IReadOnlyList<LineOperator>> ListActiveAsync(CancellationToken ct = default) =>
        await Db.LineOperators.AsNoTracking().Where(o => o.IsActive)
            .OrderBy(o => o.Code).ToListAsync(ct);
}
