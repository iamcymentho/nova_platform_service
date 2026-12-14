using MediatR;
using Platform.Application.Ports;

namespace Platform.Application.Statements;

public sealed record GetStatementQuery(Guid WalletId, string? Cursor, int PageSize) : IRequest<StatementPage>;

public sealed class GetStatementQueryHandler(IStatementRepository statements) : IRequestHandler<GetStatementQuery, StatementPage>
{
    public Task<StatementPage> Handle(GetStatementQuery request, CancellationToken cancellationToken) =>
        statements.GetPageAsync(request.WalletId, request.Cursor, request.PageSize, cancellationToken);
}
