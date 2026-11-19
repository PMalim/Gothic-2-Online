namespace GothicOnline;

/// <summary>
/// Funkcje C# widoczne w Squirrel (ScriptFunction, timery, handlery .nut) oraz <c>csharpCall</c> (token 0).
/// Squirrel trzyma token i licznik referencji; wynik wywołania żyje do <see cref="FreeResult"/>, wołanego przez moduł natywny.
/// </summary>
internal sealed unsafe class FunctionRegistry(Server server, NativeBridge bridge)
{
    /// <summary>Token zarezerwowany dla <c>csharpCall(nazwa, ...)</c> → <see cref="ScriptExportService"/>.</summary>
    private const long ExportsToken = 0;

    private sealed class Entry(CallbackValue callback)
    {
        internal CallbackValue Callback { get; } = callback;
        internal int References = 1;
    }
    private sealed record Result(ValueBuffer Buffer, object?[] Arguments, IDisposable? Lifetime);

    private readonly Dictionary<long, Entry> functions = [];
    private readonly Dictionary<nint, Result> results = [];
    private static long nextToken;

    internal long Register(CallbackValue callback)
    {
        server.CheckThread();
        long token = Interlocked.Increment(ref nextToken);
        functions.Add(token, new Entry(callback));
        return token;
    }

    internal int Reference(long token, int delta)
    {
        if (server.IsDisposed) return -1;
        server.CheckThread();
        if (!functions.TryGetValue(token, out var entry) || (delta != 1 && delta != -1)) return -1;
        entry.References += delta;
        if (entry.References == 0) functions.Remove(token);
        return 0;
    }

    /// <summary>Wywołanie funkcji z Squirrel. Status -1 = błąd; wtedy wynik jest tekstem błędu dla Squirrel.</summary>
    internal int Invoke(long token, NativeValue* input, int count, NativeValue** result)
    {
        server.CheckThread();
        *result = null;
        object?[] arguments = new object?[count];
        CallbackOutput output;
        int status = 0;
        try
        {
            for (int i = 0; i < count; i++) arguments[i] = bridge.Read(input[i]);
            if (token == ExportsToken)
            {
                // csharpCall(name, ...) from Squirrel: [ScriptExport] methods. Errors become clean Squirrel errors.
                try { output = new CallbackOutput(server.Exports.Invoke(arguments)); }
                catch (Exception error) when (error is not OutOfMemoryException)
                {
                    output = new CallbackOutput(error.Message);
                    status = -1;
                }
            }
            else
            {
                if (!functions.TryGetValue(token, out var entry)) throw new ObjectDisposedException("Script function");
                output = entry.Callback.Invoke(arguments);
            }
        }
        catch (Exception error) { output = new CallbackOutput(error.ToString()); status = -1; }
        var buffer = ValueBuffer.Rent(server);
        try
        {
            NativeValue* values = buffer.Values([output.Value]);
            results.Add((nint)values, new Result(buffer, arguments, output.Lifetime));
            *result = values;
            return status;
        }
        catch
        {
            buffer.Dispose(); output.Lifetime?.Dispose();
            foreach (var argument in arguments) BridgeValues.Release(argument);
            throw;
        }
    }

    internal void FreeResult(NativeValue* pointer)
    {
        if (!results.Remove((nint)pointer, out var result)) return;
        result.Buffer.Dispose(); result.Lifetime?.Dispose();
        foreach (var argument in result.Arguments) BridgeValues.Release(argument);
    }

    internal void Clear()
    {
        foreach (nint pointer in results.Keys.ToArray()) FreeResult((NativeValue*)pointer);
        functions.Clear();
    }
}
