using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;

namespace LocDang_DepotManagement.Application.Services;

public sealed class PlacementService(IBlockRepository blocks) : IPlacementService
{
    public async Task<YardSlotDto?> GetCandidateAsync(ContainerSize size, string? blockCode, CancellationToken ct = default)
    {
        var allBlocks = await blocks.ListAsync(ct);
        if (!string.IsNullOrWhiteSpace(blockCode))
        {
            allBlocks = allBlocks.Where(block => block.Code == blockCode.Trim().ToUpperInvariant()).ToList();
        }

        foreach (var block in allBlocks
            .Where(block => !block.IsVirtual)
            .Where(block => block.CanAccept(size))
            .OrderBy(block => block.Type == BlockType.Mixed)
            .ThenBy(block => block.Code))
        {
            if (block.FindAvailablePosition(size) is { } position)
                return new YardSlotDto(position.ToString(), false, null, size);
        }

        return null;
    }
}
