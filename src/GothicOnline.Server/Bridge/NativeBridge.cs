using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>
/// Wywołania modułu natywnego (g2o-csharp): operacje na Squirrel, odczyt wyników, referencje obiektów,
/// handlery zdarzeń G2O i log. Tylko wątek gry — poza <see cref="Release"/>, które z innych wątków kolejkuje zwolnienie.
/// </summary>
internal sealed unsafe class NativeBridge(Server server, NativeApi api)
{
    private readonly ConcurrentQueue<long> releases = new();
    private readonly object releaseLock = new();
    private bool closed;

    /// <summary>Bufory argumentów wielokrotnego użytku (<see cref="ValueBuffer.Rent"/>).</summary>
    internal Stack<ValueBuffer> BufferPool { get; } = new();

    internal object? Invoke(Operation operation, long target, string? name, object?[] arguments)
    {
        server.CheckThread();
        DrainReleases();
        using var buffer = ValueBuffer.Rent(server);
        NativeValue result = default;
        try
        {
            int status = api.Invoke(operation, target, name is null ? null : buffer.Text(name), buffer.Values(arguments), arguments.Length, &result);
            if (status != 0)
                throw new GothicApiException(result.Kind == ValueKind.String ? ReadText(result) : "Native G2O call failed.");
            return Read(result);
        }
        finally { api.FreeValue(&result); }
    }

    /// <summary>Wartość natywna → long, double, bool, string, byte[], object?[] albo <see cref="GameObject"/> (z własną referencją).</summary>
    internal object? Read(NativeValue value)
    {
        switch (value.Kind)
        {
            case ValueKind.Null: return null;
            case ValueKind.Bool: return value.Integer != 0;
            case ValueKind.Integer: return value.Integer;
            case ValueKind.Float: return value.Number;
            case ValueKind.String: return ReadText(value);
            case ValueKind.Blob:
                byte[] bytes = new byte[value.Length];
                new ReadOnlySpan<byte>(value.Data, value.Length).CopyTo(bytes);
                return bytes;
            case ValueKind.Array:
            {
                object?[] array = new object?[value.Length];
                for (int i = 0; i < array.Length; i++) array[i] = Read(((NativeValue*)value.Data)[i]);
                return array;
            }
            case ValueKind.Object:
                if (api.Reference(value.Integer, 1) != 0) throw new InvalidOperationException("Cannot retain Squirrel object.");
                return new GameObject(server, value.Integer);
            default: throw new InvalidOperationException($"Unsupported bridge result kind {value.Kind}.");
        }
    }

    private static string ReadText(NativeValue value) => Marshal.PtrToStringUTF8((nint)value.Data, value.Length);

    internal void Log(string message)
    {
        using var buffer = ValueBuffer.Rent(server);
        api.Log(buffer.Text(message));
    }

    /// <summary>Rejestruje handler G2O, który przekazuje zdarzenie do C# z danym tokenem; opcjonalnie z filtrem w C++.</summary>
    internal void Subscribe(string eventName, long token, int priority, int shape, long[]? filterIds, int throttleMs)
    {
        using (var buffer = ValueBuffer.Rent(server))
        {
            if (api.Subscribe(buffer.Text(eventName), token, priority, shape) != 0)
                throw new InvalidOperationException($"Cannot subscribe to G2O event '{eventName}'. Verify the event exists on this server version.");
        }
        if (filterIds is null) return;
        int status;
        fixed (long* ids = filterIds) status = api.SetFilter(token, ids, filterIds.Length, throttleMs);
        if (status == 0) return;
        api.Unsubscribe(token);
        throw new InvalidOperationException($"Cannot set the native filter for '{eventName}'.");
    }

    internal bool Unsubscribe(long token) => api.Unsubscribe(token) == 0;

    /// <summary>Zwalnia referencję Squirrel. Z innego wątku (np. finalizator) — przy najbliższym wywołaniu na wątku gry.</summary>
    internal void Release(long handle)
    {
        lock (releaseLock)
        {
            if (closed) return;
            if (server.IsGameThread) api.Reference(handle, -1);
            else releases.Enqueue(handle);
        }
    }

    internal void DrainReleases()
    {
        while (releases.TryDequeue(out long handle)) api.Reference(handle, -1);
    }

    /// <summary>Koniec sesji: zwalnia zaległe referencje i bufory; kolejne zwolnienia są ignorowane.</summary>
    internal void Close()
    {
        lock (releaseLock)
        {
            DrainReleases();
            closed = true;
        }
        while (BufferPool.TryPop(out var buffer)) buffer.Release();
    }
}
