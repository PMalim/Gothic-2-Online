using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace GothicOnline.Hosting;

public static unsafe class EntryPoint
{
    private const int StartWatch = 1, StartReload = 2;
    private static Server? server;
    private static IGamemode? gamemode;
    private static GamemodeContext? context;
    private static WeakReference? previousContext;
    private static ReloadWatcher? watcher;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static int Initialize(NativeApi* native, ManagedApi* managed, byte* assemblyPath, byte* typeName, int flags)
    {
        try
        {
            if (native == null || managed == null || native->Version != 4 || native->Size != sizeof(NativeApi)
                || managed->Version != 3 || managed->Size != sizeof(ManagedApi)) return -1;
            managed->Dispatch = &Dispatch;
            managed->Stop = &Stop;
            managed->InvokeFunction = &InvokeFunction;
            managed->FreeFunctionResult = &FreeFunctionResult;
            managed->ReferenceFunction = &ReferenceFunction;
            managed->Control = &Control;
            if (server is not null) throw new InvalidOperationException("C# gamemode is already running.");
            server = new Server(*native) { IsHotReload = (flags & StartReload) != 0 };
            string path = Path.GetFullPath(Marshal.PtrToStringUTF8((nint)assemblyPath) ?? throw new ArgumentException("Missing assembly path."));
            string name = Marshal.PtrToStringUTF8((nint)typeName) ?? throw new ArgumentException("Missing gamemode type.");
            if (!File.Exists(path)) throw new FileNotFoundException("Gamemode assembly does not exist.", path);
            bool hotReload = (flags & StartWatch) != 0;
            if (hotReload) (watcher ??= new ReloadWatcher(path)).Retarget(path);
            else { watcher?.Dispose(); watcher = null; }
            ReportPreviousVersion();
            // With hot reload the gamemode is read into memory: the DLL on disk stays unlocked and can be rebuilt.
            context = new GamemodeContext(path, inMemory: hotReload);
            Assembly assembly = context.LoadMain(path);
            context.ShareDependencies(assembly.GetCustomAttributes<SharedDependencyAttribute>().Select(a => a.AssemblyName));
            Type type = assembly.GetType(name, throwOnError: true)!;
            gamemode = Activator.CreateInstance(type) as IGamemode
                ?? throw new InvalidOperationException($"{name} must implement IGamemode and have a public parameterless constructor.");
            WatchUnhandledExceptions();
            // Only on the first start: waiting blocks the game thread, and during a hot reload players are
            // connected — a long wait would time them out.
            if (!server.IsHotReload) WaitForDebugger(server);
            gamemode.Start(server);
            server.Log($"Loaded {name} from {Path.GetFileName(path)}{(server.IsHotReload ? " (hot reload)" : "")}; PID {Environment.ProcessId}, game thread TID {server.Diagnostics.GameThreadId}{(System.Diagnostics.Debugger.IsAttached ? ", debugger attached" : "")}.");
            return 0;
        }
        catch (Exception error)
        {
            try { server?.Log($"Initialization failed: {error}"); } catch { }
            StopCore();
            return -1;
        }
    }

    // G2O_CSHARP_WAIT_DEBUGGER=<seconds> (or 1 = 60 s): pause before IGamemode.Start until a debugger attaches,
    // so breakpoints in Start are hit. The PID and the game thread TID are logged for "Attach to Process".
    private static void WaitForDebugger(Server server)
    {
        string? setting = Environment.GetEnvironmentVariable("G2O_CSHARP_WAIT_DEBUGGER");
        if (string.IsNullOrWhiteSpace(setting) || setting == "0" || System.Diagnostics.Debugger.IsAttached) return;
        int seconds = int.TryParse(setting, out int value) && value > 1 ? value : 60;
        server.Log($"Waiting up to {seconds} s for a debugger: Visual Studio > Debug > Attach to Process > PID {Environment.ProcessId} (code type: Managed (.NET Core) + Native).");
        var deadline = Environment.TickCount64 + seconds * 1000L;
        while (!System.Diagnostics.Debugger.IsAttached && Environment.TickCount64 < deadline) Thread.Sleep(100);
        server.Log(System.Diagnostics.Debugger.IsAttached ? "Debugger attached." : "No debugger attached; continuing.");
    }

    // Exceptions on thread-pool/background threads terminate the process; record them (with TID) first,
    // because the game thread log (Server.Log) cannot be used from another thread.
    private static bool watchingExceptions;
    private static void WatchUnhandledExceptions()
    {
        if (watchingExceptions) return;
        watchingExceptions = true;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => WriteCrashLog("Unhandled exception (process terminating)", e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) => WriteCrashLog("Unobserved task exception", e.Exception);
    }
    private static void WriteCrashLog(string title, object exception)
    {
        try
        {
            string text = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {title} on TID {NativeThread.CurrentId()} (managed {Environment.CurrentManagedThreadId}):{Environment.NewLine}{exception}{Environment.NewLine}";
            Console.Error.WriteLine("[C#] " + text);
            Directory.CreateDirectory("logs");
            File.AppendAllText(Path.Combine("logs", "csharp-errors.log"), text);
        }
        catch { }
    }

    // After a reload, the previous collectible context should be gone; a survivor means something
    // (static field, event, thread, timer) still references old gamemode code.
    private static void ReportPreviousVersion()
    {
        if (previousContext is null) return;
        for (int i = 0; i < 3 && previousContext.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        bool unloaded = !previousContext.IsAlive;
        if (server is not null) server.PreviousVersionUnloaded = unloaded;
        if (!unloaded)
            server?.Log("Hot reload: the previous gamemode version is still referenced and was not unloaded (memory leak). Check static fields, threads and external callbacks.");
        previousContext = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Control(int command)
    {
        try
        {
            switch (command)
            {
                case 0: return (server?.ReloadRequested ?? false) || (watcher?.TakeChange() ?? false) ? 1 : 0;
                case 1: watcher?.Dispose(); watcher = null; return 0;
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

    private sealed class GamemodeContext(string assemblyPath, bool inMemory) : AssemblyLoadContext(isCollectible: true)
    {
        private readonly AssemblyDependencyResolver resolver = new(assemblyPath);
        private HashSet<string> shared = [];
        internal Assembly LoadMain(string path) => LoadFile(path);
        internal void ShareDependencies(IEnumerable<string> names) => shared = new(names, StringComparer.OrdinalIgnoreCase);
        protected override Assembly? Load(AssemblyName name)
        {
            if (name.Name is { } sharedName && shared.Contains(sharedName)) return SharedDependencies.Load(name, resolver);
            // One shared contract even when a gamemode publishes its own copy.
            Assembly contract = typeof(IGamemode).Assembly;
            AssemblyName current = contract.GetName();
            if (name.Name == current.Name)
            {
                if (name.Version?.Major != current.Version?.Major || name.Version?.Minor != current.Version?.Minor)
                    throw new FileLoadException($"Gamemode references SDK {name.Version}, but the host has {current.Version}. Rebuild and redeploy the gamemode against this SDK.");
                return contract;
            }
            string? path = resolver.ResolveAssemblyToPath(name);
            return path is null ? null : LoadFile(path);
        }
        private Assembly LoadFile(string path)
        {
            if (!inMemory) return LoadFromAssemblyPath(path);
            // Read fully and close the file: the build can overwrite it while this version runs.
            using var assembly = new MemoryStream(File.ReadAllBytes(path));
            string symbols = Path.ChangeExtension(path, ".pdb");
            if (!File.Exists(symbols)) return LoadFromStream(assembly);
            using var pdb = new MemoryStream(File.ReadAllBytes(symbols));
            return LoadFromStream(assembly, pdb);
        }
        protected override nint LoadUnmanagedDll(string name)
        {
            string? path = resolver.ResolveUnmanagedDllToPath(name);
            return path is null ? 0 : LoadUnmanagedDllFromPath(path);
        }
    }

    /// <summary>
    /// [SharedDependency] assemblies live in the default context for the whole process, so their global
    /// registrations (ActivitySource, Meter, timers) do not keep a reloaded gamemode context alive.
    /// Their own dependencies are resolved from the directory of the gamemode that requested them.
    /// </summary>
    private static class SharedDependencies
    {
        private static readonly object gate = new();
        private static readonly Dictionary<string, Assembly> loaded = new(StringComparer.OrdinalIgnoreCase);
        private static AssemblyDependencyResolver? current;
        private static bool hooked;

        internal static Assembly? Load(AssemblyName name, AssemblyDependencyResolver resolver)
        {
            lock (gate)
            {
                current = resolver;
                if (!hooked) { AssemblyLoadContext.Default.Resolving += Resolve; hooked = true; }
                if (loaded.TryGetValue(name.Name!, out var existing))
                {
                    if (name.Version is not null && existing.GetName().Version < name.Version)
                        throw new FileLoadException($"Shared dependency {name.Name} {existing.GetName().Version} is already loaded; the gamemode needs {name.Version}. Restart the server to update it.");
                    return existing;
                }
                string? path = resolver.ResolveAssemblyToPath(name);
                if (path is null) return null;
                var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
                loaded[name.Name!] = assembly;
                return assembly;
            }
        }
        private static Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
        {
            lock (gate)
            {
                if (name.Name is not null && loaded.TryGetValue(name.Name, out var existing)) return existing;
                string? path = current?.ResolveAssemblyToPath(name);
                if (path is null) return null;
                var assembly = context.LoadFromAssemblyPath(path);
                if (name.Name is not null) loaded[name.Name] = assembly;
                return assembly;
            }
        }
    }

    /// <summary>
    /// Watches the gamemode directory for rebuilt DLLs. A reload is reported only after files have
    /// been quiet for 500 ms and the gamemode DLL can be read (the build has finished writing it).
    /// </summary>
    private sealed class ReloadWatcher : IDisposable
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
}
