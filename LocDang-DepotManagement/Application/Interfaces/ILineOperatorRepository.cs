using CleanArchitecture.Domain.Entities.LineOperators;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface ILineOperatorRepository : IRepository<LineOperator>
{
    Task<LineOperator?> FindByCodeAsync(string code, CancellationToken ct = default);
    Task<IReadOnlyList<LineOperator>> ListActiveAsync(CancellationToken ct = default);
}
