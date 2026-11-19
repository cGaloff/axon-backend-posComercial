using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;

namespace Axon.Domain.Tests.Services;

public class ServiceOrderTests
{
    private static ServiceOrder NuevaOrden(bool conEquipo = true)
    {
        return ServiceOrder.Create(
            sequenceNumber: 123,
            createdBy: Guid.NewGuid(),
            reportedProblem: "No enciende",
            customerName: "Juan Pérez",
            customerEmail: "juan@test.com",
            equipmentType: conEquipo ? InspectionTemplates.Celular : null,
            inspectionPoints: conEquipo ? InspectionTemplates.PointsFor(InspectionTemplates.Celular) : null);
    }

    private static ServiceOrderItem Mano(Guid orderId, decimal precio = 40000) =>
        ServiceOrderItem.Create(orderId, ServiceOrderItemType.Labor, null, "Mano de obra", 1, precio);

    [Fact]
    public void Create_ArrancaEnRecibidoConNumeroEHistorial()
    {
        var orden = NuevaOrden();

        Assert.Equal(ServiceOrderStatus.Recibido, orden.Status);
        Assert.Equal("OS-000123", orden.OrderNumber);
        Assert.Single(orden.History);
        Assert.Null(orden.History[0].FromStatus);
        Assert.Equal(ServiceOrderStatus.Recibido, orden.History[0].ToStatus);
        Assert.NotEmpty(orden.InspectionPoints);
    }

    [Fact]
    public void Create_NormalizaLaMarcaAMayusculas()
    {
        var orden = ServiceOrder.Create(1, Guid.NewGuid(), "falla", "Ana", equipmentBrand: "Samsung");

        Assert.Equal("SAMSUNG", orden.EquipmentBrand);
    }

    [Fact]
    public void Create_SinProblema_Lanza()
    {
        Assert.Throws<DomainException>(() =>
            ServiceOrder.Create(1, Guid.NewGuid(), "  ", "Ana"));
    }

    [Fact]
    public void AgregarLineas_AcumulaTotalesConImpuesto()
    {
        var orden = NuevaOrden();

        orden.AddItem(ServiceOrderItem.Create(orden.Id, ServiceOrderItemType.Part, Guid.NewGuid(), "Pantalla", 1, 100000, taxRate: 19));
        orden.AddItem(Mano(orden.Id, 50000));

        Assert.Equal(150000m, orden.Subtotal);
        Assert.Equal(19000m, orden.TaxTotal);
        Assert.Equal(169000m, orden.Total);
    }

    [Fact]
    public void Repuesto_SinProducto_Lanza()
    {
        var orden = NuevaOrden();

        Assert.Throws<DomainException>(() =>
            orden.AddItem(ServiceOrderItem.Create(orden.Id, ServiceOrderItemType.Part, null, "Pantalla", 1, 100000)));
    }

    [Fact]
    public void UpdateItem_RecalculaTotales()
    {
        var orden = NuevaOrden();
        var item = Mano(orden.Id, 40000);
        orden.AddItem(item);

        orden.UpdateItem(item.Id, "Mano de obra ajustada", 2, 30000, 0, showOnReport: false);

        Assert.Equal(60000m, orden.Total);
        Assert.False(orden.Items[0].ShowOnReport);
    }

    [Fact]
    public void Cotizar_SinDiagnostico_Lanza()
    {
        var orden = NuevaOrden();
        orden.AddItem(Mano(orden.Id));
        orden.ChangeStatus(ServiceOrderStatus.EnDiagnostico, Guid.NewGuid());

        Assert.Throws<DomainException>(() =>
            orden.ChangeStatus(ServiceOrderStatus.Cotizado, Guid.NewGuid()));
    }

    [Fact]
    public void Cotizar_SinLineas_Lanza()
    {
        var orden = NuevaOrden();
        orden.ChangeStatus(ServiceOrderStatus.EnDiagnostico, Guid.NewGuid());
        orden.SetDiagnosis("Pantalla rota");

        Assert.Throws<DomainException>(() =>
            orden.ChangeStatus(ServiceOrderStatus.Cotizado, Guid.NewGuid()));
    }

    [Fact]
    public void TransicionInvalida_Lanza()
    {
        var orden = NuevaOrden();

        // Recibido no puede saltar directo a Listo.
        Assert.Throws<DomainException>(() =>
            orden.ChangeStatus(ServiceOrderStatus.Listo, Guid.NewGuid()));
    }

    [Fact]
    public void FlujoFeliz_HastaEntregaGeneraVenta()
    {
        var orden = NuevaOrden();
        var user = Guid.NewGuid();
        orden.AddItem(Mano(orden.Id, 40000));
        orden.ChangeStatus(ServiceOrderStatus.EnDiagnostico, user);
        orden.SetDiagnosis("Cambio de pantalla");
        orden.ChangeStatus(ServiceOrderStatus.Cotizado, user);
        orden.ChangeStatus(ServiceOrderStatus.Aprobado, user);
        orden.ChangeStatus(ServiceOrderStatus.EnReparacion, user);
        orden.ChangeStatus(ServiceOrderStatus.Listo, user);

        var saleId = Guid.NewGuid();
        orden.Deliver(saleId, user);

        Assert.Equal(ServiceOrderStatus.Entregado, orden.Status);
        Assert.Equal(saleId, orden.SaleId);
        Assert.NotNull(orden.DeliveredAt);
        Assert.Equal(ServiceOrderStatus.Cerrado, orden.AllowedNextStatuses().Single());
    }

    [Fact]
    public void Entregar_PorChangeStatus_Lanza()
    {
        var orden = NuevaOrden();
        orden.AddItem(Mano(orden.Id));

        Assert.Throws<DomainException>(() =>
            orden.ChangeStatus(ServiceOrderStatus.Entregado, Guid.NewGuid()));
    }

    [Fact]
    public void Entregar_DesdeEstadoInvalido_Lanza()
    {
        var orden = NuevaOrden();
        orden.AddItem(Mano(orden.Id));

        Assert.Throws<DomainException>(() =>
            orden.Deliver(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void Rechazar_SinMotivo_Lanza()
    {
        var orden = NuevaOrden();
        var user = Guid.NewGuid();
        orden.AddItem(Mano(orden.Id));
        orden.ChangeStatus(ServiceOrderStatus.EnDiagnostico, user);
        orden.SetDiagnosis("Diag");
        orden.ChangeStatus(ServiceOrderStatus.Cotizado, user);

        Assert.Throws<DomainException>(() =>
            orden.ChangeStatus(ServiceOrderStatus.Rechazado, user));
    }

    [Fact]
    public void Cancelar_GuardaMotivoYRegistraHistorial()
    {
        var orden = NuevaOrden();
        var user = Guid.NewGuid();

        orden.ChangeStatus(ServiceOrderStatus.Cancelado, user, "Cliente no volvió");

        Assert.Equal(ServiceOrderStatus.Cancelado, orden.Status);
        Assert.Equal("Cliente no volvió", orden.CancelReason);
        Assert.Equal(ServiceOrderStatus.Cancelado, orden.History[^1].ToStatus);
    }

    [Fact]
    public void OrdenEntregada_NoSePuedeModificar()
    {
        var orden = NuevaOrden();
        var user = Guid.NewGuid();
        orden.AddItem(Mano(orden.Id));
        orden.ChangeStatus(ServiceOrderStatus.EnDiagnostico, user);
        orden.SetDiagnosis("Diag");
        orden.ChangeStatus(ServiceOrderStatus.Cotizado, user);
        orden.ChangeStatus(ServiceOrderStatus.Aprobado, user);
        orden.ChangeStatus(ServiceOrderStatus.EnReparacion, user);
        orden.ChangeStatus(ServiceOrderStatus.Listo, user);
        orden.Deliver(Guid.NewGuid(), user);

        Assert.Throws<DomainException>(() => orden.AddItem(Mano(orden.Id)));
    }

    [Fact]
    public void Inspeccion_RegistraIngresoYEntrega()
    {
        var orden = NuevaOrden();

        orden.RecordInspectionIngreso("pantalla", InspectionResult.ConFalla, "Manchas");
        orden.RecordInspectionEntrega("pantalla", InspectionResult.Correcto, null);

        var punto = orden.InspectionPoints.Single(p => p.Key == "pantalla");
        Assert.Equal(InspectionResult.ConFalla, punto.IngresoResult);
        Assert.Equal("Manchas", punto.IngresoObservation);
        Assert.Equal(InspectionResult.Correcto, punto.EntregaResult);
    }

    [Fact]
    public void UpdateDetails_CorrigeDatosYNormalizaMarca()
    {
        var orden = NuevaOrden();

        orden.UpdateDetails("Juan Pérez", "nuevo@test.com", "3001112222",
            "celular", "samsung", "A54", "IMEI123", "Cargador", "1234",
            null, "Nota", DateTime.UtcNow.AddDays(3));

        Assert.Equal("nuevo@test.com", orden.CustomerEmail);
        Assert.Equal("SAMSUNG", orden.EquipmentBrand);
        Assert.Equal("IMEI123", orden.EquipmentSerial);
        Assert.NotNull(orden.PromisedAt);
    }

    [Fact]
    public void UpdateDetails_OrdenEntregada_Lanza()
    {
        var orden = NuevaOrden();
        var user = Guid.NewGuid();
        orden.AddItem(Mano(orden.Id));
        orden.ChangeStatus(ServiceOrderStatus.EnDiagnostico, user);
        orden.SetDiagnosis("d");
        orden.ChangeStatus(ServiceOrderStatus.Cotizado, user);
        orden.ChangeStatus(ServiceOrderStatus.Aprobado, user);
        orden.ChangeStatus(ServiceOrderStatus.EnReparacion, user);
        orden.ChangeStatus(ServiceOrderStatus.Listo, user);
        orden.Deliver(Guid.NewGuid(), user);

        Assert.Throws<DomainException>(() => orden.UpdateDetails(
            "Juan", null, null, null, null, null, null, null, null, null, null, null));
    }

    [Fact]
    public void Inspeccion_PuntoInexistente_Lanza()
    {
        var orden = NuevaOrden();

        Assert.Throws<DomainException>(() =>
            orden.RecordInspectionIngreso("no-existe", InspectionResult.Correcto, null));
    }
}
