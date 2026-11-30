using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Orders.Commands;

public record UpdateServiceOrderCommand(
    Guid OrderId,
    string? CustomerName,
    string? CustomerEmail,
    string? CustomerPhone,
    ServiceOrderEquipmentInput? Equipment,
    string? ServiceAddress,
    string? Notes,
    DateTime? PromisedAt,
    string? ReportedProblem = null) : IRequest<Unit>;

public class UpdateServiceOrderCommandValidator : AbstractValidator<UpdateServiceOrderCommand>
{
    public UpdateServiceOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.CustomerName)
            .NotEmpty().WithMessage("El nombre del cliente no puede estar vacío.")
            .When(x => x.CustomerName is not null);
        RuleFor(x => x.CustomerEmail)
            .EmailAddress().WithMessage("El correo del cliente no tiene un formato válido.")
            .When(x => !string.IsNullOrWhiteSpace(x.CustomerEmail));
        RuleFor(x => x.ReportedProblem)
            .NotEmpty().WithMessage("El problema reportado no puede estar vacío.")
            .When(x => x.ReportedProblem is not null);
    }
}

public class UpdateServiceOrderCommandHandler : IRequestHandler<UpdateServiceOrderCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateServiceOrderCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(UpdateServiceOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        order.UpdateDetails(
            request.CustomerName,
            request.CustomerEmail,
            request.CustomerPhone,
            request.Equipment?.Type,
            request.Equipment?.Brand,
            request.Equipment?.Model,
            request.Equipment?.Serial,
            request.Equipment?.ReceivedAccessories,
            request.Equipment?.UnlockCode,
            request.ServiceAddress,
            request.Notes,
            request.PromisedAt,
            request.ReportedProblem);

        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
