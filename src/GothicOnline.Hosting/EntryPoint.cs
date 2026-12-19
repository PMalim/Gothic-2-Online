using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GothicOnline.Hosting;

public static unsafe partial class EntryPoint
{
    private const int StartWatch = 1, StartReload = 2;
    private static Server? server;
    private static IGamemode? gamemode;
    private static GamemodeContext? context;
    private static WeakReference? previousContext;
    private static ReloadWatcher? watcher;
    private static GamemodePackage? lastGoodPackage;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static int Initialize(NativeApi* native, ManagedApi* managed, byte* assemblyPath, byte* typeName, int flags)
    {
        if (native == null || native->Size != sizeof(NativeApi) || managed == null) return -1;
        if (native->Version is not (4 or 5 or 6) || managed->Version != 3 || managed->Size != sizeof(ManagedApi))
        {
            LogStartFailure(*native, $"Incompatible bridge ABI. Native {native->Version}, managed {managed->Version}. Use modules from the same package.");
            return -1;
        }
        bool reload = (flags & StartReload) != 0;
        bool hotReload = (flags & StartWatch) != 0;
        try
        {
            managed->Dispatch = &Dispatch;
            managed->Stop = &Stop;
            managed->InvokeFunction = &InvokeFunction;
            managed->FreeFunctionResult = &FreeFunctionResult;
            managed->ReferenceFunction = &ReferenceFunction;
            managed->Control = &Control;
            if (server is not null) throw new InvalidOperationException("C# gamemode is already running.");
            string path = Path.GetFullPath(Marshal.PtrToStringUTF8((nint)assemblyPath) ?? throw new ArgumentException("Missing assembly path."));
            string name = Marshal.PtrToStringUTF8((nint)typeName) ?? throw new ArgumentException("Missing gamemode type.");
            if (hotReload) (watcher ??= new ReloadWatcher(path)).Retarget(path);
            else ReleaseHotReload();
            string directory = Path.GetDirectoryName(path)!;
            if (TryStartGamemode(*native, path, directory, name, reload, hotReload, capture: hotReload, out var candidate))
            {
                lastGoodPackage?.Dispose();
                lastGoodPackage = candidate;
                return 0;
            }
            if (reload && lastGoodPackage is { } good
                && TryStartGamemode(*native, good.AssemblyPath, directory, name, reload: true, hotReload: true, capture: false, out _))
            {
                server!.Log("Hot reload: restored the last working gamemode package.");
                return 0;
            }
        }
        catch (Exception error)
        {
            LogStartFailure(*native, $"Initialization failed: {error}");
            StopCore();
        }
        return -1;
    }

    [MethodImpl(MethodImplOptions.NoInlining)] // Let the failed candidate's exception leave the stack before testing for unload.
    private static bool TryStartGamemode(NativeApi native, string path, string directory, string name, bool reload, bool hotReload, bool capture,
        out GamemodePackage? candidate)
    {
        candidate = null;
        try
        {
            if (capture) candidate = GamemodePackage.Capture(path);
            StartGamemode(native, candidate?.AssemblyPath ?? path, directory, name, reload, hotReload);
            return true;
        }
        catch (Exception error)
        {
            LogStartFailure(native, $"Initialization failed: {error}");
            StopCore();
            candidate?.Dispose();
            candidate = null;
            return false;
        }
    }

    private static void StartGamemode(NativeApi native, string path, string directory, string name, bool reload, bool hotReload)
    {
        server = new Server(native, directory) { IsHotReload = reload };
        server.ReportCompatibility();
        ReportPreviousVersion();
        context = new GamemodeContext(path, inMemory: hotReload);
        Assembly assembly = context.LoadMain(path);
        context.ShareDependencies(assembly.GetCustomAttributes<SharedDependencyAttribute>().Select(a => a.AssemblyName));
        Type type = assembly.GetType(name, throwOnError: true)!;
        gamemode = Activator.CreateInstance(type) as IGamemode
            ?? throw new InvalidOperationException($"{name} must implement IGamemode and have a public parameterless constructor.");
        WatchUnhandledExceptions();
        if (!reload) WaitForDebugger(server);
        gamemode.Start(server);
        server.Log($"Loaded {name} from {Path.GetFileName(path)}{(reload ? " (hot reload)" : "")}; PID {Environment.ProcessId}, game thread TID {server.Diagnostics.GameThreadId}{(System.Diagnostics.Debugger.IsAttached ? ", debugger attached" : "")}.");
    }

    private static void LogStartFailure(NativeApi native, string message)
    {
        try
        {
            if (server is not null) server.Log(message);
            else if (native.Log != null)
            {
                nint text = Marshal.StringToCoTaskMemUTF8("[C#] " + message);
                try { native.Log((byte*)text); }
                finally { Marshal.FreeCoTaskMem(text); }
            }
        }
        catch { }
    }

    private static void ReleaseHotReload()
    {
        watcher?.Dispose();
        watcher = null;
        lastGoodPackage?.Dispose();
        lastGoodPackage = null;
    }

    private static void StopCore()
    {
        try { gamemode?.Stop(); }
        catch (Exception error) { try { server?.Log($"Stop failed: {error}"); } catch { } }
        finally
        {
            gamemode = null;
            try { server?.Dispose(); }
            catch (Exception error) { try { server?.Log($"Dispose failed: {error}"); } catch { } }
            server = null;
            Unload();
        }
    }
    [MethodImpl(MethodImplOptions.NoInlining)] // keep the context reference out of the caller's frame
    private static void Unload()
    {
        if (context is null) return;
        previousContext = new WeakReference(context);
        try { context.Unload(); } catch { }
        context = null;
    }
}
