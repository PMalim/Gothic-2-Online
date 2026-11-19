namespace GothicOnline;

/// <summary>Zegar sesji oparty na liczniku G2O, z obsługą przepełnienia licznika 32-bitowego.</summary>
public sealed class ServerClock
{
    private readonly Server server;
    private uint previous;
    private TimeSpan elapsed;
    public TimeSpan Elapsed { get { server.CheckThread(); return elapsed; } }
    public TimeSpan Delta { get; private set; }
    /// <summary>Numer ticka (klatki serwera) od startu sesji.</summary>
    internal long Frame { get; private set; }
    internal ServerClock(Server server)
    {
        this.server = server;
        previous = unchecked((uint)server.Call<long>("getTickCount"));
    }
    internal void Advance()
    {
        uint now = unchecked((uint)server.Call<long>("getTickCount"));
        Delta = TimeSpan.FromMilliseconds(unchecked(now - previous));
        elapsed += Delta;
        previous = now;
        Frame++;
    }
}
