using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.ValueObjects;

namespace CleanArchitecture.Domain.Entities.Yard;

//Aggregate root: Block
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
    public int MaxOddBay => IsVirtual || OddBayCount <= 0 ? 0 : 2 * OddBayCount - 1;
    public IReadOnlyCollection<YardSlot> Slots => slots.AsReadOnly();
    public IReadOnlyCollection<Guid> VirtualContainerIds => virtualContainerIds.AsReadOnly();
    public IReadOnlyCollection<YardSlot> GetBlockingSlots(YardPosition position, ContainerSize size, Guid containerId)
    {
        int[] occupiedBays;
        if (size == ContainerSize.Feet20)
        {
            occupiedBays = [position.Bay];
        }
        else
        {
            var pair = BayPair.FromEvenBay(position.Bay);
            occupiedBays = [pair.FirstOddBay, pair.SecondOddBay];
        }

        return slots.Where(slot =>
            (slot.IsOccupied || slot.ReservedForMovementId is not null) &&
            slot.ContainerId != containerId &&
            slot.Position.Row == position.Row &&
            slot.Position.Tier > position.Tier &&
            occupiedBays.Contains(slot.Position.Bay)).ToList();
    }
    public static Block Create(string code, BlockType type, int oddBayCount, int rowCount, int maxTier)
    {
        ValidateDimensions(code, type, oddBayCount, rowCount, maxTier);
        var block = new Block(Guid.NewGuid(), code.Trim().ToUpperInvariant(), type, oddBayCount, rowCount, maxTier, false, null);
        block.MaterializePhysicalSlots();
        return block;
    }
    public static Block CreateVirtual(string code, BlockType type = BlockType.Mixed, int? capacity = null)
    {
        if (string.IsNullOrWhiteSpace(code) || capacity is < 1) throw new DomainException(ErrorCodes.InvalidValue, "Mã block ảo và sức chứa không hợp lệ.");
        return new Block(Guid.NewGuid(), code.Trim().ToUpperInvariant(), type, 0, 0, 0, true, capacity);
    }
    // BR-04: block type controls which container sizes are accepted.
    public bool CanAccept(ContainerSize size) => Type switch { BlockType.Mixed => true, BlockType.Only20 => size == ContainerSize.Feet20, BlockType.Only40 => size == ContainerSize.Feet40, _ => false };
    public void ExpandBays(int additionalBays)
    {
        EnsurePhysical();
        if (additionalBays < 1 || !IsValidBayDelta(additionalBays)) throw InvalidDimensions();
        var previousBayCount = OddBayCount;
        OddBayCount += additionalBays;
        MaterializePhysicalSlots(previousBayCount + 1);
    }
    public void ExpandRows(int additionalRows)
    {
        EnsurePhysical();
        if (additionalRows <= 0) throw InvalidDimensions();
        var previousRowCount = RowCount;
        RowCount += additionalRows;
        for (var tier = 1; tier <= MaxTier; tier++)
            for (var i = 1; i <= OddBayCount; i++)
            {
                var bay = 2 * i - 1;
                for (var row = previousRowCount + 1; row <= RowCount; row++)
                    GetOrCreate(YardPosition.Create(Code, bay, row, tier));
            }
    }
    public void Resize(int oddBayCount, int rowCount)
    {
        EnsurePhysical();
        if (oddBayCount < 1 || rowCount < 1) throw InvalidDimensions();
        if (oddBayCount > OddBayCount) ExpandBays(oddBayCount - OddBayCount);
        else if (oddBayCount < OddBayCount) ShrinkBays(oddBayCount);
        if (rowCount > RowCount) ExpandRows(rowCount - RowCount);
        else if (rowCount < RowCount) ShrinkRows(rowCount);
    }
    public void ShrinkBays(int newBayCount)
    {
        EnsurePhysical();
        var newMaxBay = 2 * newBayCount - 1;
        if (newBayCount < 1 || newBayCount >= OddBayCount || !IsValidBayDelta(OddBayCount - newBayCount) || slots.Any(s => s.IsOccupied && s.Position.Bay > newMaxBay))
            throw new DomainException(ErrorCodes.BusinessRule03, "Không thể thu hẹp block qua các bay đang có container.");
        OddBayCount = newBayCount;
        slots.RemoveAll(slot => slot.Position.Bay > newMaxBay);
    }
    public void ShrinkRows(int newRowCount)
    {
        EnsurePhysical();
        if (newRowCount < 1 || newRowCount >= RowCount || slots.Any(s => s.IsOccupied && s.Position.Row > newRowCount))
            throw new DomainException(ErrorCodes.BusinessRule03, "Không thể thu hẹp block qua các row đang có container.");
        RowCount = newRowCount;
        slots.RemoveAll(slot => slot.Position.Row > newRowCount);
    }
    public bool IsSlotFree(YardPosition position) => !slots.Any(s => s.Position.Equals(position) && !s.IsAvailable);
    public YardPosition Occupy(Guid containerId, ContainerSize size, YardPosition position, Guid? movementId = null)
    {
        ArgumentNullException.ThrowIfNull(position);
        if (containerId == Guid.Empty) throw new DomainException(ErrorCodes.InvalidValue, "ID container là bắt buộc.");
        if (IsVirtual)
        {
            if (!CanAccept(size) || !position.IsVirtual || position.BlockCode != Code || virtualContainerIds.Contains(containerId) || (VirtualCapacity is not null && virtualContainerIds.Count >= VirtualCapacity)) throw new DomainException(ErrorCodes.BusinessRule04, "Block ảo không còn đủ sức chứa cho container này.");
            virtualContainerIds.Add(containerId);
            return position;
        }
        if (!CanAccept(size) || position.BlockCode != Code) throw new DomainException(ErrorCodes.BusinessRule01, "Block không thể tiếp nhận container này.");
        if (position.Bay > MaxOddBay || position.Row > RowCount || position.Tier > MaxTier) throw new DomainException(ErrorCodes.BusinessRule04, "Vị trí nằm ngoài phạm vi block.");
        if (size == ContainerSize.Feet20 && position.Bay % 2 == 0) throw new DomainException(ErrorCodes.BusinessRule04, "Container 20ft phải sử dụng bay lẻ.");
        // BR-07: a 40ft container occupies its fixed pair of odd bays.
        if (size == ContainerSize.Feet40 && position.Bay % 2 != 0) throw new DomainException(ErrorCodes.BusinessRule04, "Container 40ft phải sử dụng bay chẵn.");
        var positions = size == ContainerSize.Feet40 ? BayPair.FromEvenBay(position.Bay) : null;
        if (positions is not null && positions.SecondOddBay > MaxOddBay) throw new DomainException(ErrorCodes.BusinessRule04, "Container 40ft phải nằm trong cặp bay khả dụng.");
        var required = size == ContainerSize.Feet40 ? new[] { positions!.FirstOddBay, positions.SecondOddBay } : new[] { position.Bay };
        if (required.Any(bay => !HasSupportBelow(bay, position.Row, position.Tier)))
            throw new DomainException(ErrorCodes.BusinessRule04, "Container ở tầng trên phải được nâng đỡ bởi container trực tiếp bên dưới.");
        if (required.Any(bay =>
        {
            var slot = GetOrCreate(YardPosition.Create(Code, bay, position.Row, position.Tier));
            return slot.IsOccupied || (slot.ReservedForMovementId is not null && slot.ReservedForMovementId != movementId);
        })) throw new DomainException(ErrorCodes.BusinessRule04, "Vị trí yêu cầu trong bãi đã bị chiếm hoặc đã được đặt trước.");
        foreach (var bay in required) GetOrCreate(YardPosition.Create(Code, bay, position.Row, position.Tier)).Occupy(containerId, size, movementId);
        return position;
    }
    public void Reserve(Guid movementId, ContainerSize size, YardPosition position, Guid? containerId = null)
    {
        EnsurePhysical();
        if (!CanAccept(size) || position.IsVirtual || position.BlockCode != Code ||
            position.Bay > MaxOddBay || position.Row > RowCount || position.Tier > MaxTier)
            throw new DomainException(ErrorCodes.BusinessRule13, "Vị trí đích không hợp lệ cho block này.");
        if (size == ContainerSize.Feet20 && position.Bay % 2 == 0)
            throw new DomainException(ErrorCodes.BusinessRule13, "Container 20ft phải sử dụng bay lẻ.");
        if (size == ContainerSize.Feet40 && position.Bay % 2 != 0)
            throw new DomainException(ErrorCodes.BusinessRule13, "Container 40ft phải sử dụng bay chẵn.");
        int[] bays;
        if (size == ContainerSize.Feet40)
        {
            var pair = BayPair.FromEvenBay(position.Bay);
            bays = [pair.FirstOddBay, pair.SecondOddBay];
        }
        else
        {
            bays = [position.Bay];
        }
        if (bays.Any(bay => !HasSupportBelow(bay, position.Row, position.Tier)))
            throw new DomainException(ErrorCodes.BusinessRule13, "Container ở tầng trên phải được nâng đỡ bởi container trực tiếp bên dưới.");
        if (bays.Any(bay => bay > MaxOddBay))
            throw new DomainException(ErrorCodes.BusinessRule13, "Vị trí đích nằm ngoài phạm vi block.");
        var targetSlots = bays.Select(bay => GetOrCreate(YardPosition.Create(Code, bay, position.Row, position.Tier))).ToArray();
        if (targetSlots.Any(slot => !slot.IsAvailable))
            throw new DomainException(ErrorCodes.BusinessRule13, "Vị trí đích đã bị chiếm hoặc đã được đặt trước.");
        foreach (var slot in targetSlots) slot.Reserve(movementId, containerId, size);
    }
    public void ReleaseReservation(Guid movementId)
    {
        foreach (var slot in slots) slot.ReleaseReservation(movementId);
    }
    public void Vacate(Guid containerId)
    {
        virtualContainerIds.Remove(containerId);
        foreach (var slot in slots.Where(slot => slot.ContainerId == containerId)) slot.Vacate();
    }
    // BR-09: dedicated blocks are considered before Mixed blocks.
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
        if (IsVirtual || !CanAccept(size)) return null;
        if (size == ContainerSize.Feet40)
        {
            if (Type == BlockType.Mixed)
            {
                // BR-11: 40ft in Mixed block follows carpet laying: lowest Tier -> smallest BayPair -> smallest Row.
                for (var tier = 1; tier <= MaxTier; tier++)
                    for (var bay = 2; bay <= OddBayCount && BayPair.FromEvenBay(bay).SecondOddBay <= MaxOddBay; bay += 2)
                        for (var row = 1; row <= RowCount; row++)
                        {
                            var pair = BayPair.FromEvenBay(bay);
                            if (IsSlotFree(YardPosition.Create(Code, pair.FirstOddBay, row, tier)) &&
                                IsSlotFree(YardPosition.Create(Code, pair.SecondOddBay, row, tier)) &&
                                HasSupportBelow(pair.FirstOddBay, row, tier) &&
                                HasSupportBelow(pair.SecondOddBay, row, tier))
                                return YardPosition.Create(Code, bay, row, tier);
                        }
            }
            else
            {
                // Dedicated Only40 block: maintains existing convention (Tier -> Row -> BayPair).
                for (var tier = 1; tier <= MaxTier; tier++)
                    for (var row = 1; row <= RowCount; row++)
                        for (var bay = 2; bay <= OddBayCount && BayPair.FromEvenBay(bay).SecondOddBay <= MaxOddBay; bay += 2)
                        {
                            var pair = BayPair.FromEvenBay(bay);
                            if (IsSlotFree(YardPosition.Create(Code, pair.FirstOddBay, row, tier)) &&
                                IsSlotFree(YardPosition.Create(Code, pair.SecondOddBay, row, tier)) &&
                                HasSupportBelow(pair.FirstOddBay, row, tier) &&
                                HasSupportBelow(pair.SecondOddBay, row, tier))
                                return YardPosition.Create(Code, bay, row, tier);
                        }
            }
        }
        else
        {
            if (Type == BlockType.Mixed)
            {
                // BR-10 priority 1: fill the remaining half of a broken 40ft cell.
                for (var tier = 1; tier <= MaxTier; tier++)
                    for (var row = 1; row <= RowCount; row++)
                        for (var firstBay = 1; firstBay + 2 <= MaxOddBay; firstBay += 4)
                        {
                            var pair = new[] { firstBay, firstBay + 2 };
                            var occupied20 = pair
                                .Select(bay => slots.SingleOrDefault(slot =>
                                    slot.Position.Bay == bay &&
                                    slot.Position.Row == row &&
                                    slot.Position.Tier == tier))
                                .Count(slot => slot is { IsOccupied: true, OccupiedSize: ContainerSize.Feet20 });
                            if (occupied20 != 1) continue;

                            var availableBay = pair.FirstOrDefault(bay =>
                                IsSlotFree(YardPosition.Create(Code, bay, row, tier)) &&
                                HasSupportBelow(bay, row, tier));
                            if (availableBay != 0)
                                return YardPosition.Create(Code, availableBay, row, tier);
                        }

                // BR-10 priority 2: the final unpaired odd bay changes with block expansion.
                if (OddBayCount % 2 == 1)
                {
                    var unpairedBay = MaxOddBay;
                    for (var tier = 1; tier <= MaxTier; tier++)
                        for (var row = 1; row <= RowCount; row++)
                        {
                            var lastBay = YardPosition.Create(Code, unpairedBay, row, tier);
                            if (IsSlotFree(lastBay) && HasSupportBelow(lastBay.Bay, row, tier))
                                return lastBay;
                        }
                }
            }

            // BR-10 priority 3 and BR-11: tier, row, bay pair, then the smaller odd bay.
            for (var tier = 1; tier <= MaxTier; tier++)
                for (var row = 1; row <= RowCount; row++)
                    for (var firstBay = 1; firstBay <= MaxOddBay; firstBay += Type == BlockType.Mixed ? 4 : 2)
                        for (var offset = 0; offset < (Type == BlockType.Mixed ? 2 : 1); offset++)
                        {
                            var bay = firstBay + offset * 2;
                            if (bay > MaxOddBay) continue;
                            var position = YardPosition.Create(Code, bay, row, tier);
                            if (IsSlotFree(position) && HasSupportBelow(bay, row, tier))
                                return position;
                        }
        }
        return null;
    }
    private bool HasSupportBelow(int bay, int row, int tier) =>
        tier == 1 || slots.Any(slot =>
            slot.Position.Bay == bay &&
            slot.Position.Row == row &&
            slot.Position.Tier == tier - 1 &&
            slot.IsOccupied);
    private YardSlot GetOrCreate(YardPosition position) { var slot = slots.SingleOrDefault(s => s.Position.Equals(position)); if (slot is null) { slot = YardSlot.Create(position); slots.Add(slot); } return slot; }
    private void MaterializePhysicalSlots(int firstBayIndex = 1)
    {
        for (var tier = 1; tier <= MaxTier; tier++)
            for (var i = firstBayIndex; i <= OddBayCount; i++)
            {
                var bay = 2 * i - 1;
                for (var row = 1; row <= RowCount; row++)
                    GetOrCreate(YardPosition.Create(Code, bay, row, tier));
            }
    }
    private void EnsurePhysical() { if (IsVirtual) throw new DomainException(ErrorCodes.BusinessRule04, "Block ảo không có các vị trí bay, row hoặc tier."); }
    // BR-08: Only40 blocks must be created with complete fixed bay pairs.
    private static void ValidateDimensions(string code, BlockType type, int bays, int rows, int tiers) { if (string.IsNullOrWhiteSpace(code) || bays < 1 || !HasValidBayParity(type, bays) || rows < 1 || tiers < 1) throw InvalidDimensions(); }
    private bool HasValidBayParity(int bays) => HasValidBayParity(Type, bays);
    private static bool HasValidBayParity(BlockType type, int bays) => type switch { BlockType.Only40 => bays % 2 == 0, BlockType.Only20 or BlockType.Mixed => true, _ => false };
    private bool IsValidBayDelta(int delta) => Type != BlockType.Only40 || delta % 2 == 0;
    private static DomainException InvalidDimensions() => new(ErrorCodes.InvalidValue, "Kích thước Block không hợp lệ.");
}
