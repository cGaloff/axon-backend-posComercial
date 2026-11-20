using Axon.Application.Services.Orders.Commands;
using Axon.Application.Services.Orders.Queries;
using Axon.Application.Tests.TestSupport;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;

namespace Axon.Application.Tests.Services;

public class ServiceOrderTransitionHandlerTests
{
    private static async Task<Guid> SeedAsync(SqliteTestDatabase db, Action<ServiceOrder>? arrange = null)
    {
        await using var ctx = db.NewContext();
        var order = ServiceOrder.Create(1, Guid.NewGuid(), "No enciende", "Juan");
        arrange?.Invoke(order);
        ctx.ServiceOrders.Add(order);
        await ctx.SaveChangesAsync();
        return order.Id;
    }

    // Lleva la orden hasta Cotizado en el seed (líneas + diagnóstico requeridos).
    private static void HastaCotizado(ServiceOrder order)
    {
        var user = Guid.NewGuid();
        order.AddItem(ServiceOrderItem.Create(order.Id, ServiceOrderItemType.Labor, null, "Diagnóstico", 1, 20000));
        order.ChangeStatus(ServiceOrderStatus.EnDiagnostico, user);
        order.SetDiagnosis("Pantalla dañada");
        order.ChangeStatus(ServiceOrderStatus.Cotizado, user);
    }

    private static ChangeServiceOrderStatusCommandHandler Handler(
        Infrastructure.Persistence.TenantDbContext ctx, params string[] permissions)
    {
        var user = new FakeCurrentUserContext { Permissions = permissions };
        return new ChangeServiceOrderStatusCommandHandler(
            ctx, new FakeUnitOfWork(ctx), user,
            new FakePdfService(), new FakeEmailService(), new FakeWhatsAppService(), new FakeTenantConfigRepository());
    }

    [Fact]
    public async Task Transition_AvanzaYRegistraHistorial()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedAsync(db);

        await using (var ctx = db.NewContext())
        {
            await Handler(ctx).Handle(
                new ChangeServiceOrderStatusCommand(orderId, ServiceOrderStatus.EnDiagnostico, null),
                CancellationToken.None);
        }

        await using var read = db.NewContext();
        var historyHandler = new GetServiceOrderHistoryQueryHandler(read);
        var history = await historyHandler.Handle(new GetServiceOrderHistoryQuery(orderId), CancellationToken.None);

        Assert.Equal(2, history.Count); // creación + EnDiagnostico
        Assert.Equal("EnDiagnostico", history[^1].ToStatus);
        Assert.Equal("Recibido", history[^1].FromStatus);
    }

    [Fact]
    public async Task Aprobar_SinPermiso_Forbidden()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedAsync(db, HastaCotizado);

        await using var ctx = db.NewContext();
        var handler = Handler(ctx); // sin services:approve

        await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(
            new ChangeServiceOrderStatusCommand(orderId, ServiceOrderStatus.Aprobado, null),
            CancellationToken.None));
    }

    [Fact]
    public async Task Aprobar_ConPermiso_CambiaEstado()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedAsync(db, HastaCotizado);

        await using (var ctx = db.NewContext())
        {
            await Handler(ctx, "services:approve").Handle(
                new ChangeServiceOrderStatusCommand(orderId, ServiceOrderStatus.Aprobado, null),
                CancellationToken.None);
        }

        await using var read = db.NewContext();
        var order = await read.ServiceOrders.FindAsync(orderId);
        Assert.Equal(ServiceOrderStatus.Aprobado, order!.Status);
    }

    [Fact]
    public async Task Rechazar_SinMotivo_Lanza()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedAsync(db, HastaCotizado);

        await using var ctx = db.NewContext();
        var handler = Handler(ctx, "services:approve");

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new ChangeServiceOrderStatusCommand(orderId, ServiceOrderStatus.Rechazado, null),
            CancellationToken.None));
    }

    [Fact]
    public async Task TransicionInvalida_Lanza()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedAsync(db);

        await using var ctx = db.NewContext();
        var handler = Handler(ctx);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new ChangeServiceOrderStatusCommand(orderId, ServiceOrderStatus.Listo, null),
            CancellationToken.None));
    }

    [Fact]
    public async Task Cotizar_SinLineas_Lanza()
    {
        using var db = new SqliteTestDatabase();
        // En diagnóstico y con diagnóstico, pero sin líneas: no se puede cotizar.
        var orderId = await SeedAsync(db, o =>
        {
            o.ChangeStatus(ServiceOrderStatus.EnDiagnostico, Guid.NewGuid());
            o.SetDiagnosis("Pantalla dañada");
        });

        await using var ctx = db.NewContext();
        var handler = Handler(ctx);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new ChangeServiceOrderStatusCommand(orderId, ServiceOrderStatus.Cotizado, null),
            CancellationToken.None));
    }
}
