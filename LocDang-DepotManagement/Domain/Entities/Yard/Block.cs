using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.ValueObjects;

namespace CleanArchitecture.Domain.Entities.Yard;

public sealed class Block
{
    private readonly List<YardSlot> slots = [];
    private readonly List<Guid> virtualContainerIds = [];
    private Block(Guid id, string code, BlockType type, int oddBayCount, int rowCount, int maxTier, bool isVirtual, int? virtualCapacity)
    {
        Id = id; Code = code; Type = type; OddBayCount = oddBayCount; RowCount = rowCount; MaxTier = maxTier; IsVirtual = isVirtual; VirtualCapacity = virtualCapacity;
    }
    private Block() { Code = null!; } // EF Core
    public Guid Id { get; private set; }
    public string Code { get; private set; }
    public BlockType Type { get; private set; }
    public int OddBayCount { get; private set; }
    public int RowCount { get; private set; }
    public int MaxTier { get; private set; }
    public bool IsVirtual { get; private set; }
    public int? VirtualCapacity { get; private set; }
    public IReadOnlyCollection<YardSlot> Slots => slots.AsReadOnly();
    public IReadOnlyCollection<Guid> VirtualContainerIds => virtualContainerIds.AsReadOnly();
    public static Block Create(string code, BlockType type, int oddBayCount, int rowCount, int maxTier)
    {
        ValidateDimensions(code, type, oddBayCount, rowCount, maxTier);
        var block = new Block(Guid.NewGuid(), code.Trim().ToUpperInvariant(), type, oddBayCount, rowCount, maxTier, false, null);
        block.MaterializePhysicalSlots();
        return block;
    }
    public static Block CreateVirtual(string code, BlockType type = BlockType.Mixed, int? capacity = null)
    {
        if (string.IsNullOrWhiteSpace(code) || capacity is < 1) throw new DomainException(ErrorCodes.InvalidValue, "Virtual block code and capacity are invalid.");
        return new Block(Guid.NewGuid(), code.Trim().ToUpperInvariant(), type, 0, 0, 0, true, capacity);
    }
    // BR-01: block type controls which container sizes are accepted.
    public bool CanAccept(ContainerSize size) => Type switch { BlockType.Mixed => true, BlockType.Only20 => size == ContainerSize.Feet20, BlockType.Only40 => size == ContainerSize.Feet40, _ => false };
    public void ExpandBays(int additionalBays)
    {
        EnsurePhysical();
        if (additionalBays < 1 || !HasValidBayParity(OddBayCount + additionalBays)) throw InvalidDimensions();
        var previousBayCount = OddBayCount;
        OddBayCount += additionalBays;
        MaterializePhysicalSlots(previousBayCount + 1);
    }
    public void ExpandRows(int additionalRows) { EnsurePhysical(); if (additionalRows <= 0) throw InvalidDimensions(); RowCount += additionalRows; }
    public void ChangeMaxTier(int maxTier) { EnsurePhysical(); if (maxTier < 1 || maxTier < slots.Where(s => s.IsOccupied).Select(s => s.Position.Tier).DefaultIfEmpty(0).Max()) throw InvalidDimensions(); MaxTier = maxTier; }
    public void ShrinkBays(int newBayCount)
    {
        EnsurePhysical();
        if (newBayCount < 1 || newBayCount >= OddBayCount || !HasValidBayParity(newBayCount) || slots.Any(s => s.IsOccupied && s.Position.Bay > newBayCount))
            throw new DomainException(ErrorCodes.BusinessRule03, "Cannot shrink a block through occupied bays.");
        OddBayCount = newBayCount;
    }
    public void ShrinkRows(int newRowCount) { EnsurePhysical(); if (newRowCount < 1 || newRowCount >= RowCount || slots.Any(s => s.IsOccupied && s.Position.Row > newRowCount)) throw new DomainException(ErrorCodes.BusinessRule03, "Cannot shrink a block through occupied rows."); RowCount = newRowCount; }
    public bool IsSlotFree(YardPosition position) => !slots.Any(s => s.Position.Equals(position) && s.IsOccupied);
    public YardPosition Occupy(Guid containerId, ContainerSize size, YardPosition position)
    {
        ArgumentNullException.ThrowIfNull(position);
        if (containerId == Guid.Empty) throw new DomainException(ErrorCodes.InvalidValue, "Container ID is required.");
        if (IsVirtual)
        {
            if (!CanAccept(size) || !position.IsVirtual || position.BlockCode != Code || virtualContainerIds.Contains(containerId) || (VirtualCapacity is not null && virtualContainerIds.Count >= VirtualCapacity)) throw new DomainException(ErrorCodes.BusinessRule04, "Virtual block has no capacity for this container.");
            virtualContainerIds.Add(containerId);
            return position;
        }
        if (!CanAccept(size) || position.BlockCode != Code) throw new DomainException(ErrorCodes.BusinessRule01, "Block cannot accept this container.");
        if (position.Bay > OddBayCount || position.Row > RowCount || position.Tier > MaxTier) throw new DomainException(ErrorCodes.BusinessRule04, "Position is outside the block.");
        if (size == ContainerSize.Feet20 && position.Bay % 2 == 0) throw new DomainException(ErrorCodes.BusinessRule04, "A 20ft container must use an odd bay.");
        // BR-04: a 40ft container occupies the fixed pair of odd bays.
        if (size == ContainerSize.Feet40 && position.Bay % 2 != 0) throw new DomainException(ErrorCodes.BusinessRule04, "A 40ft container must use an even bay.");
        var positions = size == ContainerSize.Feet40 ? BayPair.FromEvenBay(position.Bay) : null;
        if (positions is not null && positions.SecondOddBay > OddBayCount) throw new DomainException(ErrorCodes.BusinessRule04, "A 40ft container must fit in an available bay pair.");
        var required = size == ContainerSize.Feet40 ? new[] { positions!.FirstOddBay, positions.SecondOddBay } : new[] { position.Bay };
        if (required.Any(bay => GetOrCreate(YardPosition.Create(Code, bay, position.Row, position.Tier)).IsOccupied)) throw new DomainException(ErrorCodes.BusinessRule04, "Required yard space is occupied.");
        foreach (var bay in required) GetOrCreate(YardPosition.Create(Code, bay, position.Row, position.Tier)).Occupy(containerId, size);
        return position;
    }
    public void Vacate(Guid containerId)
    {
        virtualContainerIds.Remove(containerId);
        foreach (var slot in slots.Where(slot => slot.ContainerId == containerId)) slot.Vacate();
    }
    // BR-02: dedicated blocks are considered before Mixed blocks.
    public static YardPosition? FindPlacement(ContainerSize size, IEnumerable<Block> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        foreach (var block in blocks.Where(block => block.CanAccept(size)).OrderBy(block => block.Type == BlockType.Mixed).ThenBy(block => block.Code))
        {
            var position = block.FindAvailablePosition(size);
            if (position is not null) return position;
        }
        return null;
    }

    public YardPosition? FindAvailablePosition(ContainerSize size)
    {
        if (!CanAccept(size)) return null;
        if (IsVirtual) return VirtualCapacity is null || virtualContainerIds.Count < VirtualCapacity ? YardPosition.Virtual(Code) : null;
        if (size == ContainerSize.Feet40)
        {
            for (var tier = 1; tier <= MaxTier; tier++) for (var bay = 2; bay <= OddBayCount && BayPair.FromEvenBay(bay).SecondOddBay <= OddBayCount; bay += 2) for (var row = 1; row <= RowCount; row++)
                if (IsSlotFree(YardPosition.Create(Code, bay * 2 - 3, row, tier)) && IsSlotFree(YardPosition.Create(Code, bay * 2 - 1, row, tier))) return YardPosition.Create(Code, bay, row, tier);
        }
        else
        {
            // BR-05: complete an adjacent 20ft pair before using a new carpet position.
            var adjacent = slots.Where(slot => slot.IsOccupied && slot.OccupiedSize == ContainerSize.Feet20)
                .OrderBy(slot => slot.Position.Tier).ThenBy(slot => slot.Position.Bay).ThenBy(slot => slot.Position.Row)
                .SelectMany(slot => new[] { slot.Position.Bay - 2, slot.Position.Bay + 2 }
                    .Where(bay => bay >= 1 && bay <= OddBayCount)
                    .Select(bay => YardPosition.Create(Code, bay, slot.Position.Row, slot.Position.Tier)))
                .FirstOrDefault(position => IsSlotFree(position));
            if (adjacent is not null) return adjacent;
            for (var tier = 1; tier <= MaxTier; tier++) for (var bay = 1; bay <= OddBayCount; bay += 2) for (var row = 1; row <= RowCount; row++)
                if (IsSlotFree(YardPosition.Create(Code, bay, row, tier))) return YardPosition.Create(Code, bay, row, tier);
        }
        return null;
    }
    private YardSlot GetOrCreate(YardPosition position) { var slot = slots.SingleOrDefault(s => s.Position.Equals(position)); if (slot is null) { slot = YardSlot.Create(position); slots.Add(slot); } return slot; }
    private void MaterializePhysicalSlots(int firstBay = 1)
    {
        for (var tier = 1; tier <= MaxTier; tier++)
            for (var bay = firstBay % 2 == 0 ? firstBay + 1 : firstBay; bay <= OddBayCount; bay += 2)
                for (var row = 1; row <= RowCount; row++)
                    GetOrCreate(YardPosition.Create(Code, bay, row, tier));
    }
    private void EnsurePhysical() { if (IsVirtual) throw new DomainException(ErrorCodes.BusinessRule04, "Virtual blocks do not have bay, row, or tier slots."); }
    // BR-03: Only20 blocks have an odd bay count, Only40 blocks an even count, and Mixed blocks allow either.
    private static void ValidateDimensions(string code, BlockType type, int bays, int rows, int tiers) { if (string.IsNullOrWhiteSpace(code) || bays < 1 || !HasValidBayParity(type, bays) || rows < 1 || tiers < 1) throw InvalidDimensions(); }
    private bool HasValidBayParity(int bays) => HasValidBayParity(Type, bays);
    private static bool HasValidBayParity(BlockType type, int bays) => type switch { BlockType.Only20 => bays % 2 == 1, BlockType.Only40 => bays % 2 == 0, BlockType.Mixed => true, _ => false };
    private static DomainException InvalidDimensions() => new(ErrorCodes.InvalidValue, "Block dimensions are invalid.");
}
