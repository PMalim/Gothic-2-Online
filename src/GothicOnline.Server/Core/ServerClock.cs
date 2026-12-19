namespace GothicOnline;

/// <summary>Server session clock based on G2O's 32-bit tick counter, including counter wraparound.</summary>
public sealed class ServerClock
{
    private readonly Server server;
    private uint previous;
    private TimeSpan elapsed;
    public TimeSpan Elapsed { get { server.CheckThread(); return elapsed; } }
    public TimeSpan Delta { get; private set; }
    /// <summary>Tick number since the start of the server session.</summary>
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
