using GothicOnline.Api;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>Postać w konkretnej sesji serwera i generacji id. Obiekt traci ważność po usunięciu/rozłączeniu.</summary>
public abstract class Character
{
    internal Server Owner { get; }
    internal int NativeId { get; }
    private volatile bool valid = true;
    /// <summary>Ważność tej konkretnej generacji obiektu. Bez wywołań natywnych, także po zatrzymaniu sesji.</summary>
    public bool IsValid => valid && !Owner.IsDisposed;
    /// <summary>Ekwipunek tej postaci; akceptuje ItemInstance, a nie instancje NPC.</summary>
    public Inventory Inventory { get; }
    /// <summary>Klatka, w której powstał ten obiekt (zob. PlayerCollection.Attach).</summary>
    internal long CreatedFrame { get; }
    internal Character(Server owner, int id)
    {
        Owner = owner;
        NativeId = id;
        Inventory = new Inventory(this);
        CreatedFrame = owner.Clock?.Frame ?? 0; // Clock is null while the Server itself is being constructed
    }
    internal void Invalidate() => valid = false;
    internal void EnsureUsable(Server? expectedOwner = null)
    {
        Owner.CheckThread();
        ObjectDisposedException.ThrowIf(!valid, this);
        if (expectedOwner is not null && !ReferenceEquals(Owner, expectedOwner))
            throw new ArgumentException("Characters belong to different server sessions.");
    }
    internal T Read<T>(string function) { EnsureUsable(); return Owner.Call<T>(function, NativeId); }
    internal void Write(string function, params object?[] args)
    {
        EnsureUsable();
        Owner.Call(function, [NativeId, ..args]);
    }

    /// <summary>Nazwa wyświetlana w grze. Wartość nie może być pusta ani zawierać znaku NUL.</summary>
    public string Name { get => Read<string>("getPlayerName"); set => Write("setPlayerName", Validate.Text(value)); }
    /// <summary>Aktualne punkty zdrowia. Wartość nieujemna; 0 oznacza śmierć zgodnie z logiką G2O.</summary>
    public int Health
    {
        get => Read<int>("getPlayerHealth");
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Write("setPlayerHealth", value); }
    }
    /// <summary>Maksymalne zdrowie, co najmniej 1.</summary>
    public int MaxHealth
    {
        get => Read<int>("getPlayerMaxHealth");
        set { ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value); Write("setPlayerMaxHealth", value); }
    }
    /// <summary>Siła postaci, wartość nieujemna.</summary>
    public int Strength
    {
        get => Read<int>("getPlayerStrength");
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Write("setPlayerStrength", value); }
    }
    public bool IsDead => Read<bool>("isPlayerDead");
    public bool IsSpawned => Read<bool>("isPlayerSpawned");
    /// <summary>Pozycja w centymetrach. Pola x/y/z są czytane w module natywnym (jedno przejście, bez uchwytu Squirrel).</summary>
    public Position Position
    {
        get => ToPosition(Exists(Native.GetPlayerPositionValue(Entity)));
        set => Native.SetPlayerPosition(Entity, value.X, value.Y, value.Z);
    }
    /// <summary>Nazwa świata ZEN, normalizowana do wielkich liter i separatorów Gothic.</summary>
    public WorldName World { get => new(Read<string>("getPlayerWorld")); set => Write("setPlayerWorld", value.Value); }
    public VirtualWorldId VirtualWorld
    {
        get => new(Read<int>("getPlayerVirtualWorld"));
        set => Write("setPlayerVirtualWorld", value.Value);
    }
    public NpcInstance Instance { get => new(Read<string>("getPlayerInstance")); set => Write("setPlayerInstance", value.Value); }
    public WeaponMode WeaponMode
    {
        get => Owner.Constants.WeaponModes.Decode(Read<int>("getPlayerWeaponMode"));
        set => Write("setPlayerWeaponMode", Owner.Constants.WeaponModes.Encode(value));
    }
    /// <summary>Ustawia automatyczne odradzanie. null wyłącza, opóźnienie musi wynosić co najmniej 1001 ms.</summary>
    public void SetRespawnDelay(TimeSpan? delay) => Write("setPlayerRespawnTime", delay is null ? 0 : Validate.Milliseconds(delay.Value, 1001));
    /// <summary>Ustawia konkretną umiejętność broni w zakresie 0–100 procent.</summary>
    public void SetWeaponSkill(WeaponSkill skill, Proficiency proficiency) =>
        Write("setPlayerSkillWeapon", Owner.Constants.WeaponSkills.Encode(skill), proficiency.Percent);
    /// <summary>Dodaje skonfigurowaną postać do świata i streamowania.</summary>
    public void Spawn() => Write("spawnPlayer");
    public void DrawWeapon(WeaponMode mode) => Write("drawWeapon", Owner.Constants.WeaponModes.Encode(mode));
    /// <summary>Zleca animację. Dla NPC sprawdź wcześniej Host i stan Actions.</summary>
    public void PlayAnimation(AnimationName animation) => Write("playAni", animation.Value);
    public void SetAngle(Angle angle, bool interpolate = true) => Write("setPlayerAngle", angle.Degrees, interpolate);
    public void TurnTowards(Position destination, bool interpolate = true)
    {
        Position origin = Position;
        float degrees = Owner.Call<float>("getVectorAngle", origin.X, origin.Z, destination.X, destination.Z);
        SetAngle(new Angle(degrees), interpolate);
    }
    public override string ToString() => $"{GetType().Name}({NativeId}, valid={IsValid})";

    private Equipment? equipment;
    private protected ServerApi Native { get { EnsureUsable(); return Owner.Api.Server; } }
    internal EntityId Entity => new(NativeId);
    private protected T Exists<T>(T? value) where T : struct => value ?? throw Missing();
    private protected T ExistsRef<T>(T? value) where T : class => value ?? throw Missing();
    private GothicApiException Missing() => new($"G2O reports that {this} does not exist.");
    internal static Position ToPosition(Vec3 vector) { using (vector) return new Position(vector.X, vector.Y, vector.Z); }
    internal static Position ToPosition(Vec3Value vector) => new(vector.X, vector.Y, vector.Z);

    /// <summary>Założone przedmioty (zbroja, broń, pierścienie, czary).</summary>
    public Equipment Equipment => equipment ??= new Equipment(this);

    // --- Statystyki ---
    public int Mana
    {
        get => Exists(Native.GetPlayerMana(Entity));
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Native.SetPlayerMana(Entity, value); }
    }
    public int MaxMana
    {
        get => Exists(Native.GetPlayerMaxMana(Entity));
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Native.SetPlayerMaxMana(Entity, value); }
    }
    public int Dexterity
    {
        get => Exists(Native.GetPlayerDexterity(Entity));
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Native.SetPlayerDexterity(Entity, value); }
    }
    /// <summary>Krąg magii (0–6 w Gothic 2).</summary>
    public int MagicLevel
    {
        get => Exists(Native.GetPlayerMagicLevel(Entity));
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); Native.SetPlayerMagicLevel(Entity, value); }
    }
    public Proficiency GetWeaponSkill(WeaponSkill skill) => new(Exists(Native.GetPlayerSkillWeapon(Entity, skill)));
    /// <summary>Ochrona przed danym typem obrażeń, wyliczona z ekwipunku i instancji.</summary>
    public int GetProtection(DamageType damageType) => Exists(Native.GetPlayerProtection(Entity, damageType));
    public int GetTalent(Talent talent) => Exists(Native.GetPlayerTalent(Entity, talent));
    public void SetTalent(Talent talent, int value) => Native.SetPlayerTalent(Entity, talent, value);
    /// <summary>Wartość kontekstu G2O (np. obrażeń lub ekwipunku) używanego przez skrypty klienta.</summary>
    public int GetContext(PlayerContext context) => Exists(Native.GetPlayerContext(Entity, context));
    public void SetContext(PlayerContext context, int value) => Native.SetPlayerContext(Entity, context, value);

    // --- Stan ---
    public bool IsUnconscious => Native.IsPlayerUnconscious(Entity);
    /// <summary>Aktualne opóźnienie odradzania; null oznacza wyłączone odradzanie.</summary>
    public TimeSpan? GetRespawnDelay()
    {
        int milliseconds = Exists(Native.GetPlayerRespawnTime(Entity));
        return milliseconds <= 0 ? null : TimeSpan.FromMilliseconds(milliseconds);
    }
    /// <summary>Usuwa postać ze świata bez rozłączania/niszczenia.</summary>
    public void Unspawn() => Native.UnspawnPlayer(Entity);
    /// <summary>Natychmiast odradza postać.</summary>
    public void Respawn() => Native.RespawnPlayer(Entity);
    public bool IsInvisible { get => Exists(Native.GetPlayerInvisible(Entity)); set => Native.SetPlayerInvisible(Entity, value); }
    public bool Collision { get => Exists(Native.GetPlayerCollision(Entity)); set => Native.SetPlayerCollision(Entity, value); }

    // --- Położenie i świat ---
    /// <summary>Kąt obrotu wokół osi Y. Setter interpoluje obrót; dla natychmiastowego użyj SetAngle(angle, false).</summary>
    public Angle Angle { get => new(Exists(Native.GetPlayerAngle(Entity))); set => SetAngle(value); }
    /// <summary>Jednostkowy wektor kierunku patrzenia postaci.</summary>
    public Position Facing => ToPosition(Exists(Native.GetPlayerAtVectorValue(Entity)));
    /// <summary>Pozycja kamery gracza/hosta, w centymetrach.</summary>
    public Position CameraPosition => ToPosition(Exists(Native.GetPlayerCameraPositionValue(Entity)));
    public ChunkIndex Chunk
    {
        get { Vec2iValue chunk = Exists(Native.GetPlayerChunkValue(Entity)); return new ChunkIndex(chunk.X, chunk.Y); }
    }
    /// <summary>Zmienia świat i ustawia postać na podanym waypoincie startowym.</summary>
    public void ChangeWorld(WorldName world, WaypointName startPoint) => Native.SetPlayerWorld(Entity, world, startPoint);
    /// <summary>Promień streamowania w centymetrach; G2O ogranicza go do 0–15000.</summary>
    public Distance StreamRadius
    {
        get => new(Exists(Native.GetPlayerStreamRadius(Entity)));
        set
        {
            if (value.Centimeters > 15000) throw new ArgumentOutOfRangeException(nameof(value), "G2O stream radius is limited to 15000 cm.");
            Native.SetPlayerStreamRadius(Entity, (int)MathF.Round(value.Centimeters));
        }
    }

    // --- Wygląd ---
    /// <summary>Kolor nicku widoczny dla wszystkich graczy.</summary>
    public ColorRgb NameColor
    {
        get { ColorValue color = Exists(Native.GetPlayerColorValue(Entity)); return ColorRgb.FromRgb(color.R, color.G, color.B); }
        set => Native.SetPlayerColor(Entity, value.R, value.G, value.B);
    }
    public PlayerVisual Visual => ExistsRef(Native.GetPlayerVisual(Entity));
    /// <summary>Ustawia model ciała, głowy i tekstury. armor pozwala od razu nałożyć wizualnie zbroję.</summary>
    public void SetVisual(PlayerVisual visual, ItemInstance? armor = null)
    {
        ArgumentNullException.ThrowIfNull(visual);
        Native.SetPlayerVisual(Entity, Validate.Text(visual.BodyModel), visual.BodyTxt, Validate.Text(visual.HeadModel), visual.HeadTxt,
            visual.TeethTxt, visual.SkinColor, armor);
    }
    public float Fatness
    {
        get => Exists(Native.GetPlayerFatness(Entity));
        set { Validate.Finite(value); Native.SetPlayerFatness(Entity, value); }
    }
    public Scale3 Scale
    {
        get => Exists(Native.GetPlayerScale(Entity));
        set { Validate.Finite(value.X); Validate.Finite(value.Y); Validate.Finite(value.Z); Native.SetPlayerScale(Entity, value.X, value.Y, value.Z); }
    }
    /// <summary>Aktywne nakładki animacji MDS (np. HUMANS_MILITIA.MDS).</summary>
    public IReadOnlyList<MdsName> Overlays => ExistsRef(Native.GetPlayerOverlays(Entity));
    public bool ApplyOverlay(MdsName overlay) => Native.ApplyPlayerOverlay(Entity, overlay);
    public bool RemoveOverlay(MdsName overlay) => Native.RemovePlayerOverlay(Entity, overlay);

    // --- Animacje ---
    public void StopAnimation(AnimationName animation) => Native.StopAni(Entity, animation);
    public void FadeOutAnimation(AnimationName animation) => Native.FadeOutAni(Entity, animation);
    /// <summary>Aktualnie odtwarzana animacja albo null.</summary>
    public AnimationName? CurrentAnimation => Native.GetPlayerAni(Entity);
    public int CurrentAnimationId => Exists(Native.GetPlayerAniId(Entity));
    public void PlayFaceAnimation(AnimationName animation) => Native.PlayFaceAni(Entity, animation);
    public void StopFaceAnimation(AnimationName animation) => Native.StopFaceAni(Entity, animation);
    public IReadOnlyList<FaceAnimation> FaceAnimations => Native.GetPlayerFaceAnis(Entity);

    // --- Walka ---
    public void RemoveWeapon() => Native.RemoveWeapon(Entity);
    /// <summary>Przygotowuje czar ze slotu (0–6) z zainwestowaną maną.</summary>
    public void ReadySpell(int slot, int manaInvested)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot); ArgumentOutOfRangeException.ThrowIfNegative(manaInvested);
        Native.ReadySpell(Entity, slot, manaInvested);
    }
    public void UnreadySpell() => Native.UnreadySpell(Entity);
    /// <summary>Zadaje cios victim tak, jakby trafiła go ta postać (pełna kalkulacja obrażeń G2O).</summary>
    public bool Hit(Character victim)
    {
        ArgumentNullException.ThrowIfNull(victim);
        victim.EnsureUsable(Owner);
        return Native.HitPlayer(Entity, victim.Entity);
    }
    /// <summary>Postać aktualnie wybrana celownikiem (focus) albo null.</summary>
    public Character? Focus => Native.GetPlayerFocus(Entity) is { } id ? Owner.CharacterFromId(id.Value) : null;

    // --- Streamer ---
    /// <summary>Postacie streamowane do tej postaci (widoczne dla jej klienta).</summary>
    public IReadOnlyList<Character> StreamedCharacters => Owner.CharactersFromIds(Native.GetStreamedPlayersByPlayer(Entity));
    /// <summary>Postacie zespawnowane u tej postaci.</summary>
    public IReadOnlyList<Character> SpawnedCharacters => Owner.CharactersFromIds(Native.GetSpawnedPlayersForPlayer(Entity));
}
