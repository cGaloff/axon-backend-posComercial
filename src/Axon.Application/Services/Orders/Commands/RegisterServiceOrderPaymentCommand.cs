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

public record RegisterServiceOrderPaymentCommand(
    Guid OrderId,
    PaymentMethod Method,
    decimal Amount,
    string? Note) : IRequest<Unit>;

public class RegisterServiceOrderPaymentCommandValidator : AbstractValidator<RegisterServiceOrderPaymentCommand>
{
    public RegisterServiceOrderPaymentCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("El monto del abono debe ser mayor a cero.");
    }
}

public class RegisterServiceOrderPaymentCommandHandler : IRequestHandler<RegisterServiceOrderPaymentCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;

    public RegisterServiceOrderPaymentCommandHandler(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserContext currentUser)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Unit> Handle(RegisterServiceOrderPaymentCommand request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        var payment = ServiceOrderPayment.Create(order.Id, request.Method, request.Amount, request.Note, _currentUser.UserId);
        order.RegisterPayment(payment);

        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
