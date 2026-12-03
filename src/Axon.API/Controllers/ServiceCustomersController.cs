using Axon.API.Common;
using Axon.API.DTOs.Services;
using Axon.Application.Common.Models;
using Axon.Application.Services.Customers.Commands;
using Axon.Application.Services.Customers.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Axon.API.Controllers;

[ApiController]
[Route("api/customers")]
[Authorize]
public class ServiceCustomersController : ControllerBase
{
    private readonly IMediator _mediator;

    public ServiceCustomersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> GetCustomers(
        [FromQuery] string? q,
        [FromQuery] bool includeInactive = false,
        [FromQuery] string sortBy = "name",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        var result = await _mediator.Send(new GetServiceCustomersQuery(q, includeInactive, sortBy, page, pageSize));

        return Ok(ApiResponse<PagedResult<ServiceCustomerDto>>.Ok(result));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetCustomerById(Guid id)
    {
        var result = await _mediator.Send(new GetServiceCustomerByIdQuery(id));

        return Ok(ApiResponse<ServiceCustomerDetailDto>.Ok(result));
    }

    [HttpPost]
    public async Task<IActionResult> CreateCustomer(CreateServiceCustomerRequest request)
    {
        var id = await _mediator.Send(new CreateServiceCustomerCommand(
            request.Name, request.DocumentType, request.DocumentNumber, request.Email, request.Phone));

        return Ok(ApiResponse<Guid>.Ok(id, "Cliente creado"));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateCustomer(Guid id, UpdateServiceCustomerRequest request)
    {
        await _mediator.Send(new UpdateServiceCustomerCommand(
            id, request.Name, request.DocumentType, request.DocumentNumber, request.Email, request.Phone));

        return Ok(ApiResponse<string>.Ok("ok", "Cliente actualizado"));
    }
}
