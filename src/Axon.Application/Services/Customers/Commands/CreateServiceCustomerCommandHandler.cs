using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using Axon.Domain.Interfaces;
using MediatR;

namespace Axon.Application.Services.Customers.Commands;

public class CreateServiceCustomerCommandHandler : IRequestHandler<CreateServiceCustomerCommand, Guid>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public CreateServiceCustomerCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Guid> Handle(CreateServiceCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = ServiceCustomer.Create(
            request.Name, request.DocumentNumber, request.Email, request.Phone, request.DocumentType);

        _dbContext.ServiceCustomers.Add(customer);
        await _unitOfWork.CommitAsync(cancellationToken);

        return customer.Id;
    }
}
