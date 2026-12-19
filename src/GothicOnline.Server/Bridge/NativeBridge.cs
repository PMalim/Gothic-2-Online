using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>
/// Calls the native module for Squirrel operations, object references, G2O events and logging.
/// Calls run on the game thread. <see cref="Release"/> can queue releases from other threads.
/// </summary>
internal sealed unsafe class NativeBridge(Server server, NativeApi api)
{
    private readonly ConcurrentQueue<long> releases = new();
    private readonly object releaseLock = new();
    private bool closed;

    /// <summary>Reusable argument buffers for <see cref="ValueBuffer.Rent"/>.</summary>
    internal Stack<ValueBuffer> BufferPool { get; } = new();
    internal bool SupportsBufferedSnapshots => api.Version >= 5;

    internal WorldName[] ReadSnapshot(SnapshotKind kind, ReadOnlySpan<int> columns, Span<NativeSnapshotRow> rows)
    {
        server.CheckThread();
        DrainReleases();
        NativeValue result = default;
        try
        {
            fixed (int* columnData = columns)
            fixed (NativeSnapshotRow* rowData = rows)
            {
                // These blobs are borrowed for this call. The native module fills rowData in place.
                NativeValue* args = stackalloc NativeValue[2];
                args[0] = new() { Kind = ValueKind.Blob, Length = checked(columns.Length * sizeof(int)), Data = columnData };
                args[1] = new() { Kind = ValueKind.Blob, Length = checked(rows.Length * sizeof(NativeSnapshotRow)), Data = rowData };
                if (api.Invoke(Operation.Snapshot, (long)kind, null, args, 2, &result) != 0)
                    throw new GothicApiException(result.Kind == ValueKind.String ? ReadText(result) : "Native snapshot failed.");
            }
            if (result.Kind != ValueKind.Array || result.Length < 0 || result.Length > rows.Length)
                throw new GothicApiContractException("Native snapshot returned an invalid world table.");
            if (result.Length == 0) return [];
            var worlds = new WorldName[result.Length];
            var values = (NativeValue*)result.Data;
            for (int i = 0; i < worlds.Length; i++)
            {
                if (values[i].Kind != ValueKind.String)
                    throw new GothicApiContractException("Native snapshot returned an invalid world name.");
                worlds[i] = new WorldName(ReadText(values[i]));
            }
            return worlds;
        }
        finally { api.FreeValue(&result); }
    }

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

    /// <summary>Converts a native value to a managed value or a <see cref="GameObject"/> that owns its reference.</summary>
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

    /// <summary>Registers a G2O event handler for the given token, with optional native filtering.</summary>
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

    /// <summary>Releases a Squirrel reference on the game thread or queues it from a background thread.</summary>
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

    /// <summary>Frees pending references and buffers at the end of the session.</summary>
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
