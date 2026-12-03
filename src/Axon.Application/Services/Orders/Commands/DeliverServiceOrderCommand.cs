using Axon.Application.Interfaces;
using Axon.Application.Invoicing.Commands;
using Axon.Domain.Entities.Inventory;
using Axon.Domain.Entities.Sales;
using Axon.Domain.Entities.Services;
using Axon.Domain.Entities.Taxes;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Commands;

public record ServiceDeliverPayment(PaymentMethod Method, decimal Amount, decimal? AmountTendered);

public record DeliverServiceOrderCommand(
    Guid OrderId,
    IReadOnlyList<ServiceDeliverPayment> Payments,
    string? Note,
    int? WarrantyDays = null) : IRequest<DeliverServiceOrderResult>;

public record DeliverServiceOrderResult(Guid OrderId, Guid SaleId, long? InvoiceNumber, decimal Total);

public class DeliverServiceOrderCommandValidator : AbstractValidator<DeliverServiceOrderCommand>
{
    public DeliverServiceOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        // Payments puede venir vacío si los abonos ya cubren el total; el cuadre
        // lo valida el motor de ventas (EnsurePaymentsMatchTotal).
    }
}

// Entrega la orden: genera una venta con el motor existente (misma factura/PDF),
// descuenta el stock de los repuestos y vincula la venta a la orden. NO exige
// una sesión de caja abierta (decisión de producto): usa la caja por defecto.
// La tasa de cada línea se discrimina como IVA en la factura (ver abajo).
public class DeliverServiceOrderCommandHandler : IRequestHandler<DeliverServiceOrderCommand, DeliverServiceOrderResult>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;
    private readonly IMediator _mediator;

    public DeliverServiceOrderCommandHandler(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserContext currentUser, IMediator mediator)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _mediator = mediator;
    }

    public async Task<DeliverServiceOrderResult> Handle(DeliverServiceOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        // Chequeo temprano para no construir la venta si la orden no se puede
        // entregar (el dominio lo re-valida en order.Deliver).
        if (order.Status is not (ServiceOrderStatus.Listo or ServiceOrderStatus.Rechazado))
        {
            throw new DomainException($"No se puede entregar una orden en estado '{order.Status}'.");
        }

        if (order.Items.Count == 0)
        {
            throw new DomainException("No se puede entregar una orden sin líneas para cobrar.");
        }

        if (order.TotalPaid - order.Total > Sale.PaymentTolerance)
        {
            throw new DomainException(
                $"Los abonos ({order.TotalPaid}) superan el total de la orden ({order.Total}). Ajusta antes de entregar.");
        }

        var cashRegister = await _dbContext.CashRegisters
            .Where(c => c.IsActive)
            .OrderByDescending(c => c.IsDefault)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("No hay una caja configurada para registrar el cobro.");

        var warehouse = await _dbContext.Warehouses.SingleOrDefaultAsync(w => w.IsDefault, cancellationToken)
            ?? throw new DomainException("No hay una bodega por defecto configurada.");

        var createdBy = _currentUser.UserId;

        // Repuestos: validar producto y stock (agrupado por producto).
        var partLines = order.Items.Where(i => i.ItemType == ServiceOrderItemType.Part).ToList();
        var productIds = partLines.Select(i => i.ProductId!.Value).Distinct().ToList();

        var products = await _dbContext.Products
            .Where(p => productIds.Contains(p.Id) && p.IsActive)
            .ToListAsync(cancellationToken);
        var productsById = products.ToDictionary(p => p.Id);

        foreach (var group in partLines.GroupBy(i => i.ProductId!.Value))
        {
            if (!productsById.TryGetValue(group.Key, out var product))
            {
                throw new DomainException("Un repuesto referencia un producto que ya no existe o está inactivo.");
            }

            var requested = group.Sum(i => i.Quantity);
            if (!product.IsInfiniteStock && product.Stock < requested)
            {
                throw new DomainException(
                    $"Stock insuficiente para {product.Name}. Disponible: {product.Stock}, requerido: {requested}.");
            }
        }

        // IVA del tenant: la tasa de cada línea se discrimina en la factura como
        // IVA (el caso de los talleres). Si no hay IVA activo o la línea no lleva
        // impuesto, la línea va sin desglose.
        var ivaTax = await _dbContext.TaxTypes
            .FirstOrDefaultAsync(t => t.Code == TaxCode.Iva && t.IsActive, cancellationToken);

        var sale = Sale.Create(
            cashRegister.Id,
            createdBy,
            customerId: null,
            customerName: order.CustomerName,
            notes: $"Orden de servicio {order.OrderNumber}");

        // Una línea de venta por línea de orden, con el total de la línea como
        // precio (cantidad 1) para que la venta cuadre exacto con la orden. El
        // precio es IVA incluido: SaleItem desquita la base con la tasa aplicada.
        foreach (var line in order.Items)
        {
            var description = line.Quantity > 1 ? $"{line.Description} (x{line.Quantity})" : line.Description;
            var productId = line.ItemType == ServiceOrderItemType.Part ? line.ProductId!.Value : Guid.Empty;
            productsById.TryGetValue(productId, out var p);
            var isPart = line.ItemType == ServiceOrderItemType.Part && p is not null;
            var sku = isPart ? p!.Sku : "SERVICIO";
            // Snapshot del costo del repuesto para que el reporte de rentabilidad
            // refleje el costo real al momento de la entrega (igual que en POS).
            var unitCost = isPart ? p!.Cost : 0m;

            var appliedTaxes = line.TaxRate > 0 && ivaTax is not null
                ? new[] { (ivaTax.Id, ivaTax.Name, line.TaxRate, (decimal?)null) }
                : Enumerable.Empty<(Guid, string, decimal, decimal?)>();

            var saleItem = SaleItem.Create(
                saleId: sale.Id,
                productId: productId,
                productName: description,
                productSku: sku,
                unitPrice: line.LineTotal,
                quantity: 1,
                unitCost: unitCost,
                appliedTaxes: appliedTaxes);

            sale.AddItem(saleItem);
        }

        var movements = new List<InventoryMovement>();
        var alerts = new List<StockAlert>();

        foreach (var group in partLines.GroupBy(i => i.ProductId!.Value))
        {
            var product = productsById[group.Key];
            var quantity = group.Sum(i => i.Quantity);
            var stockBefore = product.Stock;

            product.AdjustStock(-quantity);

            movements.Add(InventoryMovement.Create(
                product.Id, warehouse.Id, InventoryMovementType.Sale, -quantity, stockBefore,
                $"Entrega orden {order.OrderNumber}", createdBy));

            if (product.Stock <= product.MinStock)
            {
                alerts.Add(StockAlert.Create(product.Id, warehouse.Id, product.Stock, product.MinStock));
            }
        }

        // Los abonos ya cobrados se trasladan a la venta como pagos; el cliente
        // paga solo el saldo (request.Payments). La suma debe cubrir el total.
        foreach (var deposit in order.Payments)
        {
            sale.AddPayment(SalePayment.Create(sale.Id, deposit.Method, deposit.Amount));
        }

        foreach (var payment in request.Payments)
        {
            sale.AddPayment(SalePayment.Create(sale.Id, payment.Method, payment.Amount, payment.AmountTendered));
        }

        sale.EnsurePaymentsMatchTotal();

        _dbContext.Sales.Add(sale);
        _dbContext.InventoryMovements.AddRange(movements);
        _dbContext.StockAlerts.AddRange(alerts);

        order.Deliver(sale.Id, createdBy, request.Note, request.WarrantyDays);

        await _unitOfWork.CommitAsync(cancellationToken);

        long? invoiceNumber = null;
        if (sale.Status == SaleStatus.Completed)
        {
            var issue = await _mediator.Send(new IssueInvoiceCommand(sale.Id), cancellationToken);
            invoiceNumber = issue.Number;
        }

        return new DeliverServiceOrderResult(order.Id, sale.Id, invoiceNumber, sale.Total);
    }
}
