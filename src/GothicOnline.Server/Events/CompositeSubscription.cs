using GothicOnline.Api;

namespace GothicOnline;

/// <summary>One subscription spanning several native events. On a partial failure, it removes the handlers already added.</summary>
internal sealed class CompositeSubscription : IDisposable
{
    private readonly List<IDisposable> parts = [];
    private bool disposed;
    internal static CompositeSubscription Create(params Func<IDisposable>[] subscribe)
    {
        var result = new CompositeSubscription();
        try { foreach (var part in subscribe) result.parts.Add(part()); }
        catch { result.Dispose(); throw; }
        return result;
    }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (var part in parts) part.Dispose();
    }
}
