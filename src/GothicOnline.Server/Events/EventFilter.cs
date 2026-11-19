namespace GothicOnline;

/// <summary>
/// Filtr zdarzenia sprawdzany w module C++, zanim zdarzenie przejdzie do .NET: odrzucone emisje nic nie kosztują po stronie C#.
/// <list type="bullet">
/// <item><see cref="For(Character[])"/> — tylko zdarzenia tych graczy/NPC (pierwszy argument zdarzenia G2O to ich id).</item>
/// <item><see cref="Throttle(TimeSpan)"/> — najwyżej jedno zdarzenie na postać co podany czas (np. zmiany chunka, HP w walce).</item>
/// </list>
/// Filtr po postaciach jest migawką id: gdy gracz się rozłączy, a G2O nada jego id komuś innemu, filtr przepuści nowego gracza.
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
    /// <summary>Najwyżej jedno zdarzenie na postać (lub na zdarzenie bez postaci) co <paramref name="interval"/>; całe milisekundy.</summary>
    public static EventFilter Throttle(TimeSpan interval) => new(null, interval);
    public EventFilter AndThrottle(TimeSpan interval) => new(Characters, interval);

    internal long[] Ids(Server server)
    {
        if (Characters is null) return [];
        foreach (var character in Characters) character.EnsureUsable(server);
        return Characters.Select(character => (long)character.NativeId).Distinct().Order().ToArray();
    }
}
