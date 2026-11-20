using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Orders.Commands;

public record LinkPurchaseOrderCommand(Guid OrderId, Guid PurchaseOrderId) : IRequest<Unit>;

public class LinkPurchaseOrderCommandValidator : AbstractValidator<LinkPurchaseOrderCommand>
{
    public LinkPurchaseOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.PurchaseOrderId).NotEmpty();
    }
}

public class LinkPurchaseOrderCommandHandler : IRequestHandler<LinkPurchaseOrderCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public LinkPurchaseOrderCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(LinkPurchaseOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        var poExists = await _dbContext.PurchaseOrders
            .AnyAsync(po => po.Id == request.PurchaseOrderId, cancellationToken);
        if (!poExists)
        {
            throw new DomainException("La orden de compra no existe.");
        }

        order.LinkPurchaseOrder(request.PurchaseOrderId);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
