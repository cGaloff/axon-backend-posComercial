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
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        ServiceOrderStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ServiceOrderStatus>(status, ignoreCase: true, out var s))
        {
            parsedStatus = s;
        }

        var result = await _mediator.Send(new GetServiceOrdersQuery(
            parsedStatus, assignedUserId, customerId, from, to, q, page, pageSize));

        return Ok(ApiResponse<PagedResult<ServiceOrderListItemDto>>.Ok(result));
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
}
