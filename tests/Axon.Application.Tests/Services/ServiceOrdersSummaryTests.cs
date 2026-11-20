using Axon.Application.Services.Orders.Queries;
using Axon.Application.Tests.TestSupport;
using Axon.Domain.Entities.Services;

namespace Axon.Application.Tests.Services;

public class ServiceOrdersSummaryTests
{
    [Fact]
    public async Task Summary_CuentaPorEstadoYVencidas()
    {
        await using var db = TestDbContextFactory.Create();
        var user = Guid.NewGuid();

        // Recibida, a tiempo.
        db.ServiceOrders.Add(ServiceOrder.Create(1, user, "a", "A", promisedAt: DateTime.UtcNow.AddDays(2)));
        // Recibida, vencida (prometida ayer).
        db.ServiceOrders.Add(ServiceOrder.Create(2, user, "b", "B", promisedAt: DateTime.UtcNow.AddDays(-1)));
        // Cancelada, vencida pero NO cuenta como vencida (estado cerrado).
        var cancelada = ServiceOrder.Create(3, user, "c", "C", promisedAt: DateTime.UtcNow.AddDays(-1));
        cancelada.ChangeStatus(ServiceOrderStatus.Cancelado, user, "no vino");
        db.ServiceOrders.Add(cancelada);
        await db.SaveChangesAsync();

        var handler = new GetServiceOrdersSummaryQueryHandler(db, new FakeCurrentUserContext());
        var summary = await handler.Handle(new GetServiceOrdersSummaryQuery(), CancellationToken.None);

        Assert.Equal(1, summary.Overdue);
        Assert.Equal(2, summary.OpenTotal); // dos Recibido, la cancelada no cuenta
        Assert.Equal(2, summary.ByStatus.Single(c => c.Status == "Recibido").Count);
        Assert.Equal(1, summary.ByStatus.Single(c => c.Status == "Cancelado").Count);
        Assert.Equal(0, summary.ByStatus.Single(c => c.Status == "Listo").Count);
    }

    [Fact]
    public async Task Lista_FiltroOverdue_SoloVencidas()
    {
        await using var db = TestDbContextFactory.Create();
        var user = Guid.NewGuid();
        db.ServiceOrders.Add(ServiceOrder.Create(1, user, "a", "A", promisedAt: DateTime.UtcNow.AddDays(2)));
        db.ServiceOrders.Add(ServiceOrder.Create(2, user, "b", "Vencida", promisedAt: DateTime.UtcNow.AddDays(-1)));
        await db.SaveChangesAsync();

        var handler = new GetServiceOrdersQueryHandler(db, new FakeCurrentUserContext());
        var result = await handler.Handle(new GetServiceOrdersQuery(Overdue: true), CancellationToken.None);

        Assert.Equal(1, result.TotalCount);
        Assert.Equal("Vencida", result.Items.Single().CustomerName);
    }

    [Fact]
    public async Task Tecnico_SoloVeSusOrdenes_EnListado()
    {
        await using var db = TestDbContextFactory.Create();
        var tecnicoId = Guid.NewGuid();
        var otroId = Guid.NewGuid();

        var propia = ServiceOrder.Create(1, tecnicoId, "a", "MiCliente");
        propia.AssignTechnician(tecnicoId);
        db.ServiceOrders.Add(propia);

        var ajena = ServiceOrder.Create(2, otroId, "b", "OtroCliente");
        ajena.AssignTechnician(otroId);
        db.ServiceOrders.Add(ajena);
        await db.SaveChangesAsync();

        var user = new FakeCurrentUserContext { UserId = tecnicoId, Role = "Técnico" };
        var handler = new GetServiceOrdersQueryHandler(db, user);
        var result = await handler.Handle(new GetServiceOrdersQuery(), CancellationToken.None);

        Assert.Equal(1, result.TotalCount);
        Assert.Equal("MiCliente", result.Items.Single().CustomerName);
    }

    [Fact]
    public async Task Tecnico_SoloVeSusOrdenes_EnSummary()
    {
        await using var db = TestDbContextFactory.Create();
        var tecnicoId = Guid.NewGuid();
        var otroId = Guid.NewGuid();

        var propia = ServiceOrder.Create(1, tecnicoId, "a", "A");
        propia.AssignTechnician(tecnicoId);
        db.ServiceOrders.Add(propia);

        var ajena = ServiceOrder.Create(2, otroId, "b", "B");
        ajena.AssignTechnician(otroId);
        db.ServiceOrders.Add(ajena);
        await db.SaveChangesAsync();

        var user = new FakeCurrentUserContext { UserId = tecnicoId, Role = "Técnico" };
        var handler = new GetServiceOrdersSummaryQueryHandler(db, user);
        var summary = await handler.Handle(new GetServiceOrdersSummaryQuery(), CancellationToken.None);

        Assert.Equal(1, summary.OpenTotal);
    }

    [Fact]
    public async Task Tecnico_NoAccedeOrdenAjena_EnDetalle()
    {
        await using var db = TestDbContextFactory.Create();
        var tecnicoId = Guid.NewGuid();
        var otroId = Guid.NewGuid();

        var ajena = ServiceOrder.Create(1, otroId, "a", "OtroCliente");
        ajena.AssignTechnician(otroId);
        db.ServiceOrders.Add(ajena);
        await db.SaveChangesAsync();

        var user = new FakeCurrentUserContext { UserId = tecnicoId, Role = "Técnico" };
        var handler = new GetServiceOrderByIdQueryHandler(db, user);

        await Assert.ThrowsAsync<Axon.Domain.Exceptions.DomainException>(
            () => handler.Handle(new GetServiceOrderByIdQuery(ajena.Id), CancellationToken.None));
    }

    [Fact]
    public async Task Admin_VeTodasLasOrdenes()
    {
        await using var db = TestDbContextFactory.Create();
        var tecnicoId = Guid.NewGuid();
        var otroId = Guid.NewGuid();

        var o1 = ServiceOrder.Create(1, tecnicoId, "a", "A");
        o1.AssignTechnician(tecnicoId);
        db.ServiceOrders.Add(o1);

        var o2 = ServiceOrder.Create(2, otroId, "b", "B");
        o2.AssignTechnician(otroId);
        db.ServiceOrders.Add(o2);
        await db.SaveChangesAsync();

        var admin = new FakeCurrentUserContext { Role = "Administrador" };
        var handler = new GetServiceOrdersQueryHandler(db, admin);
        var result = await handler.Handle(new GetServiceOrdersQuery(), CancellationToken.None);

        Assert.Equal(2, result.TotalCount);
    }
}
