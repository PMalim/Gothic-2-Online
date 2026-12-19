namespace GothicOnline;

/// <summary>
/// Runs <see cref="Server.NextTick"/>, <see cref="Server.Delay"/> and <see cref="Server.Run"/> work
/// with a synchronization context that schedules captured continuations on the game thread.
/// </summary>
internal sealed class AsyncScheduler
{
    private readonly Server server;
    private readonly SynchronizationContext? previousContext;
    private readonly ServerSynchronizationContext context;
    private List<TaskCompletionSource>? nextTick;
    private readonly HashSet<TaskCompletionSource> pendingDelays = [];
    private readonly object delayGate = new();

    internal AsyncScheduler(Server server)
    {
        this.server = server;
        previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(context = new ServerSynchronizationContext(server));
    }

    internal Task NextTick()
    {
        var completion = new TaskCompletionSource();
        (nextTick ??= []).Add(completion);
        return completion.Task;
    }

    internal Task Delay(TimeSpan delay, CancellationToken cancellationToken)
    {
        if (delay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(delay));
        var completion = new TaskCompletionSource();
        ServerTimer timer = server.Timers.After(delay, () => completion.TrySetResult());
        lock (delayGate) pendingDelays.Add(completion);
        CancellationTokenRegistration registration = cancellationToken.Register(() =>
        {
            timer.Cancel();
            completion.TrySetCanceled(cancellationToken);
        });
        _ = completion.Task.ContinueWith(_ =>
        {
            registration.Dispose();
            lock (delayGate) pendingDelays.Remove(completion);
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        return completion.Task;
    }

    internal void Run(Func<Task> work)
    {
        Task task;
        try { task = work(); }
        catch (Exception error) { server.Log($"Async work failed: {error}"); return; }
        if (task.IsCompleted) { Observe(task); return; }
        _ = task.ContinueWith(Observe, TaskContinuationOptions.ExecuteSynchronously);
    }

    private void Observe(Task task)
    {
        if (task.IsFaulted && !server.IsDisposed)
            server.Queue.TryPost(_ => server.Log($"Async work failed: {task.Exception!.GetBaseException()}"), null);
    }

    /// <summary>Resumes <c>await server.NextTick()</c> at the start of the tick on the game thread.</summary>
    internal void CompleteNextTick()
    {
        if (nextTick is not { Count: > 0 } waiting) return;
        nextTick = null;
        foreach (var completion in waiting) completion.TrySetResult();
    }

    /// <summary>
    /// Restores the previous synchronization context during shutdown. Cancelled continuations
    /// then enter the queue instead of running game-mode code during shutdown.
    /// </summary>
    internal void LeaveContext()
    {
        if (ReferenceEquals(SynchronizationContext.Current, context)) SynchronizationContext.SetSynchronizationContext(previousContext);
    }

    /// <summary>Cancels pending NextTick and Delay tasks.</summary>
    internal void CancelPending()
    {
        foreach (var completion in nextTick ?? []) completion.TrySetCanceled();
        nextTick = null;
        TaskCompletionSource[] delays;
        lock (delayGate)
        {
            delays = [.. pendingDelays];
            pendingDelays.Clear();
        }
        foreach (var completion in delays) completion.TrySetCanceled();
    }
}
