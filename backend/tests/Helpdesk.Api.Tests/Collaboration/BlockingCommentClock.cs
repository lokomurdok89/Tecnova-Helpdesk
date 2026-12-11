namespace Helpdesk.Api.Tests.Collaboration;

internal sealed class BlockingCommentClock : TimeProvider
{
    private readonly TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int armed;

    public Task Entered => entered.Task;

    public void Arm() => Volatile.Write(ref armed, 1);
    public void Release() => released.TrySetResult();

    public override DateTimeOffset GetUtcNow()
    {
        if (Interlocked.Exchange(ref armed, 0) == 1)
        {
            entered.TrySetResult();
            released.Task.WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();
        }

        return DateTimeOffset.UtcNow;
    }
}
