using Microsoft.EntityFrameworkCore;
using Axon.Application.Services.Orders.Commands;
using Axon.Application.Tests.TestSupport;
using Axon.Domain.Entities.Sales;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;

namespace Axon.Application.Tests.Services;

public class CancelServiceOrderHandlerTests
{
    private static ServiceOrder OrdenConAbono(out Guid orderId)
    {
        var order = ServiceOrder.Create(1, Guid.NewGuid(), "falla", "Juan");
        order.AddItem(ServiceOrderItem.Create(order.Id, ServiceOrderItemType.Labor, null, "Mano de obra", 1, 50000));
        var payment = ServiceOrderPayment.Create(order.Id, PaymentMethod.Cash, 20000, "Anticipo", Guid.NewGuid());
        order.RegisterPayment(payment);
        orderId = order.Id;
        return order;
    }

    [Fact]
    public async Task Cancel_ConAbono_YReembolso_OK()
    {
        using var db = new SqliteTestDatabase();

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            ctx.ServiceOrders.Add(OrdenConAbono(out orderId));
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = db.NewContext())
        {
            var handler = new CancelServiceOrderCommandHandler(ctx, new FakeUnitOfWork(ctx), new FakeCurrentUserContext());
            await handler.Handle(new CancelServiceOrderCommand(
                orderId,
                "Cliente desistió",
                new[] { new ServiceRefundInput(PaymentMethod.Cash, 20000, "Devuelto en efectivo") }),
                CancellationToken.None);
        }

        await using var read = db.NewContext();
        var order = await read.ServiceOrders
            .Include(o => o.Refunds)
            .FirstAsync(o => o.Id == orderId);

        Assert.Equal(ServiceOrderStatus.Cancelado, order.Status);
        Assert.Single(order.Refunds);
        Assert.Equal(20000m, order.TotalRefunded);
    }

    [Fact]
    public async Task Cancel_SinAbono_OK_SinReembolsos()
    {
        using var db = new SqliteTestDatabase();

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            var newOrder = ServiceOrder.Create(2, Guid.NewGuid(), "falla", "Ana");
            orderId = newOrder.Id;
            ctx.ServiceOrders.Add(newOrder);
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = db.NewContext())
        {
            var handler = new CancelServiceOrderCommandHandler(ctx, new FakeUnitOfWork(ctx), new FakeCurrentUserContext());
            await handler.Handle(new CancelServiceOrderCommand(orderId, "No volvió", new List<ServiceRefundInput>()),
                CancellationToken.None);
        }

        await using var read = db.NewContext();
        var order = await read.ServiceOrders.FindAsync(orderId);
        Assert.Equal(ServiceOrderStatus.Cancelado, order!.Status);
    }

    [Fact]
    public async Task Cancel_ConAbono_SinReembolso_Lanza()
    {
        using var db = new SqliteTestDatabase();

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            ctx.ServiceOrders.Add(OrdenConAbono(out orderId));
            await ctx.SaveChangesAsync();
        }

        await using var ctx2 = db.NewContext();
        var handler = new CancelServiceOrderCommandHandler(ctx2, new FakeUnitOfWork(ctx2), new FakeCurrentUserContext());

        await Assert.ThrowsAsync<DomainException>(() =>
            handler.Handle(new CancelServiceOrderCommand(orderId, "Cancelar", new List<ServiceRefundInput>()),
                CancellationToken.None));
    }
}
