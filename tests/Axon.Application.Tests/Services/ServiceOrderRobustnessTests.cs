using Axon.Application.Services.Orders.Queries;
using Axon.Application.Tests.TestSupport;
using Axon.Domain.Entities;
using Axon.Domain.Entities.Services;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Tests.Services;

public class ServiceOrderRobustnessTests
{
    [Fact]
    public async Task EdicionConcurrente_LaSegundaFalla()
    {
        using var db = new SqliteTestDatabase();

        Guid orderId;
        await using (var ctx = db.NewContext())
        {
            var order = ServiceOrder.Create(1, Guid.NewGuid(), "falla", "Juan");
            ctx.ServiceOrders.Add(order);
            await ctx.SaveChangesAsync();
            orderId = order.Id;
        }

        // Dos contextos cargan la MISMA versión de la orden.
        await using var ctxA = db.NewContext();
        await using var ctxB = db.NewContext();
        var a = await ctxA.ServiceOrders.FirstAsync(o => o.Id == orderId);
        var b = await ctxB.ServiceOrders.FirstAsync(o => o.Id == orderId);

        a.SetDiagnosis("Diagnóstico A");
        await ctxA.SaveChangesAsync();

        b.SetDiagnosis("Diagnóstico B");
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ctxB.SaveChangesAsync());
    }

    [Fact]
    public async Task Technicians_SoloUsuariosActivosConRolTecnico()
    {
        await using var db = TestDbContextFactory.Create();
        var tecnicoRole = Role.Create("Técnico", "", isSystem: true);
        var cajeroRole = Role.Create("Cajero", "", isSystem: true);
        db.Roles.AddRange(tecnicoRole, cajeroRole);
        await db.SaveChangesAsync();

        db.Users.Add(User.Create("Ana Técnica", "ana@test.com", "hash", tecnicoRole.Id));
        db.Users.Add(User.Create("Carlos Cajero", "carlos@test.com", "hash", cajeroRole.Id));
        await db.SaveChangesAsync();

        var handler = new GetAssignableTechniciansQueryHandler(db);
        var result = await handler.Handle(new GetAssignableTechniciansQuery(), CancellationToken.None);

        Assert.Single(result);
        Assert.Equal("Ana Técnica", result[0].FullName);
    }
}
