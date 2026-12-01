using Axon.Application.Services.Orders;
using Axon.Application.Services.Orders.Commands;
using Axon.Application.Services.Orders.Queries;
using Axon.Application.Tests.TestSupport;
using Axon.Domain.Entities.Services;
using TenantConfigEntity = Axon.Domain.Entities.TenantConfig;

namespace Axon.Application.Tests.Services;

public class ServiceOrderReportAndNotifyTests
{
    [Fact]
    public void WhatsAppLink_SinTelefono_NoGeneraEnlace()
    {
        var (link, hasPhone) = WhatsAppLink.Build(null, "Taller", "OS-000001");

        Assert.Null(link);
        Assert.False(hasPhone);
    }

    [Fact]
    public void WhatsAppLink_ConTelefono_ArmaEnlaceWaMe()
    {
        var (link, hasPhone) = WhatsAppLink.Build("+57 300 123 4567", "Taller", "OS-000001");

        Assert.True(hasPhone);
        Assert.StartsWith("https://wa.me/573001234567?text=", link);
        Assert.Contains("OS-000001", link);
    }

    [Fact]
    public async Task Report_GeneraPdf()
    {
        await using var db = TestDbContextFactory.Create();
        var order = ServiceOrder.Create(1, Guid.NewGuid(), "No enciende", "Juan");
        db.ServiceOrders.Add(order);
        await db.SaveChangesAsync();

        var config = TenantConfigEntity.Create("Mi Taller");
        var handler = new GetServiceOrderReportQueryHandler(db, new FakePdfService(), new FakeTenantConfigRepository(config));

        var pdf = await handler.Handle(new GetServiceOrderReportQuery(order.Id), CancellationToken.None);

        Assert.NotEmpty(pdf);
    }

    [Fact]
    public async Task WhatsappLinkQuery_DevuelveEnlaceCuandoHayTelefono()
    {
        await using var db = TestDbContextFactory.Create();
        var order = ServiceOrder.Create(1, Guid.NewGuid(), "falla", "Juan", customerPhone: "3001234567");
        db.ServiceOrders.Add(order);
        await db.SaveChangesAsync();

        var handler = new GetServiceOrderWhatsappLinkQueryHandler(db, new FakeTenantContext(), new FakeTenantConfigRepository());
        var result = await handler.Handle(new GetServiceOrderWhatsappLinkQuery(order.Id), CancellationToken.None);

        Assert.True(result.HasPhone);
        Assert.Contains("wa.me/3001234567", result.WhatsappLink);
    }

    [Fact]
    public async Task Transicion_A_Listo_EnviaCorreoSiHayEmail()
    {
        using var db = new SqliteTestDatabase();

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            var order = ServiceOrder.Create(1, Guid.NewGuid(), "No enciende", "Juan", customerEmail: "juan@test.com");
            var user = Guid.NewGuid();
            order.AddItem(ServiceOrderItem.Create(order.Id, ServiceOrderItemType.Labor, null, "Diagnóstico", 1, 20000));
            order.ChangeStatus(ServiceOrderStatus.EnDiagnostico, user);
            order.SetDiagnosis("Diag");
            order.ChangeStatus(ServiceOrderStatus.Cotizado, user);
            order.ChangeStatus(ServiceOrderStatus.Aprobado, user);
            order.ChangeStatus(ServiceOrderStatus.EnReparacion, user);
            ctx.ServiceOrders.Add(order);
            await ctx.SaveChangesAsync();
            orderId = order.Id;
        }

        var email = new FakeEmailService();
        var config = TenantConfigEntity.Create("Mi Taller");

        await using (var ctx = db.NewContext())
        {
            var handler = new ChangeServiceOrderStatusCommandHandler(
                ctx, new FakeUnitOfWork(ctx), new FakeCurrentUserContext(),
                new FakePdfService(), email, new FakeWhatsAppService(), new FakeTenantConfigRepository(config));

            await handler.Handle(
                new ChangeServiceOrderStatusCommand(orderId, ServiceOrderStatus.Listo, null), CancellationToken.None);
        }

        Assert.Equal("juan@test.com", email.LastServiceOrderReadyEmail);
    }
}
