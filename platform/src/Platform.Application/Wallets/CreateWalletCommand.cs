using MediatR;
using Platform.Application.Ports;

namespace Platform.Application.Wallets;

public sealed record CreateWalletCommand(Guid CustomerId) : IRequest<Guid>;

public sealed class CreateWalletCommandHandler(IWalletRepository wallets) : IRequestHandler<CreateWalletCommand, Guid>
{
    public Task<Guid> Handle(CreateWalletCommand request, CancellationToken cancellationToken) =>
        wallets.CreateAsync(request.CustomerId, cancellationToken);
}
