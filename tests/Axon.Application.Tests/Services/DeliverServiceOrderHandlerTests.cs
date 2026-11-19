using Microsoft.EntityFrameworkCore;
using Axon.Application.Invoicing.Commands;
using Axon.Application.Services.Orders.Commands;
using Axon.Application.Tests.TestSupport;
using Axon.Domain.Entities.Inventory;
using Axon.Domain.Entities.Sales;
using Axon.Domain.Entities.Services;
using Axon.Domain.Entities.Taxes;
using Axon.Domain.Exceptions;
using MediatR;
using CashRegisterEntity = Axon.Domain.Entities.CashRegister.CashRegister;
using InventoryUnit = Axon.Domain.Entities.Inventory.Unit;

namespace Axon.Application.Tests.Services;

public class DeliverServiceOrderHandlerTests
{
    // La emisión de factura ya se prueba en ventas y usa una secuencia que SQLite
    // no tiene; acá se aísla con un stub que devuelve una factura cualquiera.
    private sealed class StubInvoiceMediator : IMediator
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)
        {
            await Task.CompletedTask;
            if (request is IssueInvoiceCommand)
            {
                return (TResponse)(object)new IssueInvoiceResult(Guid.NewGuid(), 1, Array.Empty<byte>());
            }

            throw new NotSupportedException();
        }

        public Task Send<TRequest>(TRequest request, CancellationToken ct = default) where TRequest : IRequest => Task.CompletedTask;
        public Task<object?> Send(object request, CancellationToken ct = default) => Task.FromResult<object?>(null);
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> r, CancellationToken ct = default) => throw new NotSupportedException();
        public IAsyncEnumerable<object?> CreateStream(object r, CancellationToken ct = default) => throw new NotSupportedException();
        public Task Publish(object n, CancellationToken ct = default) => Task.CompletedTask;
        public Task Publish<TNotification>(TNotification n, CancellationToken ct = default) where TNotification : INotification => Task.CompletedTask;
    }

    private static async Task SeedInfraAsync(SqliteTestDatabase db)
    {
        await using var ctx = db.NewContext();
        ctx.CashRegisters.Add(CashRegisterEntity.Create("Caja Principal", "", isDefault: true));
        ctx.Warehouses.Add(Warehouse.Create("Bodega", "", isDefault: true));
        await ctx.SaveChangesAsync();
    }

    private static void HastaListo(ServiceOrder order, ServiceOrderItem item)
    {
        var user = Guid.NewGuid();
        order.AddItem(item);
        order.ChangeStatus(ServiceOrderStatus.EnDiagnostico, user);
        order.SetDiagnosis("Diagnóstico");
        order.ChangeStatus(ServiceOrderStatus.Cotizado, user);
        order.ChangeStatus(ServiceOrderStatus.Aprobado, user);
        order.ChangeStatus(ServiceOrderStatus.EnReparacion, user);
        order.ChangeStatus(ServiceOrderStatus.Listo, user);
    }

    private static DeliverServiceOrderCommandHandler Handler(Infrastructure.Persistence.TenantDbContext ctx) =>
        new(ctx, new FakeUnitOfWork(ctx), new FakeCurrentUserContext(), new StubInvoiceMediator());

    [Fact]
    public async Task Abono_ActualizaSaldo_YEntregaCobraElSaldo()
    {
        using var db = new SqliteTestDatabase();
        await SeedInfraAsync(db);

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            var order = ServiceOrder.Create(7, Guid.NewGuid(), "falla", "Juan");
            HastaListo(order, ServiceOrderItem.Create(order.Id, ServiceOrderItemType.Labor, null, "Mano de obra", 1, 40000));
            ctx.ServiceOrders.Add(order);
            await ctx.SaveChangesAsync();
            orderId = order.Id;
        }

        // Abono de 15.000.
        await using (var ctx = db.NewContext())
        {
            var handler = new RegisterServiceOrderPaymentCommandHandler(ctx, new FakeUnitOfWork(ctx), new FakeCurrentUserContext());
            await handler.Handle(new RegisterServiceOrderPaymentCommand(orderId, PaymentMethod.Cash, 15000, "Anticipo"), CancellationToken.None);
        }

        await using (var ctx = db.NewContext())
        {
            var withPayments = await ctx.ServiceOrders.Include(o => o.Payments).Include(o => o.Items).FirstAsync(o => o.Id == orderId);
            Assert.Equal(15000m, withPayments.TotalPaid);
            Assert.Equal(25000m, withPayments.BalanceDue);
        }

        // Entrega cobrando solo el saldo (25.000).
        await using (var ctx = db.NewContext())
        {
            await Handler(ctx).Handle(new DeliverServiceOrderCommand(
                orderId, new[] { new ServiceDeliverPayment(PaymentMethod.Cash, 25000, null) }, null),
                CancellationToken.None);
        }

        await using var read = db.NewContext();
        var sale = read.Sales.Include(s => s.Payments).Single();
        Assert.Equal(40000m, sale.Payments.Sum(p => p.Amount)); // abono + saldo
        Assert.Equal(2, sale.Payments.Count);
    }

    [Fact]
    public async Task Abono_CubreTotal_EntregaSinPagoAdicional()
    {
        using var db = new SqliteTestDatabase();
        await SeedInfraAsync(db);

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            var order = ServiceOrder.Create(8, Guid.NewGuid(), "falla", "Juan");
            HastaListo(order, ServiceOrderItem.Create(order.Id, ServiceOrderItemType.Labor, null, "Mano de obra", 1, 40000));
            ctx.ServiceOrders.Add(order);
            await ctx.SaveChangesAsync();
            orderId = order.Id;
        }

        await using (var ctx = db.NewContext())
        {
            var handler = new RegisterServiceOrderPaymentCommandHandler(ctx, new FakeUnitOfWork(ctx), new FakeCurrentUserContext());
            await handler.Handle(new RegisterServiceOrderPaymentCommand(orderId, PaymentMethod.Cash, 40000, null), CancellationToken.None);
        }

        await using (var ctx = db.NewContext())
        {
            await Handler(ctx).Handle(new DeliverServiceOrderCommand(
                orderId, Array.Empty<ServiceDeliverPayment>(), null), CancellationToken.None);
        }

        await using var read = db.NewContext();
        var delivered = await read.ServiceOrders.FindAsync(orderId);
        Assert.Equal(ServiceOrderStatus.Entregado, delivered!.Status);
    }

    [Fact]
    public async Task Deliver_ManoDeObra_GeneraVentaYMarcaEntregada()
    {
        using var db = new SqliteTestDatabase();
        await SeedInfraAsync(db);

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            var order = ServiceOrder.Create(1, Guid.NewGuid(), "No enciende", "Juan");
            HastaListo(order, ServiceOrderItem.Create(order.Id, ServiceOrderItemType.Labor, null, "Mano de obra", 1, 40000));
            ctx.ServiceOrders.Add(order);
            await ctx.SaveChangesAsync();
            orderId = order.Id;
        }

        DeliverServiceOrderResult result;
        await using (var ctx = db.NewContext())
        {
            result = await Handler(ctx).Handle(new DeliverServiceOrderCommand(
                orderId, new[] { new ServiceDeliverPayment(PaymentMethod.Cash, 40000, null) }, null),
                CancellationToken.None);
        }

        Assert.Equal(40000m, result.Total);
        Assert.Equal(1, result.InvoiceNumber);

        await using var read = db.NewContext();
        var savedOrder = await read.ServiceOrders.FindAsync(orderId);
        Assert.Equal(ServiceOrderStatus.Entregado, savedOrder!.Status);
        Assert.Equal(result.SaleId, savedOrder.SaleId);
        Assert.Single(read.Sales);
    }

    [Fact]
    public async Task Deliver_Repuesto_DescuentaStock()
    {
        using var db = new SqliteTestDatabase();
        await SeedInfraAsync(db);

        Guid productId;
        await using (var ctx = db.NewContext())
        {
            var category = Category.Create("Repuestos", "");
            var unit = InventoryUnit.Create("Unidad", "und");
            ctx.Categories.Add(category);
            ctx.Units.Add(unit);
            await ctx.SaveChangesAsync();

            var product = Product.Create("SKU1", "Pantalla A54", 100000, 50000, 1, category.Id, unit.Id);
            product.AdjustStock(5);
            ctx.Products.Add(product);
            await ctx.SaveChangesAsync();
            productId = product.Id;
        }

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            var order = ServiceOrder.Create(2, Guid.NewGuid(), "Pantalla rota", "Ana");
            HastaListo(order, ServiceOrderItem.Create(order.Id, ServiceOrderItemType.Part, productId, "Pantalla A54", 2, 100000));
            ctx.ServiceOrders.Add(order);
            await ctx.SaveChangesAsync();
            orderId = order.Id;
        }

        await using (var ctx = db.NewContext())
        {
            await Handler(ctx).Handle(new DeliverServiceOrderCommand(
                orderId, new[] { new ServiceDeliverPayment(PaymentMethod.Cash, 200000, null) }, null),
                CancellationToken.None);
        }

        await using var read = db.NewContext();
        var savedProduct = await read.Products.FindAsync(productId);
        Assert.Equal(3, savedProduct!.Stock); // 5 - 2
        Assert.Single(read.InventoryMovements);
    }

    [Fact]
    public async Task Deliver_ConIva_DiscriminaElImpuestoEnLaVenta()
    {
        using var db = new SqliteTestDatabase();
        await SeedInfraAsync(db);
        await using (var ctx = db.NewContext())
        {
            ctx.TaxTypes.Add(TaxType.Create(TaxCode.Iva, "IVA", "IVA 19%"));
            await ctx.SaveChangesAsync();
        }

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            var order = ServiceOrder.Create(9, Guid.NewGuid(), "falla", "Juan");
            // Mano de obra: base 100.000 + IVA 19% => total de línea 119.000.
            HastaListo(order, ServiceOrderItem.Create(order.Id, ServiceOrderItemType.Labor, null, "Mano de obra", 1, 100000, taxRate: 19));
            ctx.ServiceOrders.Add(order);
            await ctx.SaveChangesAsync();
            orderId = order.Id;
        }

        await using (var ctx = db.NewContext())
        {
            await Handler(ctx).Handle(new DeliverServiceOrderCommand(
                orderId, new[] { new ServiceDeliverPayment(PaymentMethod.Cash, 119000, null) }, null),
                CancellationToken.None);
        }

        await using var read = db.NewContext();
        var sale = read.Sales.Include(s => s.Items).ThenInclude(i => i.Taxes).Single();
        Assert.Equal(119000m, sale.Total);
        var tax = sale.Items.Single().Taxes.Single();
        Assert.Equal(19m, tax.Percentage);
        Assert.Equal(19000m, tax.Amount); // IVA sobre base 100.000
    }

    [Fact]
    public async Task Deliver_EstadoInvalido_Lanza()
    {
        using var db = new SqliteTestDatabase();
        await SeedInfraAsync(db);

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            var order = ServiceOrder.Create(3, Guid.NewGuid(), "falla", "Juan"); // Recibido
            order.AddItem(ServiceOrderItem.Create(order.Id, ServiceOrderItemType.Labor, null, "x", 1, 1000));
            ctx.ServiceOrders.Add(order);
            await ctx.SaveChangesAsync();
            orderId = order.Id;
        }

        await using var ctx2 = db.NewContext();
        await Assert.ThrowsAsync<DomainException>(() => Handler(ctx2).Handle(
            new DeliverServiceOrderCommand(orderId, new[] { new ServiceDeliverPayment(PaymentMethod.Cash, 1000, null) }, null),
            CancellationToken.None));
    }

    [Fact]
    public async Task Deliver_PagoNoCuadra_Lanza()
    {
        using var db = new SqliteTestDatabase();
        await SeedInfraAsync(db);

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            var order = ServiceOrder.Create(4, Guid.NewGuid(), "falla", "Juan");
            HastaListo(order, ServiceOrderItem.Create(order.Id, ServiceOrderItemType.Labor, null, "Mano de obra", 1, 40000));
            ctx.ServiceOrders.Add(order);
            await ctx.SaveChangesAsync();
            orderId = order.Id;
        }

        await using var ctx2 = db.NewContext();
        await Assert.ThrowsAsync<DomainException>(() => Handler(ctx2).Handle(
            new DeliverServiceOrderCommand(orderId, new[] { new ServiceDeliverPayment(PaymentMethod.Cash, 10000, null) }, null),
            CancellationToken.None));
    }
}
