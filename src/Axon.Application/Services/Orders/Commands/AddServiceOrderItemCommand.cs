using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Commands;

public record AddServiceOrderItemCommand(
    Guid OrderId,
    ServiceOrderItemType ItemType,
    Guid? ProductId,
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal TaxRate,
    bool ShowOnReport,
    decimal Discount = 0,
    decimal? DiscountPercentage = null) : IRequest<Guid>;

public class AddServiceOrderItemCommandValidator : AbstractValidator<AddServiceOrderItemCommand>
{
    public AddServiceOrderItemCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().WithMessage("La descripción de la línea es obligatoria.");
        RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("La cantidad debe ser mayor a cero.");
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TaxRate).GreaterThanOrEqualTo(0);

        RuleFor(x => x.ProductId)
            .NotNull().WithMessage("Un repuesto debe referenciar un producto.")
            .When(x => x.ItemType == ServiceOrderItemType.Part);
    }
}

public class AddServiceOrderItemCommandHandler : IRequestHandler<AddServiceOrderItemCommand, Guid>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public AddServiceOrderItemCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Guid> Handle(AddServiceOrderItemCommand request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        if (request.ItemType == ServiceOrderItemType.Part)
        {
            var productExists = await _dbContext.Products
                .AnyAsync(p => p.Id == request.ProductId, cancellationToken);

            if (!productExists)
            {
                throw new DomainException("El producto del repuesto no existe.");
            }
        }

        var item = ServiceOrderItem.Create(
            order.Id, request.ItemType, request.ProductId, request.Description,
            request.Quantity, request.UnitPrice, request.TaxRate, request.ShowOnReport,
            request.Discount, request.DiscountPercentage);

        order.AddItem(item);
        await _unitOfWork.CommitAsync(cancellationToken);

        return item.Id;
    }
}
