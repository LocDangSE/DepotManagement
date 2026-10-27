using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.Entities.LineOperators;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.Utilities;
using CleanArchitecture.Domain.ValueObjects;
using CleanArchitecture.Infrastructure.Persistence;
using CleanArchitecture.Infrastructure.Persistence.Repositories;
using LocDang_DepotManagement.Application.DTOs.Containers;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using LocDang_DepotManagement.Application.Services;
using LocDang_DepotManagement.Application.Features.Lifecycle.Commands.GateIn;
using LocDang_DepotManagement.Application.Features.Yards.Commands.UpdateBlock;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CleanArchitecture.UnitTests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DEPOT_TEST_SQLSERVER")))
            Skip = "Set DEPOT_TEST_SQLSERVER to an isolated SQL Server connection string to run database concurrency tests.";
    }
}

public sealed class SqlServerConcurrencyTests
{
    [SqlServerFact]
    public async Task ConcurrentTwentyFootGateInsAllocateDistinctSlots()
    {
        await using var database = await TestDatabase.CreateAsync(
            Block.Create("CON20", BlockType.Mixed, 49, 1, 1),
            ownerId => Enumerable.Range(1, 24).Select(index => CreateContainer(ContainerSize.Feet20, index, ownerId)));

        var requests = Enumerable.Range(1, 24)
            .Select(index => RunGateInAsync(database, ContainerNumberFor(index), database.BlockId, index));
        var placements = await Task.WhenAll(requests);

        Assert.Equal(24, placements.Length);
        Assert.All(placements, placement => Assert.NotNull(placement.CurrentPosition));
        Assert.Equal(24, placements.Select(placement => placement.CurrentPosition).Distinct().Count());
    }

    [SqlServerFact]
    public async Task ConcurrentTwentyAndFortyFootGateInsNeverOverlapSlots()
    {
        var sizes = Enumerable.Range(1, 8)
            .Select(index => (index, ContainerSize.Feet20))
            .Concat(Enumerable.Range(9, 12).Select(index => (index, ContainerSize.Feet40)))
            .ToArray();
        await using var database = await TestDatabase.CreateAsync(
            Block.Create("MIXED", BlockType.Mixed, 63, 1, 1),
            ownerId => sizes.Select(item => CreateContainer(item.Item2, item.index, ownerId)));

        await Task.WhenAll(sizes.Select(item =>
            RunGateInAsync(database, ContainerNumberFor(item.index), database.BlockId, item.index)));

        await using var db = database.CreateDbContext();
        var occupied = await db.YardSlots
            .Where(slot => slot.IsOccupied)
            .ToListAsync();
        var identities = occupied.Select(slot => (
            slot.Position.BlockCode, slot.Position.Bay, slot.Position.Row, slot.Position.Tier));
        Assert.Equal(identities.Count(), identities.Distinct().Count());

        var byContainer = occupied
            .Where(slot => slot.ContainerId.HasValue)
            .GroupBy(slot => slot.ContainerId!.Value)
            .ToDictionary(group => group.Key, group => group.ToArray());
        foreach (var (index, size) in sizes)
        {
            var id = database.ContainerIds[index];
            var owned = byContainer[id];
            Assert.Equal(size == ContainerSize.Feet20 ? 1 : 2, owned.Length);
            if (size == ContainerSize.Feet40)
            {
                var container = await db.Containers.Include(item => item.Stays)
                    .SingleAsync(item => item.Id == id);
                var pair = BayPair.FromEvenBay(container.OpenStay!.CurrentPosition!.Bay);
                Assert.Equal(
                    new[] { pair.FirstOddBay, pair.SecondOddBay },
                    owned.Select(slot => slot.Position.Bay).Order().ToArray());
                Assert.Single(owned.Select(slot => (slot.Position.Row, slot.Position.Tier)).Distinct());
            }
        }
    }

    [SqlServerFact]
    public async Task ConcurrentGateInsForSameContainerCreateOnlyOneOpenStay()
    {
        await using var database = await TestDatabase.CreateAsync(
            Block.Create("SAME", BlockType.Mixed, 9, 1, 1),
            ownerId => [CreateContainer(ContainerSize.Feet20, 1, ownerId)]);

        var results = await Task.WhenAll(Enumerable.Range(1, 20).Select(async index =>
        {
            try
            {
                await RunGateInAsync(database, ContainerNumberFor(1), database.BlockId, index);
                return true;
            }
            catch (DomainException exception) when (exception.ErrorCode == ErrorCodes.BusinessRule12)
            {
                return false;
            }
        }));

        Assert.Single(results.Where(succeeded => succeeded));
        await using var db = database.CreateDbContext();
        Assert.Equal(1, await db.ContainerStays.CountAsync(stay => stay.Status != StayStatus.Released));
        Assert.Equal(1, await db.YardSlots.CountAsync(slot => slot.IsOccupied));
    }

    [SqlServerFact]
    public async Task ConcurrentResizeCannotShrinkThroughNewPlacement()
    {
        await using var database = await TestDatabase.CreateAsync(
            Block.Create("RESIZE", BlockType.Mixed, 9, 1, 1),
            ownerId => [CreateContainer(ContainerSize.Feet20, 1, ownerId)]);
        var request = new GateInRequest(
            ContainerNumberFor(1),
            database.LineOperatorId,
            ContainerGrade.A,
            ContainerCondition.Normal,
            new TransportInfoDto(TransportKind.Truck, "RACE-IN", DateTimeOffset.UtcNow),
            database.BlockId,
            null,
            null,
            null);

        var placementTask = RunGateInAsync(database, request);
        var resizeTask = ResizeAsync(database);
        await Task.WhenAll(ObserveExpectedResizeConflict(resizeTask), placementTask);

        await using var db = database.CreateDbContext();
        var block = await db.Blocks.Include(item => item.Slots).SingleAsync(item => item.Id == database.BlockId);
        var container = await db.Containers.Include(item => item.Stays)
            .SingleAsync(item => item.Id == database.ContainerIds[1]);
        Assert.NotNull(container.OpenStay?.CurrentPosition);
        Assert.True(container.OpenStay!.CurrentPosition!.Bay <= block.OddBayCount);
        Assert.DoesNotContain(block.Slots, slot => slot.IsOccupied && slot.Position.Bay > block.OddBayCount);
    }

    private static Container CreateContainer(ContainerSize size, int index, Guid ownerId)
    {
        var number = ContainerNumberFor(index);
        return Container.Create(
            ContainerNumber.Parse(number),
            ContainerType.Dry,
            IsoCode.Create("22G1"),
            size,
            Weight.Create(30000),
            Weight.Create(2200),
            DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-1),
            ownerId);
    }

    private static string ContainerNumberFor(int index)
    {
        var prefix = $"CSQU{index:000000}";
        return prefix + Iso6346Calculator.CalculateCheckDigit(prefix);
    }

    private static Task<LifecycleSummaryDto> RunGateInAsync(
        TestDatabase database, string number, Guid blockId, int requestId) =>
        RunGateInAsync(database, new GateInRequest(
            number,
            database.LineOperatorId,
            ContainerGrade.A,
            ContainerCondition.Normal,
            new TransportInfoDto(TransportKind.Truck, $"IN-{requestId}", DateTimeOffset.UtcNow),
            blockId,
            null,
            null,
            null));

    private static async Task<LifecycleSummaryDto> RunGateInAsync(TestDatabase database, GateInRequest request)
    {
        await using var db = database.CreateDbContext();
        var handler = new GateInCommandHandler(
            new ContainerRepository(db),
            new BlockRepository(db),
            new AuditLogRepository(db),
            new TestCurrentUser(),
            new UnitOfWork(db),
            new TestDateTimeProvider());
        return await handler.Handle(new GateInCommand(request), CancellationToken.None);
    }

    private static async Task ResizeAsync(TestDatabase database)
    {
        await using var db = database.CreateDbContext();
        var handler = new UpdateBlockCommandHandler(
            new BlockRepository(db),
            new AuditLogRepository(db),
            new TestCurrentUser(),
            new TestDateTimeProvider(),
            new UnitOfWork(db));
        var block = await db.Blocks.AsNoTracking().SingleAsync(item => item.Id == database.BlockId);
        await handler.Handle(
            new UpdateBlockCommand(
                block.Id,
                new BlockSummaryDto(block.Id, block.Code, block.Type, 4, block.RowCount, block.MaxTier, false, null, 0, 0)),
            CancellationToken.None);
    }

    private static async Task ObserveExpectedResizeConflict(Task resizeTask)
    {
        try
        {
            await resizeTask;
        }
        catch (DomainException exception) when (exception.ErrorCode == ErrorCodes.BusinessRule03)
        {
        }
    }

    private sealed class TestCurrentUser : ICurrentUserService
    {
        public Guid? UserId => null;
        public string? Username => "concurrency-test";
        public string? Role => null;
    }

    private sealed class TestDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly string masterConnectionString;
        private readonly string databaseName;
        private readonly DbContextOptions<AppDbContext> options;

        private TestDatabase(
            string masterConnectionString,
            string databaseName,
            DbContextOptions<AppDbContext> options,
            Guid lineOperatorId,
            Guid blockId,
            IReadOnlyDictionary<int, Guid> containerIds)
        {
            this.masterConnectionString = masterConnectionString;
            this.databaseName = databaseName;
            this.options = options;
            LineOperatorId = lineOperatorId;
            BlockId = blockId;
            ContainerIds = containerIds;
        }

        public Guid LineOperatorId { get; }
        public Guid BlockId { get; }
        public IReadOnlyDictionary<int, Guid> ContainerIds { get; }
        public AppDbContext CreateDbContext() => new(options);

        public static async Task<TestDatabase> CreateAsync(Block block, Func<Guid, IEnumerable<Container>> createContainers)
        {
            var sourceConnectionString = Environment.GetEnvironmentVariable("DEPOT_TEST_SQLSERVER")
                ?? throw new InvalidOperationException("DEPOT_TEST_SQLSERVER is required.");
            var source = new SqlConnectionStringBuilder(sourceConnectionString);
            var databaseName = "DepotConcurrency_" + Guid.NewGuid().ToString("N");
            var master = new SqlConnectionStringBuilder(sourceConnectionString) { InitialCatalog = "master" };
            await using (var connection = new SqlConnection(master.ConnectionString))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = $"CREATE DATABASE [{databaseName}]";
                await command.ExecuteNonQueryAsync();
            }

            source.InitialCatalog = databaseName;
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(source.ConnectionString,
                    sql => sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName))
                .Options;
            var lineOperator = LineOperator.Create("CONCUR", "Concurrency tests");
            var containerList = createContainers(lineOperator.Id).ToArray();
            var containerIds = containerList.ToDictionary(
                item => int.Parse(item.Number.Value.Substring(4, 6)),
                item => item.Id);
            var database = new TestDatabase(
                master.ConnectionString,
                databaseName,
                options,
                lineOperator.Id,
                block.Id,
                containerIds);
            try
            {
                await using var db = database.CreateDbContext();
                await db.Database.MigrateAsync();
                db.LineOperators.Add(lineOperator);
                db.Blocks.Add(block);
                db.Containers.AddRange(containerList);
                await db.SaveChangesAsync();
                return database;
            }
            catch
            {
                await database.DisposeAsync();
                throw;
            }
        }

        public async ValueTask DisposeAsync()
        {
            await using var connection = new SqlConnection(masterConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]";
            await command.ExecuteNonQueryAsync();
        }
    }
}
