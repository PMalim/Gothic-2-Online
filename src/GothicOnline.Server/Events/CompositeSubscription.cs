using GothicOnline.Api;

namespace GothicOnline;

/// <summary>Jedna subskrypcja obejmująca kilka natywnych zdarzeń; częściowy błąd odpina już dodane handlery.</summary>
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
