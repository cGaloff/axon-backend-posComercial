using Axon.Application.Services.Customers.Commands;
using Axon.Application.Services.Customers.Queries;
using Axon.Application.Tests.TestSupport;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;

namespace Axon.Application.Tests.Services;

public class ServiceCustomerHandlersTests
{
    [Fact]
    public async Task Create_PersisteYDevuelveId()
    {
        await using var db = TestDbContextFactory.Create();
        var handler = new CreateServiceCustomerCommandHandler(db, new FakeUnitOfWork(db));

        var id = await handler.Handle(
            new CreateServiceCustomerCommand("Juan Pérez", null, "123", "juan@test.com", "3000000000"),
            CancellationToken.None);

        var saved = Assert.Single(db.ServiceCustomers);
        Assert.Equal(id, saved.Id);
        Assert.Equal("Juan Pérez", saved.Name);
        Assert.True(saved.IsActive);
    }

    [Fact]
    public async Task Update_CambiaContacto()
    {
        await using var db = TestDbContextFactory.Create();
        var cliente = ServiceCustomer.Create("Ana", null, null, null);
        db.ServiceCustomers.Add(cliente);
        await db.SaveChangesAsync();

        var handler = new UpdateServiceCustomerCommandHandler(db, new FakeUnitOfWork(db));
        await handler.Handle(
            new UpdateServiceCustomerCommand(cliente.Id, "Ana María", null, "999", "ana@test.com", "3011111111"),
            CancellationToken.None);

        Assert.Equal("Ana María", cliente.Name);
        Assert.Equal("ana@test.com", cliente.Email);
    }

    [Fact]
    public async Task Update_ClienteInexistente_Lanza()
    {
        await using var db = TestDbContextFactory.Create();
        var handler = new UpdateServiceCustomerCommandHandler(db, new FakeUnitOfWork(db));

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new UpdateServiceCustomerCommand(Guid.NewGuid(), "X", null, null, null, null),
            CancellationToken.None));
    }

    [Fact]
    public async Task GetById_IncluyeSusOrdenes()
    {
        await using var db = TestDbContextFactory.Create();
        var cliente = ServiceCustomer.Create("Juan", null, null, null);
        db.ServiceCustomers.Add(cliente);

        var orden = ServiceOrder.Create(1, Guid.NewGuid(), "No enciende", "Juan", customerId: cliente.Id);
        db.ServiceOrders.Add(orden);
        await db.SaveChangesAsync();

        var handler = new GetServiceCustomerByIdQueryHandler(db);
        var result = await handler.Handle(new GetServiceCustomerByIdQuery(cliente.Id), CancellationToken.None);

        Assert.Equal("Juan", result.Name);
        var resumen = Assert.Single(result.Orders);
        Assert.Equal("OS-000001", resumen.OrderNumber);
        Assert.Equal("Recibido", resumen.Status);
    }

    [Fact]
    public async Task List_ExcluyeInactivosSalvoQueSePidan()
    {
        await using var db = TestDbContextFactory.Create();
        db.ServiceCustomers.Add(ServiceCustomer.Create("Juan Pérez", null, null, null));
        var inactivo = ServiceCustomer.Create("María López", null, null, null);
        inactivo.Deactivate();
        db.ServiceCustomers.Add(inactivo);
        await db.SaveChangesAsync();

        var handler = new GetServiceCustomersQueryHandler(db);

        var activos = await handler.Handle(new GetServiceCustomersQuery(), CancellationToken.None);
        Assert.Single(activos.Items);
        Assert.Equal("Juan Pérez", activos.Items.First().Name);

        var todos = await handler.Handle(new GetServiceCustomersQuery(IncludeInactive: true), CancellationToken.None);
        Assert.Equal(2, todos.TotalCount);
    }
}
