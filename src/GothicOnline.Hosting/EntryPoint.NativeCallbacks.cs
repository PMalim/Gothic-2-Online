using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GothicOnline.Hosting;

public static unsafe partial class EntryPoint
{
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Control(int command)
    {
        try
        {
            switch (command)
            {
                case 0: return (server?.ReloadRequested ?? false) || (watcher?.TakeChange() ?? false) ? 1 : 0;
                case 1: ReleaseHotReload(); return 0;
                case 2: if (server is null) return -1; server.Diagnostics.LogSnapshot(); return 0;   // csharpDiagnostics()
                case 3: if (server is null) return -1; server.Diagnostics.WriteDump(); return 0;     // csharpDump()
                default: return -1;
            }
        }
        catch { return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Dispatch(long token, NativeValue* values, int count)
    {
        try { server?.EventRouter.Dispatch(token, values, count); return 0; }
        catch (Exception error)
        {
            try { server?.Log($"Dispatch failed: {error}"); } catch { }
            return -1;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Stop() => StopCore();

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int InvokeFunction(long token, NativeValue* input, int count, NativeValue** result)
    {
        try { return server is null ? -1 : server.Functions.Invoke(token, input, count, result); }
        catch { *result = null; return -1; }
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void FreeFunctionResult(NativeValue* result) { try { server?.Functions.FreeResult(result); } catch { } }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReferenceFunction(long token, int delta) { try { return server?.Functions.Reference(token, delta) ?? -1; } catch { return -1; } }
}
