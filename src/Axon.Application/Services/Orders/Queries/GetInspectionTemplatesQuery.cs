using Axon.Domain.Entities.Services;
using MediatR;

namespace Axon.Application.Services.Orders.Queries;

public record InspectionTemplatePointDto(string Key, string Label);

public record InspectionTemplateDto(string Type, IReadOnlyList<InspectionTemplatePointDto> Points);

public record GetInspectionTemplatesQuery : IRequest<List<InspectionTemplateDto>>;

public class GetInspectionTemplatesQueryHandler
    : IRequestHandler<GetInspectionTemplatesQuery, List<InspectionTemplateDto>>
{
    public Task<List<InspectionTemplateDto>> Handle(GetInspectionTemplatesQuery request, CancellationToken cancellationToken)
    {
        var templates = InspectionTemplates.AllTypes
            .Select(type => new InspectionTemplateDto(
                type,
                InspectionTemplates.PointsFor(type)
                    .Select(p => new InspectionTemplatePointDto(p.Key, p.Label))
                    .ToList()))
            .ToList();

        return Task.FromResult(templates);
    }
}
