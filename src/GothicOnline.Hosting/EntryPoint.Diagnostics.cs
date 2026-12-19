namespace GothicOnline.Hosting;

public static unsafe partial class EntryPoint
{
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
}
