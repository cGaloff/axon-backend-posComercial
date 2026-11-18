using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Orders.Commands;

public record ChangeServiceOrderStatusCommand(Guid OrderId, ServiceOrderStatus ToStatus, string? Note) : IRequest<Unit>;

public class ChangeServiceOrderStatusCommandValidator : AbstractValidator<ChangeServiceOrderStatusCommand>
{
    public ChangeServiceOrderStatusCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
    }
}

public class ChangeServiceOrderStatusCommandHandler : IRequestHandler<ChangeServiceOrderStatusCommand, Unit>
{
    private const string ApprovePermission = "services:approve";

    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;

    public ChangeServiceOrderStatusCommandHandler(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserContext currentUser)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Unit> Handle(ChangeServiceOrderStatusCommand request, CancellationToken cancellationToken)
    {
        // Aprobar/rechazar la cotización es decisión del cliente y exige el
        // permiso específico services:approve (no basta services:write).
        var needsApproval = request.ToStatus is ServiceOrderStatus.Aprobado or ServiceOrderStatus.Rechazado;
        if (needsApproval && !_currentUser.HasPermission(ApprovePermission))
        {
            throw new ForbiddenException("No tienes permiso para aprobar o rechazar la cotización.");
        }

        // Items incluidos: la guarda de "Cotizado" exige al menos una línea.
        var order = await _dbContext.ServiceOrders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        order.ChangeStatus(request.ToStatus, _currentUser.UserId, request.Note);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
