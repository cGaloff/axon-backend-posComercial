using Axon.Application.TenantConfig.Commands;
using Axon.Application.Tests.TestSupport;
using Axon.Domain.Exceptions;
using TenantConfigEntity = Axon.Domain.Entities.TenantConfig;

namespace Axon.Application.Tests.Services;

public class ToggleServicesModuleTests
{
    [Fact]
    public async Task Toggle_EnciendeElModulo()
    {
        var config = TenantConfigEntity.Create("Mi Taller");
        Assert.False(config.ServicesEnabled);

        var repo = new FakeTenantConfigRepository(config);
        await using var db = TestDbContextFactory.Create();
        var handler = new ToggleServicesModuleCommandHandler(repo, new FakeUnitOfWork(db));

        await handler.Handle(new ToggleServicesModuleCommand(true), CancellationToken.None);

        Assert.True(config.ServicesEnabled);
    }

    [Fact]
    public async Task Toggle_Apaga_Y_Enciende()
    {
        var config = TenantConfigEntity.Create("Mi Taller");
        config.SetServicesEnabled(true);

        var repo = new FakeTenantConfigRepository(config);
        await using var db = TestDbContextFactory.Create();
        var handler = new ToggleServicesModuleCommandHandler(repo, new FakeUnitOfWork(db));

        await handler.Handle(new ToggleServicesModuleCommand(false), CancellationToken.None);

        Assert.False(config.ServicesEnabled);
    }

    [Fact]
    public async Task Toggle_SinConfig_Lanza()
    {
        var repo = new FakeTenantConfigRepository(config: null);
        await using var db = TestDbContextFactory.Create();
        var handler = new ToggleServicesModuleCommandHandler(repo, new FakeUnitOfWork(db));

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new ToggleServicesModuleCommand(true), CancellationToken.None));
    }
}
