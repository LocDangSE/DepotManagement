using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.Entities.Orders;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using CleanArchitecture.Domain.Utilities;
using Xunit;

namespace CleanArchitecture.UnitTests;

public sealed class DomainTests
{
    [Fact]
    public void Iso6346_ValidatesKnownNumber()
    {
        var number = ContainerNumber.Parse("CMAU1234564");
        Assert.True(number.IsValid);
        Assert.Equal('4', Iso6346Calculator.CalculateCheckDigit("CMAU123456"));
    }

    [Fact]
    public void Iso6346_UsesXForRemainderTen()
    {
        Assert.Equal('X', Iso6346Calculator.CalculateCheckDigit("CSQU000007"));
        Assert.True(ContainerNumber.Parse("CSQU000007X").IsValid);
    }

    [Theory]
    [InlineData("B000000000", '1')]
    [InlineData("C000000000", '2')]
    [InlineData("L000000000", '1')]
    [InlineData("M000000000", '2')]
    [InlineData("V000000000", '1')]
    public void Iso6346_SkipsMultiplesOfElevenInLetterValues(
        string base10, char expectedCheckDigit)
    {
        Assert.Equal(expectedCheckDigit, Iso6346Calculator.CalculateCheckDigit(base10));
    }

    [Theory]
    [InlineData("CMAU123456", 'U')]
    [InlineData("CMAJ123456", 'J')]
    [InlineData("CMAZ123456", 'Z')]
    public void Iso6346_AcceptsValidEquipmentCategoryIdentifiers(string base10, char expectedCategory)
    {
        var checkDigit = Iso6346Calculator.CalculateCheckDigit(base10);
        var full = base10 + checkDigit;
        var number = ContainerNumber.Parse(full);
        Assert.Equal(expectedCategory, number.CategoryIdentifier);
        Assert.True(number.IsValid);
    }

    [Theory]
    [InlineData("CMAA1234567")] // 'A' is not U, J, or Z
    [InlineData("CMAB1234567")] // 'B' is not U, J, or Z
    [InlineData("CMAX1234567")] // 'X' is not U, J, or Z
    public void Iso6346_RejectsInvalidEquipmentCategoryIdentifiers(string raw)
    {
        Assert.False(ContainerNumber.TryParse(raw, out _));
        var ex = Assert.Throws<DomainException>(() => ContainerNumber.Parse(raw));
        Assert.Equal(ErrorCodes.InvalidContainerNumber, ex.ErrorCode);
    }

    [Fact]
    public void BayPair_UsesFixedFormula()
    {
        var pair = BayPair.FromEvenBay(4);
        Assert.Equal(5, pair.FirstOddBay);
        Assert.Equal(7, pair.SecondOddBay);
    }

    [Fact]
    public void YardPosition_FormatsAndParsesTwoDigitComponents()
    {
        var position = YardPosition.Create("A", 1, 2, 3);
        Assert.Equal("A-010203", position.Code);
        Assert.Equal(position, YardPosition.Parse(position.Code));
    }

    [Fact]
    public void Block_RejectsShrinkThroughOccupiedBay()
    {
        var block = Block.Create("A", BlockType.Mixed, 5, 2, 2);
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("A", 7, 1, 1));
        var exception = Assert.Throws<DomainException>(() => block.ShrinkBays(3));
        Assert.Equal(ErrorCodes.BusinessRule03, exception.ErrorCode);
    }

    [Fact]
    public void Block_FindsA40FootContainerAboveAnOverlapped20FootContainer()
    {
        var block = Block.Create("STACK20", BlockType.Mixed, 3, 1, 2);
        var lowerContainerId = Guid.NewGuid();
        var blockerId = Guid.NewGuid();
        block.Occupy(lowerContainerId, ContainerSize.Feet20, YardPosition.Create("STACK20", 3, 1, 1));
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("STACK20", 1, 1, 1));
        block.Occupy(blockerId, ContainerSize.Feet40, YardPosition.Create("STACK20", 2, 1, 2));

        var blockingSlot = Assert.Single(block.GetBlockingSlots(
            YardPosition.Create("STACK20", 3, 1, 1), ContainerSize.Feet20, lowerContainerId));

        Assert.Equal(blockerId, blockingSlot.ContainerId);
        Assert.Empty(block.GetBlockingSlots(
            YardPosition.Create("STACK20", 2, 1, 2), ContainerSize.Feet40, blockerId));
    }

    [Fact]
    public void Block_FindsA20FootContainerAboveAnOverlapped40FootContainer()
    {
        var block = Block.Create("STACK40", BlockType.Mixed, 7, 1, 2);
        var lowerContainerId = Guid.NewGuid();
        var blockerId = Guid.NewGuid();
        block.Occupy(lowerContainerId, ContainerSize.Feet40, YardPosition.Create("STACK40", 4, 1, 1));
        block.Occupy(blockerId, ContainerSize.Feet20, YardPosition.Create("STACK40", 5, 1, 2));

        var blockingSlot = Assert.Single(block.GetBlockingSlots(
            YardPosition.Create("STACK40", 4, 1, 1), ContainerSize.Feet40, lowerContainerId));

        Assert.Equal(blockerId, blockingSlot.ContainerId);
    }

    [Fact]
    public void Block_GetBlockingSlots_IncludesReservedSlotsAbove()
    {
        var block = Block.Create("STACKRES", BlockType.Mixed, 7, 1, 2);
        var lowerContainerId = Guid.NewGuid();
        var reservedMovementId = Guid.NewGuid();
        var incomingContainerId = Guid.NewGuid();
        block.Occupy(lowerContainerId, ContainerSize.Feet40, YardPosition.Create("STACKRES", 4, 1, 1));
        block.Reserve(reservedMovementId, ContainerSize.Feet20, YardPosition.Create("STACKRES", 5, 1, 2), incomingContainerId);

        var blockingSlot = Assert.Single(block.GetBlockingSlots(
            YardPosition.Create("STACKRES", 4, 1, 1), ContainerSize.Feet40, lowerContainerId));

        Assert.Equal(reservedMovementId, blockingSlot.ReservedForMovementId);
        Assert.Equal(incomingContainerId, blockingSlot.ContainerId);
    }

    [Fact]
    public void Block_EnforcesBayParityByType()
    {
        Assert.Equal(4, Block.Create("ONLY20EVEN", BlockType.Only20, 4, 1, 1).OddBayCount);
        Assert.Throws<DomainException>(() => Block.Create("ONLY40ODD", BlockType.Only40, 5, 1, 1));
        Assert.Equal(4, Block.Create("ONLY40EVEN", BlockType.Only40, 4, 1, 1).OddBayCount);
        Assert.Equal(4, Block.Create("MIXEDEVEN", BlockType.Mixed, 4, 1, 1).OddBayCount);
    }

    [Fact]
    public void Block_ExpansionEnforcesBayParityByType()
    {
        var only20 = Block.Create("ONLY20", BlockType.Only20, 5, 1, 1);
        only20.ExpandBays(2);
        Assert.Equal(7, only20.OddBayCount);
        only20.ExpandBays(1);
        Assert.Equal(8, only20.OddBayCount);

        var only40 = Block.Create("ONLY40", BlockType.Only40, 4, 1, 1);
        only40.ExpandBays(2);
        Assert.Equal(6, only40.OddBayCount);
        Assert.Throws<DomainException>(() => only40.ExpandBays(1));

        var mixed = Block.Create("MIXED", BlockType.Mixed, 5, 1, 1);
        mixed.ExpandBays(1);
        Assert.Equal(6, mixed.OddBayCount);
        mixed.ExpandBays(1);
        Assert.Equal(7, mixed.OddBayCount);
    }

    public sealed class AdditionalBusinessRuleTests
    {
        [Fact]
        public void ParsesValidIso6346ContainerNumber()
        {
            Assert.True(ContainerNumber.TryParse("CSQU3054383", out _));
        }

        [Fact]
        public void RejectsIncorrectIso6346CheckDigit()
        {
            Assert.False(ContainerNumber.TryParse("CSQU3054384", out _));
        }

        [Fact]
        public void MixedBlockUnpairedBayUsesTierBeforeRow()
        {
            var block = Block.Create("MIX17", BlockType.Mixed, 9, 2, 2);
            FillExcept(block, (17, 2, 1), (17, 1, 2));

            Assert.Equal(YardPosition.Create("MIX17", 17, 2, 1), block.FindAvailablePosition(ContainerSize.Feet20));
        }

        [Fact]
        public void MixedBlockBrokenCellUsesRowBeforeBay()
        {
            var block = Block.Create("MIX09", BlockType.Mixed, 5, 2, 2);
            FillExcept(block, (3, 2, 1), (3, 1, 2), (7, 1, 1), (7, 2, 1));

            Assert.Equal(YardPosition.Create("MIX09", 7, 1, 1), block.FindAvailablePosition(ContainerSize.Feet20));
        }

        [Fact]
        public void MixedBlockChoosesSmallerOddBayWithinBrokenCell()
        {
            var block = Block.Create("MIX05", BlockType.Mixed, 3, 1, 1);
            block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX05", 3, 1, 1));

            Assert.Equal(YardPosition.Create("MIX05", 1, 1, 1), block.FindAvailablePosition(ContainerSize.Feet20));
        }

        [Fact]
        public void MixedBlockBrokenCellUsesSmallestRowWithinThePair()
        {
            var block = Block.Create("MIX04", BlockType.Mixed, 2, 2, 1);
            block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX04", 1, 1, 1));
            block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX04", 1, 2, 1));

            Assert.Equal(YardPosition.Create("MIX04", 3, 1, 1), block.FindAvailablePosition(ContainerSize.Feet20));
        }

        [Fact]
        public void MixedBlockPrioritizesRowBeforeBayWithinTier()
        {
            var block = Block.Create("MIX09", BlockType.Mixed, 5, 2, 1);
            for (var bay = 1; bay <= 9; bay += 2)
                for (var row = 1; row <= 2; row++)
                    if ((bay, row) is not (1, 2) and not (5, 1))
                        block.Reserve(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX09", bay, row, 1));

            Assert.Equal(YardPosition.Create("MIX09", 5, 1, 1), block.FindAvailablePosition(ContainerSize.Feet20));
        }

        [Fact]
        public void MixedBlockPrioritizesTierBeforeRowInUnpairedBay()
        {
            var block = Block.Create("MIX10", BlockType.Mixed, 5, 2, 2);
            for (var bay = 1; bay <= 9; bay += 2)
                for (var row = 1; row <= 2; row++)
                    if ((bay, row) is not (9, 1) and not (9, 2))
                        block.Reserve(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX10", bay, row, 1));
            block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX10", 9, 1, 1));

            Assert.Equal(YardPosition.Create("MIX10", 9, 2, 1), block.FindAvailablePosition(ContainerSize.Feet20));
        }

        [Fact]
        public void MixedBlockCarpetFallbackSelectsSmallerOddBayInAnIntactCell()
        {
            var block = Block.Create("MIX04", BlockType.Mixed, 2, 2, 2);
            FillExcept(block, (1, 1, 1), (3, 1, 1));

            Assert.Equal(YardPosition.Create("MIX04", 1, 1, 1), block.FindAvailablePosition(ContainerSize.Feet20));
        }

        [Fact]
        public void MixedBlockCanSelectBayAddedByExpansionAsNewUnpairedBay()
        {
            var block = Block.Create("MIX04", BlockType.Mixed, 2, 1, 1);
            FillExcept(block);
            Assert.Null(block.FindAvailablePosition(ContainerSize.Feet20));

            block.ExpandBays(1);

            Assert.Equal(YardPosition.Create("MIX04", 5, 1, 1), block.FindAvailablePosition(ContainerSize.Feet20));
        }

        [Fact]
        public void MixedBlockDoesNotSelectUpperSlotWithoutSupport()
        {
            var block = Block.Create("MIX04", BlockType.Mixed, 2, 1, 2);
            block.Reserve(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX04", 1, 1, 1));
            block.Reserve(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX04", 3, 1, 1));

            Assert.Null(block.FindAvailablePosition(ContainerSize.Feet20));
        }

        [Fact]
        public void MixedBlockSelectsSupportedSlotAtMaxTier()
        {
            var block = Block.Create("MIX04", BlockType.Mixed, 2, 1, 2);
            block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX04", 1, 1, 1));
            block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX04", 3, 1, 1));
            block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX04", 1, 1, 2));

            Assert.Equal(YardPosition.Create("MIX04", 3, 1, 2), block.FindAvailablePosition(ContainerSize.Feet20));
        }

        [Fact]
        public void MixedBlockRejectsUnsupportedPlacementAboveTierOne()
        {
            var block = Block.Create("MIX04", BlockType.Mixed, 2, 1, 2);

            Assert.Throws<DomainException>(() =>
                block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("MIX04", 3, 1, 2)));
        }

        [Fact]
        public void FortyFootPlacementRequiresBothLowerSlotsToBeOccupied()
        {
            var block = Block.Create("ONLY40", BlockType.Only40, 2, 1, 2);
            block.Reserve(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("ONLY40", 2, 1, 1));

            Assert.Null(block.FindAvailablePosition(ContainerSize.Feet40));
        }

        [Fact]
        public void FortyFootPlacementCanUseMaxTierWhenBothLowerSlotsAreOccupied()
        {
            var block = Block.Create("ONLY40", BlockType.Only40, 2, 1, 2);
            block.Occupy(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("ONLY40", 2, 1, 1));

            Assert.Equal(YardPosition.Create("ONLY40", 2, 1, 2), block.FindAvailablePosition(ContainerSize.Feet40));
        }

        [Fact]
        public void FortyFootPlacementPrioritizesRowBeforeBayWithinTier()
        {
            var block = Block.Create("ONLY40", BlockType.Only40, 10, 2, 1);
            block.Reserve(Guid.NewGuid(), ContainerSize.Feet40, YardPosition.Create("ONLY40", 2, 1, 1));

            Assert.Equal(YardPosition.Create("ONLY40", 4, 1, 1), block.FindAvailablePosition(ContainerSize.Feet40));
        }

        [Fact]
        public void Only40BlockRequiresEvenBayExpansionDelta()
        {
            var block = Block.Create("ONLY40", BlockType.Only40, 4, 1, 1);
            Assert.Throws<DomainException>(() => block.ExpandBays(1));
        }

        [Fact]
        public void FortyFootContainerOccupiesItsFixedBayPair()
        {
            var block = Block.Create("PAIR40", BlockType.Only40, 4, 1, 1);
            var containerId = Guid.NewGuid();

            block.Occupy(containerId, ContainerSize.Feet40, YardPosition.Create("PAIR40", 2, 1, 1));

            Assert.All(block.Slots.Where(slot => slot.Position.Bay is 1 or 3),
                slot => Assert.Equal(containerId, slot.ContainerId));
        }

        [Fact]
        public void VirtualBlockHasNoPhysicalPlacementCandidate()
        {
            Assert.Null(Block.CreateVirtual("VIRTUAL").FindAvailablePosition(ContainerSize.Feet20));
        }

        [Fact]
        public void ReservedDestinationCanOnlyBeOccupiedByItsMovement()
        {
            var block = Block.Create("RESERVE", BlockType.Mixed, 3, 1, 1);
            var movementId = Guid.NewGuid();
            var containerId = Guid.NewGuid();
            var position = YardPosition.Create("RESERVE", 1, 1, 1);
            block.Reserve(movementId, ContainerSize.Feet20, position);

            Assert.Throws<DomainException>(() => block.Occupy(containerId, ContainerSize.Feet20, position));
            block.Occupy(containerId, ContainerSize.Feet20, position, movementId);
            Assert.Contains(block.Slots, slot => slot.Position.Equals(position) && slot.IsOccupied);
        }

        [Fact]
        public void ReleasedStayRejectsConditionChanges()
        {
            var stay = ContainerStay.GateIn(
                Guid.NewGuid(),
                ContainerGrade.A,
                ContainerCondition.Normal,
                TransportInfo.Create(TransportKind.Truck, "IN-1", DateTimeOffset.UtcNow));
            stay.PlaceAt(YardPosition.Create("A01", 1, 1, 1));
            stay.Release(Guid.NewGuid(), TransportInfo.Create(TransportKind.Truck, "OUT-1", DateTimeOffset.UtcNow));

            Assert.Throws<DomainException>(() => stay.ReportDamage(ContainerCondition.Damaged));
        }

        private static void FillExcept(Block block, params (int Bay, int Row, int Tier)[] free)
        {
            var freePositions = free.ToHashSet();
            for (var tier = 1; tier <= block.MaxTier; tier++)
                for (var bay = 1; bay <= block.MaxOddBay; bay += 2)
                    for (var row = 1; row <= block.RowCount; row++)
                        if (!freePositions.Contains((bay, row, tier)) &&
                            (tier == 1 || block.Slots.Any(slot =>
                                slot.Position.Bay == bay &&
                                slot.Position.Row == row &&
                                slot.Position.Tier == tier - 1 &&
                                slot.IsOccupied)))
                            block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create(block.Code, bay, row, tier));
        }
    }

    [Fact]
    public void DeliveryOrder_RejectsReleaseAfterExpiry()
    {
        var order = DeliveryOrder.Create(Customer.Create("0101", "Customer"), "DO-1", Guid.NewGuid(), new DateOnly(2026, 1, 1), VesselVoyage.Create("Vessel", "001"));
        order.AddItem(ContainerType.Dry, ContainerSize.Feet20, 1);
        var container = Container.Create(ContainerNumber.Parse("CSQU3054383"), ContainerType.Dry, IsoCode.Create("22G1"), ContainerSize.Feet20, Weight.Create(30000), Weight.Create(2200), new DateOnly(2020, 1, 1), Guid.NewGuid());
        Assert.False(order.CanRelease(container, new DateOnly(2026, 1, 2)));
        var exception = Assert.Throws<DomainException>(() => order.RegisterRelease(container, new DateOnly(2026, 1, 2)));
        Assert.Equal(ErrorCodes.BusinessRule07, exception.ErrorCode);
    }

    [Fact]
    public void PlacementPolicy_PrefersAdjacent20FootSlot()
    {
        var block = Block.Create("A", BlockType.Mixed, 5, 1, 1);
        block.Occupy(Guid.NewGuid(), ContainerSize.Feet20, YardPosition.Create("A", 1, 1, 1));
        var position = Block.FindPlacement(ContainerSize.Feet20, new[] { block });
        Assert.Equal("A-030101", position?.Code);
    }

    [Fact]
    public void Block_Create_MaterializesEveryPhysicalSlot()
    {
        var block = Block.Create("A", BlockType.Mixed, 5, 2, 3);

        Assert.Equal(5 * 2 * 3, block.Slots.Count);
        Assert.All(block.Slots, slot =>
        {
            Assert.False(slot.IsOccupied);
            Assert.False(slot.Position.IsVirtual);
            Assert.Equal("A", slot.Position.BlockCode);
            Assert.True(slot.Position.Bay % 2 == 1);
            Assert.InRange(slot.Position.Bay, 1, 9);
            Assert.InRange(slot.Position.Row, 1, 2);
            Assert.InRange(slot.Position.Tier, 1, 3);
        });
        Assert.Equal(
            block.Slots.Count,
            block.Slots.Select(slot => slot.Position.Code).Distinct().Count());
    }

    [Fact]
    public void Block_Create_DoesNotMaterializeSlotsForVirtualBlock()
    {
        var block = Block.CreateVirtual("VIRTUAL-A", BlockType.Mixed, 10);

        Assert.Empty(block.Slots);
    }
}
