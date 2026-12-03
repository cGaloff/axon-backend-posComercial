using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Customers.Commands;

public class UpdateServiceCustomerCommandHandler : IRequestHandler<UpdateServiceCustomerCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateServiceCustomerCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(UpdateServiceCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await _dbContext.ServiceCustomers
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new DomainException("Cliente no encontrado.");

        customer.UpdateContact(request.Name, request.DocumentNumber, request.Email, request.Phone, request.DocumentType);

        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
