using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>Zdalny NPC. Destroy unieważnia ten obiekt, nawet gdy G2O ponownie przydzieli to samo id.</summary>
public sealed class Npc : Character
{
    public NpcId Id { get; }
    public NpcActionQueue Actions { get; }
    internal Npc(Server owner, NpcId id) : base(owner, id.Value) { Id = id; Actions = new NpcActionQueue(this); }
    /// <summary>Gracz symulujący NPC, albo null przy braku hosta. Gracz o id 0 jest poprawnym hostem.</summary>
    public Player? Host
    {
        get
        {
            int id = Read<int>("getNpcHostPlayer");
            return id == -1 ? null : Owner.Players.Find(new PlayerId(id));
        }
    }
    /// <summary>Zleca atak w kolejce NPC. Cel musi należeć do tej samej aktywnej sesji.</summary>
    /// <param name="target">Gracz lub NPC; nie można podać samego id.</param>
    /// <param name="attack">Kierunek ataku, mapowany na stałą bieżącego G2O.</param>
    /// <param name="combo">Sekwencja Gothic, od -1; -1 pozwala wykonać następną akcję od razu.</param>
    /// <param name="turn">Czy obracać NPC w stronę celu.</param>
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

    /// <summary>Ustawia gracza symulującego NPC; null usuwa hosta. Zwraca false, gdy G2O odrzuci zmianę.</summary>
    public bool SetHost(Player? host)
    {
        host?.EnsureUsable(Owner);
        return Native.SetNpcHostPlayer(Id, host?.Id);
    }
    /// <summary>Zleca strzał z broni dystansowej do celu.</summary>
    public void AttackRanged(Character target, bool turn = true)
    {
        CheckTarget(target);
        Native.NpcAttackRanged(Id, target.Entity, turn);
    }
    /// <summary>Zleca rzucenie przygotowanego czaru w cel.</summary>
    public void CastSpell(Character target, bool turn = true)
    {
        CheckTarget(target);
        Native.NpcSpellCast(Id, target.Entity, turn);
    }
    /// <summary>Używa najbliższego obiektu interaktywnego (np. scheme "BENCH") i przechodzi do targetState.</summary>
    public void UseClosestMob(string scheme, int targetState) => Native.NpcUseClosestMob(Id, Validate.Text(scheme), targetState);
    private void CheckTarget(Character target)
    {
        EnsureUsable();
        ArgumentNullException.ThrowIfNull(target);
        target.EnsureUsable(Owner);
        if (ReferenceEquals(this, target)) throw new ArgumentException("An NPC cannot target itself.", nameof(target));
    }
}
