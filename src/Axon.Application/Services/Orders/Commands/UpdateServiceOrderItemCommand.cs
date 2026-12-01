using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Orders.Commands;

public record UpdateServiceOrderItemCommand(
    Guid OrderId,
    Guid ItemId,
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal TaxRate,
    bool ShowOnReport,
    decimal Discount = 0,
    decimal? DiscountPercentage = null) : IRequest<Unit>;

public class UpdateServiceOrderItemCommandValidator : AbstractValidator<UpdateServiceOrderItemCommand>
{
    public UpdateServiceOrderItemCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().WithMessage("La descripción de la línea es obligatoria.");
        RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("La cantidad debe ser mayor a cero.");
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TaxRate).GreaterThanOrEqualTo(0);
    }
}

public class UpdateServiceOrderItemCommandHandler : IRequestHandler<UpdateServiceOrderItemCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateServiceOrderItemCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(UpdateServiceOrderItemCommand request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        order.UpdateItem(
            request.ItemId, request.Description, request.Quantity,
            request.UnitPrice, request.TaxRate, request.ShowOnReport,
            request.Discount, request.DiscountPercentage);

        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
