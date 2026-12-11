namespace Helpdesk.Application.Abstractions.Persistence;

public interface IRequestTransaction
{
    Task<T> RunAsync<T>(bool write, Func<Task<T>> execute, CancellationToken cancellationToken);
}
