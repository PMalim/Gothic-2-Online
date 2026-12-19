using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GothicOnline;

/// <summary>Server snapshots, logging and process dumps for debugging.</summary>
public sealed class ServerDiagnostics
{
    private readonly Server server;
    internal ServerDiagnostics(Server server) => this.server = server;

    /// <summary>Operating-system thread ID of the game thread, as shown in the Visual Studio Threads window.</summary>
    public int GameThreadId => server.GameThreadOsId;
    /// <summary>
    /// Indicates whether the previous game mode unloaded after a reload or restart.
    /// False means an outstanding reference retained it. Null indicates the first startup.
    /// </summary>
    public bool? PreviousVersionUnloaded => server.PreviousVersionUnloaded;

    public DiagnosticsSnapshot Snapshot()
    {
        server.CheckThread();
        using var process = Process.GetCurrentProcess();
        var (groups, subscriptions) = server.EventRouter.Counts;
        return new DiagnosticsSnapshot(
            Environment.ProcessId, server.GameThreadOsId, Environment.CurrentManagedThreadId, process.Threads.Count, Debugger.IsAttached, server.IsHotReload,
            process.WorkingSet64, GC.GetTotalMemory(false), GC.GetTotalAllocatedBytes(), GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2),
            DateTime.Now - process.StartTime, server.Clock.Elapsed, groups, subscriptions, server.Timers.Count, server.Queue.Count, server.Npcs.Count);
    }

    /// <summary>Writes a diagnostic snapshot to the server log.</summary>
    public void LogSnapshot()
    {
        foreach (string line in Snapshot().ToString().Split('\n')) server.Log("[diag] " + line);
    }

    /// <summary>
    /// Writes a full process dump. In Visual Studio, use Debug with Mixed for native and managed stacks
    /// or Debug Managed Memory for the .NET heap.
    /// The default path is under <c>dumps/</c> in the server directory. The process pauses while the dump is written.
    /// </summary>
    public string WriteDump(string? path = null)
    {
        server.CheckThread();
        path = Path.GetFullPath(path ?? Path.Combine("dumps", $"csharp-{DateTime.Now:yyyyMMdd-HHmmss}.dmp"));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!OperatingSystem.IsWindows()) return WriteDumpWithCreatedump(path);
        using var file = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        using var process = Process.GetCurrentProcess();
        const int type = 0x2 /* FullMemory */ | 0x4 /* HandleData */ | 0x800 /* FullMemoryInfo */ | 0x1000 /* ThreadInfo */ | 0x40000 /* IgnoreInaccessibleMemory */;
        if (!MiniDumpWriteDump(process.Handle, (uint)Environment.ProcessId, file.SafeFileHandle, type, 0, 0, 0))
            throw new IOException($"MiniDumpWriteDump failed (Win32 error {Marshal.GetLastPInvokeError()}).");
        server.Log($"[diag] Memory dump: {path} ({file.Length / 1024 / 1024} MB).");
        return path;
    }

    // Linux: createdump ships with every .NET runtime and writes a full ELF core readable by Visual Studio,
    // dotnet-dump analyze and lldb + SOS. It attaches with ptrace, so containers may need SYS_PTRACE.
    private string WriteDumpWithCreatedump(string path)
    {
        string tool = Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "createdump");
        if (!File.Exists(tool)) throw new PlatformNotSupportedException($"createdump not found in the .NET runtime directory ({tool}).");
        var start = new ProcessStartInfo(tool) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string argument in new[] { "--full", "-f", path, Environment.ProcessId.ToString(CultureInfo.InvariantCulture) }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("Cannot start createdump.");
        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0 || !File.Exists(path)) throw new IOException($"createdump failed ({process.ExitCode}): {output.Trim()}");
        server.Log($"[diag] Memory dump: {path} ({new FileInfo(path).Length / 1024 / 1024} MB).");
        return path;
    }

    [DllImport("dbghelp.dll", SetLastError = true)]
    private static extern bool MiniDumpWriteDump(nint process, uint processId, SafeFileHandle file, int type, nint exception, nint userStream, nint callback);
}
