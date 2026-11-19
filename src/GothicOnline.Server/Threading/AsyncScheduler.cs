namespace GothicOnline;

/// <summary>
/// Async na wątku gry: <see cref="Server.NextTick"/>, <see cref="Server.Delay"/>, <see cref="Server.Run"/> oraz kontekst
/// synchronizacji, dzięki któremu kod po <c>await</c> wraca na wątek gry (w następnym ticku), a nie na pulę wątków.
/// </summary>
internal sealed class AsyncScheduler
{
    private readonly Server server;
    private readonly SynchronizationContext? previousContext;
    private readonly ServerSynchronizationContext context;
    private List<TaskCompletionSource>? nextTick;
    private readonly HashSet<TaskCompletionSource> pendingDelays = [];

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
        pendingDelays.Add(completion);
        _ = completion.Task.ContinueWith(_ => pendingDelays.Remove(completion), TaskContinuationOptions.ExecuteSynchronously);
        if (cancellationToken.CanBeCanceled)
            cancellationToken.Register(() => { timer.Cancel(); completion.TrySetCanceled(cancellationToken); });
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

    /// <summary>Na początku ticka: wznawia <c>await server.NextTick()</c> (kontynuacje działają od razu, na tym wątku).</summary>
    internal void CompleteNextTick()
    {
        if (nextTick is not { Count: > 0 } waiting) return;
        nextTick = null;
        foreach (var completion in waiting) completion.TrySetResult();
    }

    /// <summary>
    /// Zatrzymanie trybu, krok 1: wątek gry przestaje używać naszego kontekstu, więc anulowane awaity są kolejkowane
    /// (i odrzucane), zamiast wykonywać kod trybu w trakcie zamykania.
    /// </summary>
    internal void LeaveContext()
    {
        if (ReferenceEquals(SynchronizationContext.Current, context)) SynchronizationContext.SetSynchronizationContext(previousContext);
    }

    /// <summary>Zatrzymanie trybu, krok 2: anuluje oczekujące NextTick i Delay.</summary>
    internal void CancelPending()
    {
        foreach (var completion in nextTick ?? []) completion.TrySetCanceled();
        nextTick = null;
        foreach (var completion in pendingDelays.ToArray()) completion.TrySetCanceled();
        pendingDelays.Clear();
    }
}
