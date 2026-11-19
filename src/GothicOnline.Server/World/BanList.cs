using GothicOnline.Api;

namespace GothicOnline;

/// <summary>Lista banów G2O. Zwrócone BanInfo z Meta należy zwolnić przez Dispose.</summary>
public sealed class BanList
{
    private readonly Server server;
    internal BanList(Server server) => this.server = server;
    private ServerApi Native { get { server.CheckThread(); return server.Api.Server; } }
    public IReadOnlyList<BanInfo> GetAll() => Native.GetBans();
    /// <summary>Dodaje ban (co najmniej jedno z: Serial, Mac, Ip, Name). Zwraca false, gdy G2O go odrzuci.</summary>
    public bool Add(BanInfo ban)
    {
        ArgumentNullException.ThrowIfNull(ban);
        if (ban.Serial is null && ban.Mac is null && ban.Ip is null && ban.Name is null)
            throw new ArgumentException("A ban needs at least one of Serial, Mac, Ip or Name.", nameof(ban));
        return Native.AddBan(ban);
    }
    /// <summary>Usuwa bany pasujące do podanych pól; single usuwa tylko pierwszy. Zwraca liczbę usuniętych.</summary>
    public int Remove(BanInfo match, bool single = false)
    {
        ArgumentNullException.ThrowIfNull(match);
        return Native.RemoveBan(match, single);
    }
}
