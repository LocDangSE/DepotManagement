using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.Entities.Yard;
using LocDang_DepotManagement.Application.DTOs.Movements;

namespace LocDang_DepotManagement.Application.Features.Relocations.Common;

internal static class RelocationOptionHelper
{
    public static IReadOnlyList<RelocationOptionDto> GetOptionsForContainer(
        Container container,
        IEnumerable<Block> yardBlocks)
    {
        var currentPosition = container.OpenStay?.CurrentPosition;
        var validOptions = new List<RelocationOptionDto>();
        var candidates = yardBlocks
            .Where(block => !block.IsVirtual)
            .Where(block => block.CanAccept(container.Size))
            .OrderBy(block => block.Type == BlockType.Mixed)
            .ThenBy(block => block.Code)
            .ToList();

        foreach (var block in candidates)
        {
            var pos = block.FindAvailablePosition(container.Size);
            if (pos is not null && (currentPosition is null || pos != currentPosition))
            {
                validOptions.Add(new RelocationOptionDto(pos.BlockCode, pos.Bay, pos.Row, pos.Tier, validOptions.Count == 0));
            }
        }

        return validOptions;
    }
}

