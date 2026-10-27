using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Yard;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Yards.Commands.UpdateBlock;

public sealed record UpdateBlockCommand(Guid BlockId, BlockSummaryDto Request) : IRequest<BlockSummaryDto?>;

public sealed class UpdateBlockCommandHandler(
    IBlockRepository blocks,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateBlockCommand, BlockSummaryDto?>
{
    public async Task<BlockSummaryDto?> Handle(UpdateBlockCommand command, CancellationToken cancellationToken)
    {
        var blockId = command.BlockId;
        var request = command.Request;
        BlockSummaryDto? result = null;

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var block = await blocks.GetForUpdateAsync(blockId, token);
            if (block is null) return;
            if (block.IsVirtual)
                throw new DomainException(ErrorCodes.BusinessRule08, "Không thể thay đổi kích thước của block ảo.");

            if (request.Code.Trim().ToUpperInvariant() != block.Code ||
                request.Type != block.Type ||
                request.MaxTier != block.MaxTier)
                throw new DomainException(ErrorCodes.BusinessRule08, "Mã block, loại block và MaxTier không thể thay đổi.");

            var oldDimensions = JsonSerializer.Serialize(new { block.OddBayCount, block.RowCount, block.MaxTier });
            block.Resize(request.OddBayCount, request.RowCount);
            blocks.Update(block);
            var newDimensions = JsonSerializer.Serialize(new { block.OddBayCount, block.RowCount, block.MaxTier });
            await auditLogs.AddAsync(
                AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Update, nameof(Block), block.Id.ToString(), "Block dimensions updated", oldDimensions, newDimensions, null, clock.UtcNow),
                token);
            result = ToSummary(block);
        }, cancellationToken);

        return result;
    }

    private static BlockSummaryDto ToSummary(Block block) =>
        new(block.Id, block.Code, block.Type, block.OddBayCount, block.RowCount, block.MaxTier, block.IsVirtual, block.VirtualCapacity, block.Slots.Count, block.Slots.Count(slot => slot.IsOccupied));
}

