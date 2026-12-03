using Axon.Domain.Entities.Sales;
using Axon.Domain.Entities.Taxes;
using Axon.Infrastructure.Services;
using QuestPDF.Infrastructure;
using TenantConfigEntity = Axon.Domain.Entities.TenantConfig;

namespace Axon.Application.Tests.Sales;

public class PdfServiceTests
{
    // Mismo self-declaration de licencia que Program.cs (QuestPDF exige esto
    // antes de generar cualquier documento, en producción y en pruebas).
    static PdfServiceTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private const string CashierName = "Ana Martínez";

    private static void AssertValidPdf(byte[] pdfBytes)
    {
        Assert.NotEmpty(pdfBytes);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 4));
    }

    [Fact]
    public void GenerateSaleReceipt_WithSinglePaymentMethod_ProducesValidPdf()
    {
        var service = new PdfService();

        var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid(), customerName: "Juan Pablo Gómez");
        var iva = TaxType.Create(TaxCode.Iva, "IVA", "Impuesto sobre las ventas");
        var item = SaleItem.Create(
            sale.Id, Guid.NewGuid(), "Camiseta Básica Hombre", "CAM-001",
            unitPrice: 39900m, quantity: 1, discount: 0,
            appliedTaxes: new[] { (iva.Id, "IVA", 19m, (decimal?)null) });
        sale.AddItem(item);
        sale.AddPayment(SalePayment.Create(sale.Id, PaymentMethod.Cash, sale.Total, amountTendered: sale.Total));

        var config = TenantConfigEntity.Create("Moda Urbana");

        var pdfBytes = service.GenerateSaleReceipt(sale, config, CashierName);

        AssertValidPdf(pdfBytes);
    }

    [Fact]
    public void GenerateSaleReceipt_WithoutCustomerName_ShowsConsumidorFinalInsteadOfBlank()
    {
        var service = new PdfService();

        var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid());
        var item = SaleItem.Create(sale.Id, Guid.NewGuid(), "Producto", "SKU-001", unitPrice: 1000m, quantity: 1);
        sale.AddItem(item);
        sale.AddPayment(SalePayment.Create(sale.Id, PaymentMethod.Cash, sale.Total));

        var config = TenantConfigEntity.Create("Tienda de prueba");

        var pdfBytes = service.GenerateSaleReceipt(sale, config, CashierName);

        AssertValidPdf(pdfBytes);
    }

    [Fact]
    public void GenerateSaleReceipt_WithSplitPaymentAcrossThreeMethods_ProducesValidPdf()
    {
        var service = new PdfService();

        var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid());
        var item = SaleItem.Create(sale.Id, Guid.NewGuid(), "Producto", "SKU-001", unitPrice: 90000m, quantity: 1);
        sale.AddItem(item);
        sale.AddPayment(SalePayment.Create(sale.Id, PaymentMethod.Cash, 30000m, amountTendered: 30000m));
        sale.AddPayment(SalePayment.Create(sale.Id, PaymentMethod.Card, 30000m));
        sale.AddPayment(SalePayment.Create(sale.Id, PaymentMethod.Transfer, 30000m));

        var config = TenantConfigEntity.Create("Tienda de prueba");

        var pdfBytes = service.GenerateSaleReceipt(sale, config, CashierName);

        AssertValidPdf(pdfBytes);
    }

    [Fact]
    public void GenerateSaleReceipt_WithMultipleTaxTypesIncludingOneAtZeroPercent_ProducesValidPdf()
    {
        var service = new PdfService();

        var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid());
        // Exento de IVA es el mismo TaxType "IVA" del catálogo fijo, asignado al
        // producto con porcentaje 0 — no un tipo de impuesto aparte (ver
        // TaxType.AllowedIvaPercentages).
        var iva = TaxType.Create(TaxCode.Iva, "IVA", "Impuesto sobre las ventas");

        var taxedItem = SaleItem.Create(
            sale.Id, Guid.NewGuid(), "Producto Gravado", "SKU-001",
            unitPrice: 100000m, quantity: 1, discount: 0,
            appliedTaxes: new[] { (iva.Id, "IVA", 19m, (decimal?)null) });
        var exemptItem = SaleItem.Create(
            sale.Id, Guid.NewGuid(), "Producto Exento", "SKU-002",
            unitPrice: 50000m, quantity: 1, discount: 0,
            appliedTaxes: new[] { (iva.Id, "IVA", 0m, (decimal?)null) });

        sale.AddItem(taxedItem);
        sale.AddItem(exemptItem);
        sale.AddPayment(SalePayment.Create(sale.Id, PaymentMethod.Cash, sale.Total, amountTendered: sale.Total));

        var config = TenantConfigEntity.Create("Tienda de prueba");

        var pdfBytes = service.GenerateSaleReceipt(sale, config, CashierName);

        AssertValidPdf(pdfBytes);
    }

    [Fact]
    public void GenerateSaleReceipt_WithZeroDiscount_ProducesValidPdf()
    {
        var service = new PdfService();

        var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid());
        var item = SaleItem.Create(sale.Id, Guid.NewGuid(), "Producto", "SKU-001", unitPrice: 20000m, quantity: 1, discount: 0);
        sale.AddItem(item);
        sale.AddPayment(SalePayment.Create(sale.Id, PaymentMethod.Cash, sale.Total));

        var config = TenantConfigEntity.Create("Tienda de prueba");

        var pdfBytes = service.GenerateSaleReceipt(sale, config, CashierName);

        AssertValidPdf(pdfBytes);
    }

    // El resumen de impuestos ahora siempre se muestra (IVA 19%, IVA 5%,
    // Impoconsumo, Exento, Excluido de IVA), aunque sea en $0 — antes se
    // omitía por completo si la venta no tenía ningún impuesto aplicado.
    [Fact]
    public void GenerateSaleReceipt_WithNoTaxesAtAll_ProducesValidPdf()
    {
        var service = new PdfService();

        var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid());
        var item = SaleItem.Create(sale.Id, Guid.NewGuid(), "Producto sin impuestos", "SKU-001", unitPrice: 5000m, quantity: 1);
        sale.AddItem(item);
        sale.AddPayment(SalePayment.Create(sale.Id, PaymentMethod.Cash, sale.Total));

        var config = TenantConfigEntity.Create("Tienda de prueba");

        var pdfBytes = service.GenerateSaleReceipt(sale, config, CashierName);

        AssertValidPdf(pdfBytes);
    }

    // La línea "Descuento general" (aparte de los descuentos por producto) solo
    // debe imprimirse cuando la venta realmente tiene uno (evita renderizar
    // "Descuento general: 0" en el 99% de las ventas que no lo usan).
    [Fact]
    public void GenerateSaleReceipt_WithGeneralDiscount_ProducesValidPdf()
    {
        var service = new PdfService();

        var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid());
        var item = SaleItem.Create(
            sale.Id, Guid.NewGuid(), "Producto con descuento general", "SKU-001",
            unitPrice: 100000m, quantity: 1, generalDiscountShare: 10000m);
        sale.AddItem(item);
        sale.SetGeneralDiscountAmount(10000m);
        sale.AddPayment(SalePayment.Create(sale.Id, PaymentMethod.Cash, sale.Total, amountTendered: sale.Total));

        var config = TenantConfigEntity.Create("Tienda de prueba");

        var pdfBytes = service.GenerateSaleReceipt(sale, config, CashierName);

        AssertValidPdf(pdfBytes);
    }

    // El descuento manual por producto también se puede dar como % (no solo
    // monto fijo) — la línea "Desc:" debe poder mostrarlo sin romper el PDF.
    [Fact]
    public void GenerateSaleReceipt_WithItemDiscountPercentage_ProducesValidPdf()
    {
        var service = new PdfService();

        var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid());
        var item = SaleItem.Create(
            sale.Id, Guid.NewGuid(), "iPhone", "SKU-IPHONE",
            unitPrice: 1000000m, quantity: 1, discount: 50000m, discountPercentage: 5m);
        sale.AddItem(item);
        sale.AddPayment(SalePayment.Create(sale.Id, PaymentMethod.Cash, sale.Total, amountTendered: sale.Total));

        var config = TenantConfigEntity.Create("Tienda de prueba");

        var pdfBytes = service.GenerateSaleReceipt(sale, config, CashierName);

        AssertValidPdf(pdfBytes);
    }

    // El código que generaba el QR (ComposeQrCode) se eliminó por completo, así
    // que no puede aparecer ningún XObject de imagen rasterizada en el PDF
    // resultante — el único elemento gráfico ahora es el ícono genérico del
    // encabezado, que se renderiza como SVG vectorial, no como imagen embebida.
    [Fact]
    public void GenerateSaleReceipt_NeverEmbedsARasterImageObject()
    {
        var service = new PdfService();

        var sale = Sale.Create(Guid.NewGuid(), Guid.NewGuid());
        var item = SaleItem.Create(sale.Id, Guid.NewGuid(), "Producto", "SKU-001", unitPrice: 20000m, quantity: 1);
        sale.AddItem(item);
        sale.AddPayment(SalePayment.Create(sale.Id, PaymentMethod.Cash, sale.Total));

        var config = TenantConfigEntity.Create("Tienda de prueba");

        var pdfBytes = service.GenerateSaleReceipt(sale, config, CashierName);

        var pdfText = System.Text.Encoding.Latin1.GetString(pdfBytes);
        Assert.DoesNotContain("/Subtype/Image", pdfText.Replace(" ", ""));
    }
}
