using Axon.API.Common;
using Axon.API.DTOs.Services;
using Axon.API.Filters;
using Axon.Application.Common.Models;
using Axon.Application.Services.Orders.Commands;
using Axon.Application.Services.Orders.Queries;
using Axon.Domain.Entities.Services;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Axon.API.Controllers;

[ApiController]
[Route("api/service-orders")]
[Authorize]
[RequireServicesModule]
public class ServiceOrdersController : ControllerBase
{
    private readonly IMediator _mediator;

    public ServiceOrdersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [RequirePermission("services:read")]
    public async Task<IActionResult> GetOrders(
        [FromQuery] string? status,
        [FromQuery] Guid? assignedUserId,
        [FromQuery] Guid? customerId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? q,
        [FromQuery] bool overdue = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        ServiceOrderStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ServiceOrderStatus>(status, ignoreCase: true, out var s))
        {
            parsedStatus = s;
        }

        var result = await _mediator.Send(new GetServiceOrdersQuery(
            parsedStatus, assignedUserId, customerId, from, to, q, overdue, page, pageSize));

        return Ok(ApiResponse<PagedResult<ServiceOrderListItemDto>>.Ok(result));
    }

    [HttpGet("summary")]
    [RequirePermission("services:read")]
    public async Task<IActionResult> GetSummary()
    {
        var result = await _mediator.Send(new GetServiceOrdersSummaryQuery());

        return Ok(ApiResponse<ServiceOrdersSummaryDto>.Ok(result));
    }

    [HttpGet("statuses")]
    [RequirePermission("services:read")]
    public async Task<IActionResult> GetStatuses()
    {
        var result = await _mediator.Send(new GetServiceOrderStatusesQuery());

        return Ok(ApiResponse<List<ServiceOrderStatusCatalogDto>>.Ok(result));
    }

    [HttpGet("inspection-templates")]
    [RequirePermission("services:read")]
    public async Task<IActionResult> GetInspectionTemplates()
    {
        var result = await _mediator.Send(new GetInspectionTemplatesQuery());

        return Ok(ApiResponse<List<InspectionTemplateDto>>.Ok(result));
    }

    [HttpGet("technicians")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> GetTechnicians()
    {
        var result = await _mediator.Send(new GetAssignableTechniciansQuery());

        return Ok(ApiResponse<List<TechnicianDto>>.Ok(result));
    }

    [HttpGet("{id:guid}")]
    [RequirePermission("services:read")]
    public async Task<IActionResult> GetOrderById(Guid id)
    {
        var result = await _mediator.Send(new GetServiceOrderByIdQuery(id));

        return Ok(ApiResponse<ServiceOrderDetailDto>.Ok(result));
    }

    [HttpPost]
    [RequirePermission("services:write")]
    public async Task<IActionResult> CreateOrder(CreateServiceOrderRequest request)
    {
        var equipment = request.Equipment is null
            ? null
            : new ServiceOrderEquipmentInput(
                request.Equipment.Type, request.Equipment.Brand, request.Equipment.Model,
                request.Equipment.Serial, request.Equipment.ReceivedAccessories, request.Equipment.UnlockCode);

        var id = await _mediator.Send(new CreateServiceOrderCommand(
            request.CustomerId, request.CustomerName, request.CustomerEmail, request.CustomerPhone,
            request.ReportedProblem, equipment, request.ServiceAddress, request.Notes,
            request.PromisedAt, request.AssignedUserId));

        return Ok(ApiResponse<Guid>.Ok(id, "Orden creada"));
    }

    [HttpPatch("{id:guid}")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> UpdateOrder(Guid id, UpdateServiceOrderRequest request)
    {
        var equipment = request.Equipment is null
            ? null
            : new ServiceOrderEquipmentInput(
                request.Equipment.Type, request.Equipment.Brand, request.Equipment.Model,
                request.Equipment.Serial, request.Equipment.ReceivedAccessories, request.Equipment.UnlockCode);

        await _mediator.Send(new UpdateServiceOrderCommand(
            id, request.CustomerName, request.CustomerEmail, request.CustomerPhone,
            equipment, request.ServiceAddress, request.Notes, request.PromisedAt));

        return Ok(ApiResponse<string>.Ok("ok", "Orden actualizada"));
    }

    [HttpPost("{id:guid}/diagnosis")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> SetDiagnosis(Guid id, SetDiagnosisRequest request)
    {
        await _mediator.Send(new SetServiceOrderDiagnosisCommand(id, request.Diagnosis));

        return Ok(ApiResponse<string>.Ok("ok", "Diagnóstico registrado"));
    }

    [HttpPost("{id:guid}/assign")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> AssignTechnician(Guid id, AssignTechnicianRequest request)
    {
        await _mediator.Send(new AssignServiceOrderTechnicianCommand(id, request.AssignedUserId));

        return Ok(ApiResponse<string>.Ok("ok", "Técnico asignado"));
    }

    [HttpPost("{id:guid}/items")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> AddItem(Guid id, AddServiceOrderItemRequest request)
    {
        var itemId = await _mediator.Send(new AddServiceOrderItemCommand(
            id, request.ItemType, request.ProductId, request.Description,
            request.Quantity, request.UnitPrice, request.TaxRate, request.ShowOnReport));

        return Ok(ApiResponse<Guid>.Ok(itemId, "Línea agregada"));
    }

    [HttpPut("{id:guid}/items/{itemId:guid}")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> UpdateItem(Guid id, Guid itemId, UpdateServiceOrderItemRequest request)
    {
        await _mediator.Send(new UpdateServiceOrderItemCommand(
            id, itemId, request.Description, request.Quantity,
            request.UnitPrice, request.TaxRate, request.ShowOnReport));

        return Ok(ApiResponse<string>.Ok("ok", "Línea actualizada"));
    }

    [HttpDelete("{id:guid}/items/{itemId:guid}")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> RemoveItem(Guid id, Guid itemId)
    {
        await _mediator.Send(new RemoveServiceOrderItemCommand(id, itemId));

        return Ok(ApiResponse<string>.Ok("ok", "Línea eliminada"));
    }

    [HttpPost("{id:guid}/inspection")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> RecordInspection(Guid id, RecordInspectionRequest request)
    {
        var points = request.Points
            .Select(p => new InspectionPointInput(p.Key, p.Result, p.Observation))
            .ToList();

        await _mediator.Send(new RecordServiceOrderInspectionCommand(id, request.Phase, points));

        return Ok(ApiResponse<string>.Ok("ok", "Inspección registrada"));
    }

    [HttpPost("{id:guid}/inspection-points")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> AddInspectionPoint(Guid id, AddInspectionPointRequest request)
    {
        var key = await _mediator.Send(new AddServiceOrderInspectionPointCommand(id, request.Label));

        return Ok(ApiResponse<string>.Ok(key, "Punto de inspección agregado"));
    }

    // Cambia de estado (menos la entrega, que es /deliver). Aprobar/rechazar
    // exigen services:approve; el resto services:write (verificado en el handler).
    [HttpPost("{id:guid}/transition")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> Transition(Guid id, TransitionRequest request)
    {
        await _mediator.Send(new ChangeServiceOrderStatusCommand(id, request.ToStatus, request.Note));

        return Ok(ApiResponse<string>.Ok("ok", "Estado actualizado"));
    }

    [HttpGet("{id:guid}/history")]
    [RequirePermission("services:read")]
    public async Task<IActionResult> GetHistory(Guid id)
    {
        var result = await _mediator.Send(new GetServiceOrderHistoryQuery(id));

        return Ok(ApiResponse<List<ServiceOrderHistoryDto>>.Ok(result));
    }

    [HttpGet("{id:guid}/report")]
    [RequirePermission("services:read")]
    public async Task<IActionResult> GetReport(Guid id)
    {
        var pdf = await _mediator.Send(new GetServiceOrderReportQuery(id));

        return File(pdf, "application/pdf", $"informe-{id}.pdf");
    }

    [HttpGet("{id:guid}/whatsapp-link")]
    [RequirePermission("services:read")]
    public async Task<IActionResult> GetWhatsappLink(Guid id)
    {
        var result = await _mediator.Send(new GetServiceOrderWhatsappLinkQuery(id));

        return Ok(ApiResponse<ServiceOrderWhatsappLinkDto>.Ok(result));
    }

    // Registra un abono/anticipo sobre la orden (cobra, no entrega todavía).
    [HttpPost("{id:guid}/payments")]
    [RequirePermission("services:deliver")]
    public async Task<IActionResult> RegisterPayment(Guid id, RegisterServiceOrderPaymentRequest request)
    {
        await _mediator.Send(new RegisterServiceOrderPaymentCommand(id, request.Method, request.Amount, request.Note));

        return Ok(ApiResponse<string>.Ok("ok", "Abono registrado"));
    }

    // Entrega y cobra: genera la venta y la factura, descuenta stock de repuestos.
    [HttpPost("{id:guid}/deliver")]
    [RequirePermission("services:deliver")]
    public async Task<IActionResult> Deliver(Guid id, DeliverServiceOrderRequest request)
    {
        var payments = request.Payments
            .Select(p => new ServiceDeliverPayment(p.Method, p.Amount, p.AmountTendered))
            .ToList();

        var result = await _mediator.Send(new DeliverServiceOrderCommand(id, payments, request.Note));

        return Ok(ApiResponse<DeliverServiceOrderResult>.Ok(result, "Orden entregada"));
    }
}
