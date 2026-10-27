using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Yard;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Yards.Commands.DeleteBlock;

public sealed record DeleteBlockCommand(Guid BlockId) : IRequest<bool>;

public sealed class DeleteBlockCommandHandler(
    IBlockRepository blocks,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteBlockCommand, bool>
{
    public async Task<bool> Handle(DeleteBlockCommand command, CancellationToken cancellationToken)
    {
        var deleted = false;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var block = await blocks.GetForUpdateAsync(command.BlockId, token);
            if (block is null) return;
            if (block.Slots.Any(slot => slot.IsOccupied || slot.ReservedForMovementId is not null) ||
                block.VirtualContainerIds.Count != 0)
                throw new DomainException(ErrorCodes.BusinessRule03, "Không thể xóa block đang chứa container hoặc có slot đã đặt trước.");

            blocks.Remove(block);
            await auditLogs.AddAsync(
                AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Delete, nameof(Block), block.Id.ToString(), "Block deleted", JsonSerializer.Serialize(new { block.Code }), null, null, clock.UtcNow),
                token);
            deleted = true;
        }, cancellationToken);

        return deleted;
    }
}

