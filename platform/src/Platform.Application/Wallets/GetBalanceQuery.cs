using MediatR;
using Platform.Domain.Wallets;
using Platform.Application.Ports;
using Platform.Shared.Errors;
using Platform.Shared.Time;

namespace Platform.Application.Wallets;

public sealed record GetBalanceQuery(Guid WalletId) : IRequest<WalletBalanceResult>;

public sealed record WalletBalanceResult(WalletSnapshot Wallet, DateTimeOffset AsOf);

public sealed class GetBalanceQueryHandler(IWalletRepository wallets, IClock clock) : IRequestHandler<GetBalanceQuery, WalletBalanceResult>
{
    public async Task<WalletBalanceResult> Handle(GetBalanceQuery request, CancellationToken cancellationToken)
    {
        var wallet = await wallets.GetByIdAsync(request.WalletId, cancellationToken)
            ?? throw new NotFoundDomainException($"Wallet {request.WalletId} was not found.");

        return new WalletBalanceResult(wallet, clock.UtcNow);
    }
}
