using Axon.API.Common;
using Axon.API.Filters;
using Axon.Application.Services.Reports.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Axon.API.Controllers;

[ApiController]
[Route("api/service-reports")]
[Authorize]
[RequireServicesModule]
public class ServiceReportsController : ControllerBase
{
    private readonly IMediator _mediator;

    public ServiceReportsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("revenue")]
    [RequirePermission("services:reports")]
    public async Task<IActionResult> Revenue(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] string groupBy = "month")
    {
        var result = await _mediator.Send(new GetServiceRevenueReportQuery(from, to, groupBy));

        return Ok(ApiResponse<ServiceRevenueReportDto>.Ok(result));
    }

    [HttpGet("technicians")]
    [RequirePermission("services:reports")]
    public async Task<IActionResult> Technicians(
        [FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var result = await _mediator.Send(new GetServiceTechnicianReportQuery(from, to));

        return Ok(ApiResponse<List<TechnicianReportItemDto>>.Ok(result));
    }

    [HttpGet("approval-rate")]
    [RequirePermission("services:reports")]
    public async Task<IActionResult> ApprovalRate(
        [FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var result = await _mediator.Send(new GetServiceApprovalRateQuery(from, to));

        return Ok(ApiResponse<ServiceApprovalRateDto>.Ok(result));
    }
}
