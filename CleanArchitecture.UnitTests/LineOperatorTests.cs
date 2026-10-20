using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.LineOperators;
using LocDang_DepotManagement.Application.DTOs.LineOperators;
using LocDang_DepotManagement.Application.Interfaces;
using LocDang_DepotManagement.Application.Services;
using Xunit;

namespace CleanArchitecture.UnitTests;

public sealed class LineOperatorTests
{
    private sealed class FakeLineOperatorRepository : ILineOperatorRepository
    {
        public readonly List<LineOperator> Items = [];

        public Task<LineOperator?> GetByIdAsync(Guid id, CancellationToken ct = default)
            => Task.FromResult(Items.FirstOrDefault(x => x.Id == id));

        public Task<IReadOnlyList<LineOperator>> ListAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<LineOperator>>(Items.ToList());

        public Task AddAsync(LineOperator entity, CancellationToken ct = default)
        {
            Items.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(LineOperator entity) { }
        public void Remove(LineOperator entity) => Items.Remove(entity);

        public Task<LineOperator?> FindByCodeAsync(string code, CancellationToken ct = default)
            => Task.FromResult(Items.FirstOrDefault(x => string.Equals(x.Code, code.Trim(), StringComparison.OrdinalIgnoreCase)));

        public Task<IReadOnlyList<LineOperator>> ListActiveAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<LineOperator>>(Items.Where(x => x.IsActive).ToList());
    }

    private sealed class FakeAuditLogRepository : IAuditLogRepository
    {
        public readonly List<AuditLog> Logs = [];
        public Task AddAsync(AuditLog log, CancellationToken ct = default)
        {
            Logs.Add(log);
            return Task.CompletedTask;
        }

        public Task<AuditLog?> GetByIdAsync(Guid id, CancellationToken ct = default)
            => Task.FromResult(Logs.FirstOrDefault(x => x.Id == id));

        public Task<IReadOnlyList<AuditLog>> ListAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<AuditLog>>(Logs);

        public void Update(AuditLog entity) { }
        public void Remove(AuditLog entity) => Logs.Remove(entity);

        public Task<(IReadOnlyList<AuditLog> Items, int TotalCount)> SearchAsync(AuditLogSearchCriteria criteria, int page, int pageSize, CancellationToken ct = default)
            => Task.FromResult<(IReadOnlyList<AuditLog> Items, int TotalCount)>((Logs, Logs.Count));
    }

    private sealed class FakeCurrentUserService : ICurrentUserService
    {
        public Guid? UserId => Guid.Parse("11111111-1111-1111-1111-111111111111");
        public string? Username => "test-admin";
        public string? Role => "Admin";
    }

    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset UtcNow => DateTimeOffset.Parse("2026-10-16T08:00:00Z");
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCallCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }

        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default)
            => action(ct);

        public Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default)
            => action(ct);
    }

    private (LineOperatorService service, FakeLineOperatorRepository repo, FakeAuditLogRepository auditRepo, FakeUnitOfWork uow) CreateService()
    {
        var repo = new FakeLineOperatorRepository();
        var auditRepo = new FakeAuditLogRepository();
        var user = new FakeCurrentUserService();
        var clock = new FakeDateTimeProvider();
        var uow = new FakeUnitOfWork();
        var service = new LineOperatorService(repo, auditRepo, user, clock, uow);
        return (service, repo, auditRepo, uow);
    }

    [Fact]
    public void Domain_Create_SetsProperties_UppercaseCode_Active()
    {
        var op = LineOperator.Create("tstl", "TST Line");
        Assert.NotEqual(Guid.Empty, op.Id);
        Assert.Equal("TSTL", op.Code);
        Assert.Equal("TST Line", op.Name);
        Assert.True(op.IsActive);
    }

    [Theory]
    [InlineData("", "Valid Name")]
    [InlineData("   ", "Valid Name")]
    [InlineData("CODE", "")]
    [InlineData("CODE", "   ")]
    public void Domain_Create_InvalidInput_ThrowsDomainException(string code, string name)
    {
        var ex = Assert.Throws<DomainException>(() => LineOperator.Create(code, name));
        Assert.Equal(ErrorCodes.InvalidValue, ex.ErrorCode);
    }

    [Fact]
    public async Task Service_ListAsync_Empty_ReturnsEmpty()
    {
        var (service, _, _, _) = CreateService();
        var result = await service.ListAsync();
        Assert.Empty(result);
    }

    [Fact]
    public async Task Service_ListAsync_ReturnsActive_SortedByName()
    {
        var (service, repo, _, _) = CreateService();
        repo.Items.Add(LineOperator.Create("ZIM", "Zim Integrated Shipping"));
        repo.Items.Add(LineOperator.Create("CMA", "CMA CGM Group"));
        repo.Items.Add(LineOperator.Create("MSC", "Mediterranean Shipping Company"));

        var result = await service.ListAsync();
        Assert.Equal(3, result.Count);
        Assert.Equal("CMA CGM Group", result[0].Name);
        Assert.Equal("Mediterranean Shipping Company", result[1].Name);
        Assert.Equal("Zim Integrated Shipping", result[2].Name);
    }

    [Fact]
    public async Task Service_ListAsync_Search_FiltersByCodeOrName()
    {
        var (service, repo, _, _) = CreateService();
        repo.Items.Add(LineOperator.Create("CMA", "CMA CGM Group"));
        repo.Items.Add(LineOperator.Create("ONE", "Ocean Network Express"));
        repo.Items.Add(LineOperator.Create("TSTL", "TST Line"));

        var byName = await service.ListAsync("ocean");
        Assert.Single(byName);
        Assert.Equal("ONE", byName[0].Code);

        var byCode = await service.ListAsync("TST");
        Assert.Single(byCode);
        Assert.Equal("TSTL", byCode[0].Code);
    }

    [Fact]
    public async Task Service_CreateAsync_Success_AddsEntity_WritesAuditLog()
    {
        var (service, repo, auditRepo, uow) = CreateService();
        var req = new LineOperatorCreateRequest("  tstl  ", "  TST Line  ");

        var result = await service.CreateAsync(req);

        Assert.Equal("TSTL", result.Code);
        Assert.Equal("TST Line", result.Name);
        Assert.True(result.IsActive);
        Assert.Single(repo.Items);
        Assert.Single(auditRepo.Logs);
        Assert.Equal("Line operator created", auditRepo.Logs[0].Description);
        Assert.Equal(1, uow.SaveChangesCallCount);
    }

    [Theory]
    [InlineData("", "Valid Name")]
    [InlineData("T", "Valid Name")] // Length < 2
    [InlineData("TOOLONGLINEOP", "Valid Name")] // Length > 10
    [InlineData("TSTL", "")] // Empty name
    public async Task Service_CreateAsync_InvalidInput_ThrowsDomainException(string code, string name)
    {
        var (service, _, _, _) = CreateService();
        var req = new LineOperatorCreateRequest(code, name);

        var ex = Assert.ThrowsAsync<DomainException>(() => service.CreateAsync(req));
        var error = await ex;
        Assert.Equal(ErrorCodes.InvalidValue, error.ErrorCode);
    }

    [Fact]
    public async Task Service_CreateAsync_DuplicateCode_ThrowsConflictCode()
    {
        var (service, repo, _, _) = CreateService();
        repo.Items.Add(LineOperator.Create("TSTL", "Existing Line"));

        var req = new LineOperatorCreateRequest("tstl", "New Line Name");
        var ex = await Assert.ThrowsAsync<DomainException>(() => service.CreateAsync(req));
        Assert.Equal("LINE_OPERATOR_CODE_ALREADY_EXISTS", ex.ErrorCode);
    }
}
