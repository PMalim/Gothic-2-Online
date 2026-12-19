using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GothicOnline;

/// <summary>A process and SDK snapshot for monitoring memory, threads and pending work.</summary>
public sealed record DiagnosticsSnapshot(
    int ProcessId, int GameThreadId, int GameThreadManagedId, int ProcessThreads, bool DebuggerAttached, bool HotReload,
    long WorkingSetBytes, long ManagedHeapBytes, long TotalAllocatedBytes, int Gen0Collections, int Gen1Collections, int Gen2Collections,
    TimeSpan ProcessUptime, TimeSpan ServerClock, int EventGroups, int EventSubscriptions, int Timers, int PendingPosts, int KnownNpcs)
{
    public override string ToString()
    {
        static string Mb(long bytes) => (bytes / 1024.0 / 1024.0).ToString("F1", CultureInfo.InvariantCulture) + " MB";
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"PID {ProcessId}, game thread TID {GameThreadId} (managed {GameThreadManagedId}), process threads {ProcessThreads}, debugger {(DebuggerAttached ? "attached" : "detached")}{(HotReload ? ", hot reload" : "")}\n");
        text.Append(CultureInfo.InvariantCulture, $"Memory: working set {Mb(WorkingSetBytes)}, .NET heap {Mb(ManagedHeapBytes)}, total allocated {Mb(TotalAllocatedBytes)}, GC gen0/1/2 {Gen0Collections}/{Gen1Collections}/{Gen2Collections}\n");
        text.Append(CultureInfo.InvariantCulture, $"SDK: {EventSubscriptions} subscriptions across {EventGroups} G2O handlers, timers {Timers}, pending posts {PendingPosts}, known NPCs {KnownNpcs}, server clock {ServerClock:hh\\:mm\\:ss}, process uptime {ProcessUptime:d\\.hh\\:mm\\:ss}");
        return text.ToString();
    }
}
