using Axon.Application.Interfaces;
using Axon.Domain.Entities.Sales;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Orders.Commands;

public record ServiceRefundInput(PaymentMethod Method, decimal Amount, string? Note);

public record CancelServiceOrderCommand(
    Guid OrderId,
    string Reason,
    IReadOnlyList<ServiceRefundInput> Refunds) : IRequest<Unit>;

public class CancelServiceOrderCommandValidator : AbstractValidator<CancelServiceOrderCommand>
{
    public CancelServiceOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("El motivo de cancelación es obligatorio.");
        RuleForEach(x => x.Refunds).ChildRules(r =>
        {
            r.RuleFor(x => x.Amount).GreaterThan(0).WithMessage("El monto del reembolso debe ser mayor a cero.");
        });
    }
}

public class CancelServiceOrderCommandHandler : IRequestHandler<CancelServiceOrderCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;

    public CancelServiceOrderCommandHandler(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserContext currentUser)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Unit> Handle(CancelServiceOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .Include(o => o.Payments)
            .Include(o => o.Refunds)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        var refunds = request.Refunds
            .Select(r => ServiceOrderRefund.Create(order.Id, r.Method, r.Amount, r.Note, _currentUser.UserId))
            .ToList();

        order.Cancel(_currentUser.UserId, request.Reason, refunds);

        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
