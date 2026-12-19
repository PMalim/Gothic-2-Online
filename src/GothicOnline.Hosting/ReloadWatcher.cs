namespace GothicOnline.Hosting;

/// <summary>
/// Watches the gamemode directory for rebuilt DLLs. A reload is reported only after files have
/// been quiet for 500 ms and the gamemode DLL can be read (the build has finished writing it).
/// </summary>
internal sealed class ReloadWatcher : IDisposable
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);
    private FileSystemWatcher? files;
    private string path = "";
    private long lastChange; // Environment.TickCount64 of the last change, 0 = none pending
    internal ReloadWatcher(string path) => Retarget(path);
    internal void Retarget(string assemblyPath)
    {
        if (string.Equals(path, assemblyPath, StringComparison.OrdinalIgnoreCase) && files is not null) return;
        files?.Dispose();
        path = assemblyPath;
        files = new FileSystemWatcher(Path.GetDirectoryName(assemblyPath)!, "*.dll")
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            IncludeSubdirectories = false,
        };
        FileSystemEventHandler changed = (_, _) => Interlocked.Exchange(ref lastChange, Environment.TickCount64);
        files.Changed += changed; files.Created += changed;
        files.Renamed += (_, _) => Interlocked.Exchange(ref lastChange, Environment.TickCount64);
        files.EnableRaisingEvents = true;
    }
    internal bool TakeChange()
    {
        long changed = Interlocked.Read(ref lastChange);
        if (changed == 0 || Environment.TickCount64 - changed < Quiet.TotalMilliseconds) return false;
        try { using var probe = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read); }
        catch (IOException) { return false; } // still being written
        return Interlocked.CompareExchange(ref lastChange, 0, changed) == changed;
    }
    public void Dispose() { files?.Dispose(); files = null; }
}
