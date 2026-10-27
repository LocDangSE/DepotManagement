using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Yard;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Yards.Commands.CreateBlock;

public sealed record CreateBlockCommand(BlockSummaryDto Request) : IRequest<BlockSummaryDto>;

public sealed class CreateBlockCommandHandler(
    IBlockRepository blocks,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateBlockCommand, BlockSummaryDto>
{
    public async Task<BlockSummaryDto> Handle(CreateBlockCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        if (string.IsNullOrWhiteSpace(request.Code))
            throw new DomainException(ErrorCodes.BusinessRule06, "Mã block là bắt buộc.");
        if (request.Code.Contains('-'))
            throw new DomainException(ErrorCodes.BusinessRule06, "Mã block không được chứa dấu gạch ngang '-'.");

        if (request.IsVirtual)
        {
            if (!request.VirtualCapacity.HasValue || request.VirtualCapacity.Value <= 0)
                throw new DomainException(ErrorCodes.BusinessRule06, "Sức chứa của block ảo phải là một số nguyên dương.");

            if (request.OddBayCount > 0 || request.RowCount > 0 || request.MaxTier > 0)
                throw new DomainException(ErrorCodes.BusinessRule06, "Block ảo không thể có kích thước vật lý (bay, row, tier).");

            var block = Block.CreateVirtual(request.Code, request.Type == 0 ? BlockType.Mixed : request.Type, request.VirtualCapacity);
            await blocks.AddAsync(block, cancellationToken);
            await auditLogs.AddAsync(
                AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Create, nameof(Block), block.Id.ToString(), "Virtual block created", null, JsonSerializer.Serialize(new { block.Code, block.Type, block.IsVirtual, block.VirtualCapacity }), null, clock.UtcNow),
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return ToSummary(block);
        }
        else
        {
            if (request.VirtualCapacity.HasValue && request.VirtualCapacity.Value > 0)
                throw new DomainException(ErrorCodes.BusinessRule06, "Block vật lý không được có tọa độ ảo.");

            if (request.OddBayCount < 1 || request.RowCount < 1 || request.MaxTier < 1)
                throw new DomainException(ErrorCodes.BusinessRule06, "Block vật lý phải có kích thước hợp lệ (bay, row, tier).");

            if (request.Type == BlockType.Only40 && request.OddBayCount % 2 != 0)
                throw new DomainException(ErrorCodes.BusinessRule08, "Block chứa container 40ft phải có số lượng bay chẵn.");

            var block = Block.Create(request.Code, request.Type, request.OddBayCount, request.RowCount, request.MaxTier);
            await blocks.AddAsync(block, cancellationToken);
            await auditLogs.AddAsync(
                AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Create, nameof(Block), block.Id.ToString(), "Block created", null, JsonSerializer.Serialize(new { block.Code, block.Type, block.IsVirtual }), null, clock.UtcNow),
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return ToSummary(block);
        }
    }

    private static BlockSummaryDto ToSummary(Block block) =>
        new(block.Id, block.Code, block.Type, block.OddBayCount, block.RowCount, block.MaxTier, block.IsVirtual, block.VirtualCapacity, block.Slots.Count, block.Slots.Count(slot => slot.IsOccupied));
}

