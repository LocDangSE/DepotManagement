using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using Xunit;

namespace CleanArchitecture.UnitTests;

public sealed class YardPhase1Tests
{
    [Fact]
    public void CreateVirtualBlock_WithValidCapacity_SetsPropertiesAndNoSlots()
    {
        var block = Block.CreateVirtual("VIRT01", BlockType.Mixed, 5);

        Assert.Equal("VIRT01", block.Code);
        Assert.True(block.IsVirtual);
        Assert.Equal(5, block.VirtualCapacity);
        Assert.Equal(0, block.OddBayCount);
        Assert.Equal(0, block.RowCount);
        Assert.Equal(0, block.MaxTier);
        Assert.Empty(block.Slots);
        Assert.Empty(block.VirtualContainerIds);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CreateVirtualBlock_WithInvalidCapacity_ThrowsDomainException(int capacity)
    {
        var ex = Assert.Throws<DomainException>(() => Block.CreateVirtual("VIRT02", BlockType.Mixed, capacity));
        Assert.Equal(ErrorCodes.InvalidValue, ex.ErrorCode);
    }

    [Fact]
    public void VirtualBlock_Resize_ThrowsDomainException()
    {
        var block = Block.CreateVirtual("VIRT03", BlockType.Mixed, 5);

        var ex = Assert.Throws<DomainException>(() => block.Resize(10, 2));
        Assert.Equal(ErrorCodes.BusinessRule04, ex.ErrorCode);
    }

    [Fact]
    public void VirtualBlock_OccupyContainer_SucceedsUpToCapacity()
    {
        var block = Block.CreateVirtual("VIRT04", BlockType.Mixed, 2);
        var container1 = Guid.NewGuid();
        var container2 = Guid.NewGuid();
        var container3 = Guid.NewGuid();

        block.Occupy(container1, ContainerSize.Feet20, YardPosition.Virtual("VIRT04"));
        block.Occupy(container2, ContainerSize.Feet40, YardPosition.Virtual("VIRT04"));

        Assert.Equal(2, block.VirtualContainerIds.Count);
        Assert.Contains(container1, block.VirtualContainerIds);
        Assert.Contains(container2, block.VirtualContainerIds);

        // Exceeding capacity throws BR-04
        var ex = Assert.Throws<DomainException>(() =>
            block.Occupy(container3, ContainerSize.Feet20, YardPosition.Virtual("VIRT04")));
        Assert.Equal(ErrorCodes.BusinessRule04, ex.ErrorCode);
    }

    [Fact]
    public void Only40Block_CreatedWithOddBayCount_ThrowsBR08()
    {
        var ex = Assert.Throws<DomainException>(() =>
            Block.Create("BLK40", BlockType.Only40, 3, 1, 1));
        Assert.Equal(ErrorCodes.InvalidValue, ex.ErrorCode);
    }

    [Fact]
    public void PhysicalBlock_MaterializesPhysicalSlots()
    {
        var block = Block.Create("PHY01", BlockType.Mixed, 7, 2, 3);

        // Odd bays: 1, 3, 5, 7, 9, 11, 13 = 7 bays.
        // 7 bays * 2 rows * 3 tiers = 42 physical slots.
        Assert.Equal(42, block.Slots.Count);
        Assert.False(block.IsVirtual);
    }
}
