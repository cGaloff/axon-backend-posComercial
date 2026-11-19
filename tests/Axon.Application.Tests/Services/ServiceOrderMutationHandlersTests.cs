using Axon.Application.Services.Orders.Commands;
using Axon.Application.Tests.TestSupport;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Tests.Services;

// Usan SQLite en memoria (relacional): cargar-mutar-guardar un agregado con hijos
// no es soportado por el proveedor EF InMemory. Un contexto por operación.
public class ServiceOrderMutationHandlersTests
{
    private static async Task<Guid> SeedOrderAsync(SqliteTestDatabase db)
    {
        await using var ctx = db.NewContext();
        var order = ServiceOrder.Create(1, Guid.NewGuid(), "No enciende", "Juan",
            equipmentType: InspectionTemplates.Celular,
            inspectionPoints: InspectionTemplates.PointsFor(InspectionTemplates.Celular));
        ctx.ServiceOrders.Add(order);
        await ctx.SaveChangesAsync();
        return order.Id;
    }

    private static async Task<ServiceOrder> ReloadAsync(SqliteTestDatabase db, Guid orderId)
    {
        await using var ctx = db.NewContext();
        return await ctx.ServiceOrders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.InspectionPoints)
            .FirstAsync(o => o.Id == orderId);
    }

    [Fact]
    public async Task UpdateOrder_CorrigeCabecera()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedOrderAsync(db);

        await using (var ctx = db.NewContext())
        {
            var handler = new UpdateServiceOrderCommandHandler(ctx, new FakeUnitOfWork(ctx));
            await handler.Handle(new UpdateServiceOrderCommand(
                orderId, "Juan Corregido", "corr@test.com", "3009998888",
                new ServiceOrderEquipmentInput("celular", "lg", "K40", "SN9", null, null),
                null, "Nota nueva", DateTime.UtcNow.AddDays(5)), CancellationToken.None);
        }

        var reloaded = await ReloadAsync(db, orderId);
        Assert.Equal("Juan Corregido", reloaded.CustomerName);
        Assert.Equal("LG", reloaded.EquipmentBrand);
        Assert.NotNull(reloaded.PromisedAt);
    }

    [Fact]
    public async Task SetDiagnosis_GuardaElDiagnostico()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedOrderAsync(db);

        await using (var ctx = db.NewContext())
        {
            var handler = new SetServiceOrderDiagnosisCommandHandler(ctx, new FakeUnitOfWork(ctx));
            await handler.Handle(new SetServiceOrderDiagnosisCommand(orderId, "Pantalla dañada"), CancellationToken.None);
        }

        var reloaded = await ReloadAsync(db, orderId);
        Assert.Equal("Pantalla dañada", reloaded.Diagnosis);
    }

    [Fact]
    public async Task Assign_UsuarioInexistente_Lanza()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedOrderAsync(db);

        await using var ctx = db.NewContext();
        var handler = new AssignServiceOrderTechnicianCommandHandler(ctx, new FakeUnitOfWork(ctx));

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new AssignServiceOrderTechnicianCommand(orderId, Guid.NewGuid()), CancellationToken.None));
    }

    [Fact]
    public async Task AddItem_ManoDeObra_RecalculaTotal()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedOrderAsync(db);

        await using (var ctx = db.NewContext())
        {
            var handler = new AddServiceOrderItemCommandHandler(ctx, new FakeUnitOfWork(ctx));
            await handler.Handle(new AddServiceOrderItemCommand(
                orderId, ServiceOrderItemType.Labor, null, "Diagnóstico", 1, 20000, 0, true), CancellationToken.None);
        }

        var reloaded = await ReloadAsync(db, orderId);
        Assert.Equal(20000m, reloaded.Total);
        Assert.Single(reloaded.Items);
    }

    [Fact]
    public async Task AddItem_RepuestoSinProductoExistente_Lanza()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedOrderAsync(db);

        await using var ctx = db.NewContext();
        var handler = new AddServiceOrderItemCommandHandler(ctx, new FakeUnitOfWork(ctx));

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(new AddServiceOrderItemCommand(
            orderId, ServiceOrderItemType.Part, Guid.NewGuid(), "Pantalla", 1, 100000, 19, true),
            CancellationToken.None));
    }

    [Fact]
    public async Task UpdateItem_EditaYRecalcula()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedOrderAsync(db);
        Guid itemId;

        await using (var ctx = db.NewContext())
        {
            var add = new AddServiceOrderItemCommandHandler(ctx, new FakeUnitOfWork(ctx));
            itemId = await add.Handle(new AddServiceOrderItemCommand(
                orderId, ServiceOrderItemType.Labor, null, "Mano de obra", 1, 40000, 0, true), CancellationToken.None);
        }

        await using (var ctx = db.NewContext())
        {
            var update = new UpdateServiceOrderItemCommandHandler(ctx, new FakeUnitOfWork(ctx));
            await update.Handle(new UpdateServiceOrderItemCommand(
                orderId, itemId, "Mano de obra ajustada", 2, 30000, 0, false), CancellationToken.None);
        }

        var reloaded = await ReloadAsync(db, orderId);
        Assert.Equal(60000m, reloaded.Total);
        Assert.False(reloaded.Items[0].ShowOnReport);
    }

    [Fact]
    public async Task RemoveItem_QuitaYRecalcula()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedOrderAsync(db);
        Guid itemId;

        await using (var ctx = db.NewContext())
        {
            var add = new AddServiceOrderItemCommandHandler(ctx, new FakeUnitOfWork(ctx));
            itemId = await add.Handle(new AddServiceOrderItemCommand(
                orderId, ServiceOrderItemType.Labor, null, "Mano de obra", 1, 40000, 0, true), CancellationToken.None);
        }

        await using (var ctx = db.NewContext())
        {
            var remove = new RemoveServiceOrderItemCommandHandler(ctx, new FakeUnitOfWork(ctx));
            await remove.Handle(new RemoveServiceOrderItemCommand(orderId, itemId), CancellationToken.None);
        }

        var reloaded = await ReloadAsync(db, orderId);
        Assert.Empty(reloaded.Items);
        Assert.Equal(0m, reloaded.Total);
    }

    [Fact]
    public async Task AddInspectionPoint_AgregaPuntoYDevuelveClaveUnica()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedOrderAsync(db); // ya trae ficha de celular

        string key1, key2;
        await using (var ctx = db.NewContext())
        {
            var handler = new AddServiceOrderInspectionPointCommandHandler(ctx, new FakeUnitOfWork(ctx));
            key1 = await handler.Handle(new AddServiceOrderInspectionPointCommand(orderId, "Botón lateral"), CancellationToken.None);
            key2 = await handler.Handle(new AddServiceOrderInspectionPointCommand(orderId, "Botón lateral"), CancellationToken.None);
        }

        Assert.Equal("boton_lateral", key1);
        Assert.Equal("boton_lateral_2", key2); // clave única
        var reloaded = await ReloadAsync(db, orderId);
        Assert.Contains(reloaded.InspectionPoints, p => p.Key == "boton_lateral" && p.Label == "Botón lateral");
    }

    [Fact]
    public async Task RecordInspection_Ingreso_RegistraResultados()
    {
        using var db = new SqliteTestDatabase();
        var orderId = await SeedOrderAsync(db);

        await using (var ctx = db.NewContext())
        {
            var handler = new RecordServiceOrderInspectionCommandHandler(ctx, new FakeUnitOfWork(ctx));
            await handler.Handle(new RecordServiceOrderInspectionCommand(
                orderId, "ingreso",
                new List<InspectionPointInput> { new("pantalla", InspectionResult.ConFalla, "Manchas") }),
                CancellationToken.None);
        }

        var reloaded = await ReloadAsync(db, orderId);
        var punto = reloaded.InspectionPoints.Single(p => p.Key == "pantalla");
        Assert.Equal(InspectionResult.ConFalla, punto.IngresoResult);
        Assert.Equal("Manchas", punto.IngresoObservation);
    }
}
