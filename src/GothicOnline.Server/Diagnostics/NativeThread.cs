using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GothicOnline;

/// <summary>Operating-system thread id (what debuggers, top -H and /proc show), on Windows and Linux.</summary>
internal static partial class NativeThread
{
    internal static int CurrentId() => OperatingSystem.IsWindows() ? (int)GetCurrentThreadId()
        : OperatingSystem.IsLinux() ? gettid() : Environment.CurrentManagedThreadId;
    [LibraryImport("kernel32.dll")] private static partial uint GetCurrentThreadId();
    [LibraryImport("libc", EntryPoint = "gettid")] private static partial int gettid();
}
