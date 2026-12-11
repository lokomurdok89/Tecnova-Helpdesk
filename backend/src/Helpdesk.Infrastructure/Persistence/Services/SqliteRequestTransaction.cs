using Helpdesk.Application.Abstractions.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Infrastructure.Persistence.Services;

internal sealed class SqliteRequestTransaction(HelpdeskDbContext db) : IRequestTransaction
{
    public async Task<T> RunAsync<T>(bool write, Func<Task<T>> execute, CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = (SqliteConnection)db.Database.GetDbConnection();
            // Immediate writes serialize authorization and persistence with competing revocations and role changes.
            await using var transaction = connection.BeginTransaction(deferred: !write);
            await using var enlistment = await db.Database.UseTransactionAsync(transaction, cancellationToken);
            var result = await execute();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
