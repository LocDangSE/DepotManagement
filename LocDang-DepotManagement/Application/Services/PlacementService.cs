using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;

namespace LocDang_DepotManagement.Application.Services;

public sealed class PlacementService(IBlockRepository blocks) : IPlacementService
{
    public async Task<LocationCandidateDto?> GetCandidateAsync(ContainerSize size, string? blockCode, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(blockCode))
        {
            var code = blockCode.Trim().ToUpperInvariant();
            var block = await blocks.FindByCodeAsync(code, ct)
                ?? throw new KeyNotFoundException($"Không tìm thấy block {code}.");

            if (block.IsVirtual)
                throw new DomainException(ErrorCodes.BusinessRule04, "Block ảo không có các slot vật lý.");

            if (!block.CanAccept(size))
                throw new DomainException(ErrorCodes.BusinessRule01, "Block không thể tiếp nhận kích thước container này.");

            if (block.FindAvailablePosition(size) is { } position)
            {
                return new LocationCandidateDto(position.BlockCode, position.Bay, position.Row, position.Tier, true, position.ToString());
            }

            return null;
        }

        var allBlocks = await blocks.ListAsync(ct);
        foreach (var block in allBlocks
            .Where(b => !b.IsVirtual)
            .Where(b => b.CanAccept(size))
            .OrderBy(b => b.Type == BlockType.Mixed)
            .ThenBy(b => b.Code))
        {
            if (block.FindAvailablePosition(size) is { } position)
            {
                return new LocationCandidateDto(position.BlockCode, position.Bay, position.Row, position.Tier, true, position.ToString());
            }
        }

        return null;
    }
}
