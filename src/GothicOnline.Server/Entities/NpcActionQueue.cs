using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

public sealed class NpcActionQueue
{
    private readonly Npc owner;
    internal NpcActionQueue(Npc owner) => this.owner = owner;
    /// <summary>Number of queued actions. Check for a host before repeatedly queuing animations or attacks.</summary>
    public int Count => owner.Read<int>("getNpcActionsCount");
    public void Clear() => owner.Write("clearNpcActions");

    private ServerApi Native { get { owner.EnsureUsable(); return owner.Owner.Api.Server; } }
    /// <summary>Queues a custom NPC action with a matching client-side action.</summary>
    public NpcActionId Push(NpcAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Native.PushNpcAction(owner.Id, action);
    }
    public NpcActionId LastId => Native.GetNpcLastActionId(owner.Id);
    public bool IsFinished(NpcActionId action) => Native.IsNpcActionFinished(owner.Id, action);
    public bool IsQueued(NpcActionType type) => Native.IsNpcActionTypeQueued(owner.Id, type);
    /// <summary>Action at the given queue index, or null.</summary>
    public NpcActionInfo? this[int index]
    {
        get { ArgumentOutOfRangeException.ThrowIfNegative(index); return Native.GetNpcAction(owner.Id, index); }
    }
    /// <summary>A snapshot of the action queue.</summary>
    public IReadOnlyList<NpcActionEntry> Entries => Native.GetNpcActions(owner.Id) ?? [];
}
