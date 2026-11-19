using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

public sealed class NpcActionQueue
{
    private readonly Npc owner;
    internal NpcActionQueue(Npc owner) => this.owner = owner;
    /// <summary>Liczba oczekujących akcji. Bez hosta nie dodawaj nowych animacji/ataków w pętli.</summary>
    public int Count => owner.Read<int>("getNpcActionsCount");
    public void Clear() => owner.Write("clearNpcActions");

    private ServerApi Native { get { owner.EnsureUsable(); return owner.Owner.Api.Server; } }
    /// <summary>Dodaje własną akcję NPC (klasa pochodna NpcAction z odpowiednikiem po stronie klienta).</summary>
    public NpcActionId Push(NpcAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Native.PushNpcAction(owner.Id, action);
    }
    public NpcActionId LastId => Native.GetNpcLastActionId(owner.Id);
    public bool IsFinished(NpcActionId action) => Native.IsNpcActionFinished(owner.Id, action);
    public bool IsQueued(NpcActionType type) => Native.IsNpcActionTypeQueued(owner.Id, type);
    /// <summary>Akcja na pozycji index w kolejce albo null.</summary>
    public NpcActionInfo? this[int index]
    {
        get { ArgumentOutOfRangeException.ThrowIfNegative(index); return Native.GetNpcAction(owner.Id, index); }
    }
    /// <summary>Migawka całej kolejki akcji.</summary>
    public IReadOnlyList<NpcActionEntry> Entries => Native.GetNpcActions(owner.Id) ?? [];
}
