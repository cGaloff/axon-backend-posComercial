using Axon.Application.Services.Orders.Commands;
using Axon.Application.Services.Orders.Queries;
using Axon.Application.Tests.TestSupport;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;

namespace Axon.Application.Tests.Services;

public class ServiceOrderHandlersTests
{
    private static CreateServiceOrderCommandHandler CreateHandler(
        Infrastructure.Persistence.TenantDbContext db, out FakeCurrentUserContext user)
    {
        user = new FakeCurrentUserContext();
        return new CreateServiceOrderCommandHandler(db, new FakeUnitOfWork(db), user);
    }

    [Fact]
    public async Task Create_ConClienteSuelto_PrecargaLaFichaDelTipo()
    {
        await using var db = TestDbContextFactory.Create();
        var handler = CreateHandler(db, out var user);

        var id = await handler.Handle(new CreateServiceOrderCommand(
            CustomerId: null, CustomerName: "Juan Pérez", CustomerEmail: "juan@test.com", CustomerPhone: null,
            CustomerDocumentNumber: null, ReportedProblem: "No enciende",
            Equipment: new ServiceOrderEquipmentInput("celular", "Samsung", "A54", null, null, "1234"),
            ServiceAddress: null, Notes: null, PromisedAt: null, AssignedUserId: null),
            CancellationToken.None);

        var order = Assert.Single(db.ServiceOrders);
        Assert.Equal(id, order.Id);
        Assert.Equal("OS-000001", order.OrderNumber);
        Assert.Equal("Juan Pérez", order.CustomerName);
        Assert.Equal(user.UserId, order.CreatedBy);
        Assert.Equal("SAMSUNG", order.EquipmentBrand);
        Assert.NotEmpty(order.InspectionPoints); // plantilla de celular
    }

    [Fact]
    public async Task Create_ConClienteDelDirectorio_CongelaSuContacto()
    {
        await using var db = TestDbContextFactory.Create();
        var cliente = ServiceCustomer.Create("María López", "123", "maria@test.com", "3001112222");
        db.ServiceCustomers.Add(cliente);
        await db.SaveChangesAsync();

        var handler = CreateHandler(db, out _);

        await handler.Handle(new CreateServiceOrderCommand(
            CustomerId: cliente.Id, CustomerName: null, CustomerEmail: null, CustomerPhone: null,
            CustomerDocumentNumber: null, ReportedProblem: "Pantalla rota", Equipment: null,
            ServiceAddress: null, Notes: null, PromisedAt: null, AssignedUserId: null),
            CancellationToken.None);

        var order = Assert.Single(db.ServiceOrders);
        Assert.Equal(cliente.Id, order.CustomerId);
        Assert.Equal("María López", order.CustomerName);
        Assert.Equal("maria@test.com", order.CustomerEmail);
    }

    [Fact]
    public async Task Create_ClienteInexistente_Lanza()
    {
        await using var db = TestDbContextFactory.Create();
        var handler = CreateHandler(db, out _);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(new CreateServiceOrderCommand(
            CustomerId: Guid.NewGuid(), CustomerName: null, CustomerEmail: null, CustomerPhone: null,
            CustomerDocumentNumber: null, ReportedProblem: "X", Equipment: null, ServiceAddress: null, Notes: null,
            PromisedAt: null, AssignedUserId: null), CancellationToken.None));
    }

    [Fact]
    public async Task List_FiltraPorEstadoYPagina()
    {
        await using var db = TestDbContextFactory.Create();
        var recibida = ServiceOrder.Create(1, Guid.NewGuid(), "a", "Cliente A");
        var cancelada = ServiceOrder.Create(2, Guid.NewGuid(), "b", "Cliente B");
        cancelada.ChangeStatus(ServiceOrderStatus.Cancelado, Guid.NewGuid(), "no vino");
        db.ServiceOrders.AddRange(recibida, cancelada);
        await db.SaveChangesAsync();

        var handler = new GetServiceOrdersQueryHandler(db, new FakeCurrentUserContext());
        var result = await handler.Handle(
            new GetServiceOrdersQuery(Status: ServiceOrderStatus.Recibido), CancellationToken.None);

        Assert.Equal(1, result.TotalCount);
        Assert.Equal("Cliente A", result.Items.Single().CustomerName);
    }

    [Fact]
    public async Task Detail_TraeLineasFichaYTransiciones()
    {
        await using var db = TestDbContextFactory.Create();
        var order = ServiceOrder.Create(1, Guid.NewGuid(), "No enciende", "Juan",
            equipmentType: InspectionTemplates.Celular,
            inspectionPoints: InspectionTemplates.PointsFor(InspectionTemplates.Celular));
        order.AddItem(ServiceOrderItem.Create(order.Id, ServiceOrderItemType.Labor, null, "Diagnóstico", 1, 20000));
        db.ServiceOrders.Add(order);
        await db.SaveChangesAsync();

        var handler = new GetServiceOrderByIdQueryHandler(db, new FakeCurrentUserContext());
        var dto = await handler.Handle(new GetServiceOrderByIdQuery(order.Id), CancellationToken.None);

        Assert.Equal("Recibido", dto.Status);
        Assert.Single(dto.Items);
        Assert.NotEmpty(dto.Inspection);
        Assert.Contains("EnDiagnostico", dto.AllowedTransitions);
        Assert.Contains("Cancelado", dto.AllowedTransitions);
    }

    [Fact]
    public async Task Statuses_DevuelveElCatalogoDeTransiciones()
    {
        var handler = new GetServiceOrderStatusesQueryHandler();

        var catalog = await handler.Handle(new GetServiceOrderStatusesQuery(), CancellationToken.None);

        var cotizado = catalog.Single(c => c.Status == "Cotizado");
        Assert.Contains("Aprobado", cotizado.AllowedTransitions);
        Assert.Contains("Rechazado", cotizado.AllowedTransitions);
    }

    [Fact]
    public async Task InspectionTemplates_DevuelveLasCincoPlantillas()
    {
        var handler = new GetInspectionTemplatesQueryHandler();

        var templates = await handler.Handle(new GetInspectionTemplatesQuery(), CancellationToken.None);

        Assert.Equal(5, templates.Count);
        var tv = templates.Single(t => t.Type == "tv");
        Assert.Contains(tv.Points, p => p.Key == "hdmi1");
    }
}
