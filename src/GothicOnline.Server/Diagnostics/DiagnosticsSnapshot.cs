using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GothicOnline;

/// <summary>Migawka stanu procesu i SDK, do logu lub porównania w czasie (wycieki, rosnące kolejki).</summary>
public sealed record DiagnosticsSnapshot(
    int ProcessId, int GameThreadId, int GameThreadManagedId, int ProcessThreads, bool DebuggerAttached, bool HotReload,
    long WorkingSetBytes, long ManagedHeapBytes, long TotalAllocatedBytes, int Gen0Collections, int Gen1Collections, int Gen2Collections,
    TimeSpan ProcessUptime, TimeSpan ServerClock, int EventGroups, int EventSubscriptions, int Timers, int PendingPosts, int KnownNpcs)
{
    public override string ToString()
    {
        static string Mb(long bytes) => (bytes / 1024.0 / 1024.0).ToString("F1", CultureInfo.InvariantCulture) + " MB";
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"PID {ProcessId}, wątek gry TID {GameThreadId} (managed {GameThreadManagedId}), wątków w procesie {ProcessThreads}, debugger {(DebuggerAttached ? "podłączony" : "brak")}{(HotReload ? ", hot-reload" : "")}\n");
        text.Append(CultureInfo.InvariantCulture, $"Pamięć: working set {Mb(WorkingSetBytes)}, sterta .NET {Mb(ManagedHeapBytes)}, zaalokowano łącznie {Mb(TotalAllocatedBytes)}, GC gen0/1/2 {Gen0Collections}/{Gen1Collections}/{Gen2Collections}\n");
        text.Append(CultureInfo.InvariantCulture, $"SDK: zdarzenia {EventSubscriptions} subskrypcji w {EventGroups} handlerach G2O, timery {Timers}, zaległe Post {PendingPosts}, NPC {KnownNpcs}, zegar {ServerClock:hh\\:mm\\:ss}, proces {ProcessUptime:d\\.hh\\:mm\\:ss}");
        return text.ToString();
    }
}
