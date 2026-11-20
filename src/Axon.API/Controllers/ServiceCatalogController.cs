using Axon.API.Common;
using Axon.API.Filters;
using Axon.Application.Services.Catalog.Commands;
using Axon.Application.Services.Catalog.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Axon.API.Controllers;

[ApiController]
[Route("api/service-catalog")]
[Authorize]
[RequireServicesModule]
public class ServiceCatalogController : ControllerBase
{
    private readonly IMediator _mediator;

    public ServiceCatalogController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [RequirePermission("services:read")]
    public async Task<IActionResult> GetCatalog([FromQuery] bool includeInactive = false)
    {
        var result = await _mediator.Send(new GetServiceCatalogQuery(includeInactive));

        return Ok(ApiResponse<List<ServiceCatalogItemDto>>.Ok(result));
    }

    [HttpPost]
    [RequirePermission("services:write")]
    public async Task<IActionResult> Create(CreateServiceCatalogItemRequest request)
    {
        var id = await _mediator.Send(new CreateServiceCatalogItemCommand(
            request.Name, request.DefaultPrice, request.TaxRate, request.Description, request.Category));

        return Ok(ApiResponse<Guid>.Ok(id, "Servicio agregado al catálogo"));
    }

    [HttpPut("{id:guid}")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> Update(Guid id, UpdateServiceCatalogItemRequest request)
    {
        await _mediator.Send(new UpdateServiceCatalogItemCommand(
            id, request.Name, request.DefaultPrice, request.TaxRate, request.Description, request.Category));

        return Ok(ApiResponse<string>.Ok("ok", "Servicio actualizado"));
    }

    [HttpPut("{id:guid}/toggle")]
    [RequirePermission("services:write")]
    public async Task<IActionResult> Toggle(Guid id, ToggleServiceCatalogItemRequest request)
    {
        await _mediator.Send(new ToggleServiceCatalogItemCommand(id, request.IsActive));

        return Ok(ApiResponse<string>.Ok("ok", request.IsActive ? "Servicio activado" : "Servicio desactivado"));
    }
}

public record CreateServiceCatalogItemRequest(string Name, decimal DefaultPrice, decimal TaxRate, string? Description, string? Category);
public record UpdateServiceCatalogItemRequest(string Name, decimal DefaultPrice, decimal TaxRate, string? Description, string? Category);
public record ToggleServiceCatalogItemRequest(bool IsActive);
