using GothicOnline.Api;

namespace GothicOnline;

/// <summary>The G2O ban list. Dispose returned bans that carry metadata.</summary>
public sealed class BanList
{
    private readonly Server server;
    internal BanList(Server server) => this.server = server;
    private ServerApi Native { get { server.CheckThread(); return server.Api.Server; } }
    public IReadOnlyList<BanInfo> GetAll() => Native.GetBans();
    /// <summary>Adds a ban with at least one of Serial, Mac, Ip or Name. Returns false if G2O rejects it.</summary>
    public bool Add(BanInfo ban)
    {
        ArgumentNullException.ThrowIfNull(ban);
        if (ban.Serial is null && ban.Mac is null && ban.Ip is null && ban.Name is null)
            throw new ArgumentException("A ban needs at least one of Serial, Mac, Ip or Name.", nameof(ban));
        return Native.AddBan(ban);
    }
    /// <summary>Removes matching bans and returns the count. Pass single to remove only the first match.</summary>
    public int Remove(BanInfo match, bool single = false)
    {
        ArgumentNullException.ThrowIfNull(match);
        return Native.RemoveBan(match, single);
    }
}
