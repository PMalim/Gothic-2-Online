using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>A remote NPC. Destroying it invalidates this wrapper even if G2O reuses the ID.</summary>
public sealed class Npc : Character
{
    public NpcId Id { get; }
    public NpcActionQueue Actions { get; }
    internal Npc(Server owner, NpcId id) : base(owner, id.Value) { Id = id; Actions = new NpcActionQueue(this); }
    /// <summary>The player simulating the NPC, or null for an unhosted NPC. Player ID 0 is a valid host.</summary>
    public Player? Host
    {
        get
        {
            int id = Read<int>("getNpcHostPlayer");
            return id == -1 ? null : Owner.Players.Find(new PlayerId(id));
        }
    }
    /// <summary>Queues a melee attack against a target in the same active server session.</summary>
    /// <param name="target">The player or NPC to attack.</param>
    /// <param name="attack">Attack direction, mapped to a constant from the running G2O server.</param>
    /// <param name="combo">Gothic combo sequence. Use -1 to allow the next action immediately.</param>
    /// <param name="turn">Whether to turn toward the target.</param>
    public void AttackMelee(Character target, MeleeAttack attack = MeleeAttack.Forward, int combo = 1, bool turn = true)
    {
        EnsureUsable();
        ArgumentNullException.ThrowIfNull(target);
        target.EnsureUsable(Owner);
        if (ReferenceEquals(this, target)) throw new ArgumentException("An NPC cannot attack itself.", nameof(target));
        if (combo < -1) throw new ArgumentOutOfRangeException(nameof(combo));
        Write("npcAttackMelee", target.NativeId, Owner.Constants.MeleeAttacks.Encode(attack), combo, turn);
    }
    public void Destroy()
    {
        EnsureUsable();
        Owner.Call("destroyNpc", NativeId);
        Owner.Npcs.Retire(NativeId, this);
    }

    /// <summary>Assigns the player who simulates the NPC. Use null to clear the host. Returns false if G2O rejects the change.</summary>
    public bool SetHost(Player? host)
    {
        host?.EnsureUsable(Owner);
        return Native.SetNpcHostPlayer(Id, host?.Id);
    }
    /// <summary>Queues a ranged attack against the target.</summary>
    public void AttackRanged(Character target, bool turn = true)
    {
        CheckTarget(target);
        Native.NpcAttackRanged(Id, target.Entity, turn);
    }
    /// <summary>Queues the prepared spell against the target.</summary>
    public void CastSpell(Character target, bool turn = true)
    {
        CheckTarget(target);
        Native.NpcSpellCast(Id, target.Entity, turn);
    }
    /// <summary>Uses the nearest interactive object matching the scheme, such as BENCH, and moves it to the target state.</summary>
    public void UseClosestMob(string scheme, int targetState) => Native.NpcUseClosestMob(Id, Validate.Text(scheme), targetState);
    private void CheckTarget(Character target)
    {
        EnsureUsable();
        ArgumentNullException.ThrowIfNull(target);
        target.EnsureUsable(Owner);
        if (ReferenceEquals(this, target)) throw new ArgumentException("An NPC cannot target itself.", nameof(target));
    }
}
