using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using LocDang_DepotManagement.Application.Services;
using Xunit;

namespace CleanArchitecture.UnitTests;

public sealed class FortyFootPlacementTests
{
    [Fact]
    public void MixedBlock_CarpetOrder_EmptyBlock_SelectsTier1_SmallestBayPair_Row1()
    {
        var block = Block.Create("MIX01", BlockType.Mixed, 10, 2, 2);

        var position = block.FindAvailablePosition(ContainerSize.Feet40);

        Assert.NotNull(position);
        Assert.Equal(YardPosition.Create("MIX01", 2, 1, 1), position);
    }

    [Fact]
    public void MixedBlock_CarpetOrder_Row1Filled_SelectsRow2InSameBayPair()
    {
        var block = Block.Create("MIX01", BlockType.Mixed, 10, 2, 2);
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("MIX01", 2, 1, 1));

        var position = block.FindAvailablePosition(ContainerSize.Feet40);

        Assert.NotNull(position);
        // Carpet order: Tier -> BayPair -> Row. So Bay 2 Row 2 is picked before Bay 4 Row 1!
        Assert.Equal(YardPosition.Create("MIX01", 2, 2, 1), position);
    }

    [Fact]
    public void MixedBlock_CarpetOrder_BothRowsInBayPairFilled_SelectsNextBayPairRow1()
    {
        var block = Block.Create("MIX01", BlockType.Mixed, 10, 2, 2);
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("MIX01", 2, 1, 1));
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("MIX01", 2, 2, 1));

        var position = block.FindAvailablePosition(ContainerSize.Feet40);

        Assert.NotNull(position);
        // Next bay pair is 4, row 1
        Assert.Equal(YardPosition.Create("MIX01", 4, 1, 1), position);
    }

    [Fact]
    public void MixedBlock_CarpetOrder_Tier1Filled_SelectsTier2SmallestBayPairRow1()
    {
        // 4 odd bays: 1, 3 (pair 2) and 5, 7 (pair 4)
        var block = Block.Create("MIX01", BlockType.Mixed, 4, 2, 2);
        // Fill Tier 1 completely for both bay pairs (2 and 4), rows 1 and 2
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("MIX01", 2, 1, 1));
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("MIX01", 2, 2, 1));
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("MIX01", 4, 1, 1));
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("MIX01", 4, 2, 1));

        var position = block.FindAvailablePosition(ContainerSize.Feet40);

        Assert.NotNull(position);
        // Tier 2, smallest bay pair (2), row 1
        Assert.Equal(YardPosition.Create("MIX01", 2, 1, 2), position);
    }

    [Fact]
    public void MixedBlock_TwentyFootContainerInRow1_AllowsRemainingRowInSameBayPair()
    {
        var block = Block.Create("MIX01", BlockType.Mixed, 10, 2, 1);
        // Put a 20ft container at bay 1, row 1
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX01", 1, 1, 1));

        var position = block.FindAvailablePosition(ContainerSize.Feet40);

        Assert.NotNull(position);
        // Row 1 of pair 2 is blocked, but row 2 of pair 2 is completely free!
        Assert.Equal(YardPosition.Create("MIX01", 2, 2, 1), position);
    }

    [Fact]
    public void MixedBlock_SkipsBayPairWhenAllRowsContainTwentyFootContainer()
    {
        var block = Block.Create("MIX01", BlockType.Mixed, 10, 2, 1);
        // Block both row 1 and row 2 of pair 2 (one in bay 1, one in bay 3)
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX01", 1, 1, 1));
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX01", 3, 2, 1));

        var position = block.FindAvailablePosition(ContainerSize.Feet40);

        Assert.NotNull(position);
        // Bay pair 2 is completely unavailable for 40ft; candidate skips to bay pair 4 row 1
        Assert.Equal(YardPosition.Create("MIX01", 4, 1, 1), position);
    }

    [Fact]
    public void MixedBlock_RequiresBothUnderlyingSlotsSupportedForTierAbove1()
    {
        var block = Block.Create("MIX01", BlockType.Mixed, 2, 1, 2);
        // Only reserve one 20ft slot at bay 1, row 1, tier 1 (underlying support is incomplete for 40ft)
        block.Reserve(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX01", 1, 1, 1));

        // Bay 3 is empty, but bay 1 is occupied, so pair 2 tier 1 is not fully free for 40ft.
        // Tier 2 pair 2 has no support below.
        var position = block.FindAvailablePosition(ContainerSize.Feet40);

        // No valid 40ft slot exists in this 4-bay 1-row 2-tier block
        Assert.Null(position);
    }

    [Fact]
    public void Only40Block_MaintainsConvention_TierThenRowThenBayPair()
    {
        var block = Block.Create("ONLY40", BlockType.Only40, 10, 2, 1);
        block.Reserve(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("ONLY40", 2, 1, 1));

        // For Only40, row 1 continues across bay pairs: bay 4 row 1 is chosen before bay 2 row 2!
        var position = block.FindAvailablePosition(ContainerSize.Feet40);

        Assert.NotNull(position);
        Assert.Equal(YardPosition.Create("ONLY40", 4, 1, 1), position);
    }

    [Fact]
    public async Task PlacementService_PrioritizesOnly40BeforeMixedForFeet40()
    {
        var mixedBlock = Block.Create("MIX01", BlockType.Mixed, 10, 2, 2);
        var only40Block = Block.Create("SPEC40", BlockType.Only40, 10, 2, 2);
        var repo = new FakeBlockRepository(new[] { mixedBlock, only40Block });
        var service = new PlacementService(repo);

        var candidate = await service.GetCandidateAsync(ContainerSize.Feet40, null);

        Assert.NotNull(candidate);
        Assert.Equal("SPEC40", candidate.BlockCode);
        Assert.Equal(2, candidate.Bay);
        Assert.Equal(1, candidate.Row);
        Assert.Equal(1, candidate.Tier);
    }

    [Fact]
    public async Task PlacementService_FallsBackToMixedWhenOnly40IsFull()
    {
        var mixedBlock = Block.Create("MIX01", BlockType.Mixed, 4, 1, 1);
        var only40Block = Block.Create("SPEC40", BlockType.Only40, 2, 1, 1); // 2 odd bays = 1 bay pair (2)
        // Fill only40
        only40Block.Occupy(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("SPEC40", 2, 1, 1));

        var repo = new FakeBlockRepository(new[] { only40Block, mixedBlock });
        var service = new PlacementService(repo);

        var candidate = await service.GetCandidateAsync(ContainerSize.Feet40, null);

        Assert.NotNull(candidate);
        Assert.Equal("MIX01", candidate.BlockCode);
        Assert.Equal(2, candidate.Bay);
    }

    [Fact]
    public async Task PlacementService_ExcludesVirtualAndOnly20BlocksForFeet40()
    {
        var virtualBlock = Block.CreateVirtual("VIRT01", BlockType.Mixed, 10);
        var only20Block = Block.Create("ONLY20", BlockType.Only20, 10, 2, 2);
        var repo = new FakeBlockRepository(new[] { virtualBlock, only20Block });
        var service = new PlacementService(repo);

        var candidate = await service.GetCandidateAsync(ContainerSize.Feet40, null);

        Assert.Null(candidate);
    }

    [Fact]
    public async Task PlacementService_WithExplicitVirtualBlockCode_ThrowsBusinessRule04()
    {
        var virtualBlock = Block.CreateVirtual("VIRT01", BlockType.Mixed, 10);
        var repo = new FakeBlockRepository(new[] { virtualBlock });
        var service = new PlacementService(repo);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.GetCandidateAsync(ContainerSize.Feet40, "VIRT01"));

        Assert.Equal(ErrorCodes.BusinessRule04, ex.ErrorCode);
    }

    [Fact]
    public async Task PlacementService_WithExplicitIncompatibleBlockCode_ThrowsBusinessRule01()
    {
        var only20Block = Block.Create("ONLY20", BlockType.Only20, 10, 2, 2);
        var repo = new FakeBlockRepository(new[] { only20Block });
        var service = new PlacementService(repo);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.GetCandidateAsync(ContainerSize.Feet40, "ONLY20"));

        Assert.Equal(ErrorCodes.BusinessRule01, ex.ErrorCode);
    }

    [Fact]
    public async Task PlacementService_WithNonExistentBlockCode_ThrowsKeyNotFoundException()
    {
        var repo = new FakeBlockRepository(Array.Empty<Block>());
        var service = new PlacementService(repo);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.GetCandidateAsync(ContainerSize.Feet40, "NONEXISTENT"));
    }

    private sealed class FakeBlockRepository : IBlockRepository
    {
        private readonly List<Block> _blocks;

        public FakeBlockRepository(IEnumerable<Block> blocks)
        {
            _blocks = blocks.ToList();
        }

        public Task<Block?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(_blocks.FirstOrDefault(b => b.Id == id));

        public Task<IReadOnlyList<Block>> ListAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Block>>(_blocks.ToList());

        public Task AddAsync(Block entity, CancellationToken ct = default)
        {
            _blocks.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Block entity) { }
        public void Remove(Block entity) => _blocks.Remove(entity);

        public Task<Block?> GetForUpdateAsync(Guid id, CancellationToken ct = default) =>
            GetByIdAsync(id, ct);

        public Task<Block?> FindByCodeAsync(string blockCode, CancellationToken ct = default) =>
            Task.FromResult(_blocks.FirstOrDefault(b => string.Equals(b.Code, blockCode, StringComparison.OrdinalIgnoreCase)));

        public Task<IReadOnlyList<Block>> ListByTypeAsync(BlockType type, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Block>>(_blocks.Where(b => b.Type == type).ToList());

        public Task<IReadOnlyList<YardSlot>> GetPlacementCandidatesAsync(string blockCode, int page, int pageSize, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<YardSlot>>(Array.Empty<YardSlot>());

        public Task<IReadOnlyList<YardSlot>> GetSlotsByBaysAsync(string blockCode, IReadOnlyCollection<int> bays, int row, int tier, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<YardSlot>>(Array.Empty<YardSlot>());

        public Task<IReadOnlyList<Block>> SearchBlocksAsync(string? type, string? search, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Block>>(_blocks.ToList());
    }
}

