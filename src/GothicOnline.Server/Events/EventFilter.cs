namespace GothicOnline;

/// <summary>
/// The native module applies these filters before G2O events reach .NET.
/// <list type="bullet">
/// <item><see cref="For(Character[])"/> matches the specified players and NPCs by the first native event argument.</item>
/// <item><see cref="Throttle(TimeSpan)"/> limits delivery to one event per character per interval.</item>
/// </list>
/// A character filter captures IDs. If G2O reuses an ID, the new character matches the filter.
/// </summary>
/// <example><code>server.Events.HealthChanged.Subscribe(OnBossHealth, filter: EventFilter.For(boss).AndThrottle(TimeSpan.FromMilliseconds(250)));</code></example>
public sealed class EventFilter
{
    public IReadOnlyCollection<Character>? Characters { get; }
    public TimeSpan? MinInterval { get; }
    private EventFilter(IReadOnlyCollection<Character>? characters, TimeSpan? interval)
    {
        Characters = characters;
        MinInterval = interval;
        if (interval is { } value) ThrottleMs = Validate.Milliseconds(value, 1);
    }
    internal int ThrottleMs { get; }

    public static EventFilter For(params Character[] characters) => For((IEnumerable<Character>)characters);
    public static EventFilter For(IEnumerable<Character> characters)
    {
        ArgumentNullException.ThrowIfNull(characters);
        var list = characters.ToArray();
        if (list.Length == 0) throw new ArgumentException("Expected at least one character.", nameof(characters));
        foreach (var character in list) ArgumentNullException.ThrowIfNull(character, nameof(characters));
        return new EventFilter(list, null);
    }
    /// <summary>Limits delivery to one event per character, or one global event, per interval in whole milliseconds.</summary>
    public static EventFilter Throttle(TimeSpan interval) => new(null, interval);
    public EventFilter AndThrottle(TimeSpan interval) => new(Characters, interval);

    internal long[] Ids(Server server)
    {
        if (Characters is null) return [];
        foreach (var character in Characters) character.EnsureUsable(server);
        return Characters.Select(character => (long)character.NativeId).Distinct().Order().ToArray();
    }
}
