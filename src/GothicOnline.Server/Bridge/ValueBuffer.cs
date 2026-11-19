using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>
/// Native memory for one bridge call. Buffers are pooled per server and use a bump allocator over a
/// reusable block, so a typical call allocates nothing. Nested calls (callbacks into C# during a call)
/// rent separate buffers. Not thread-safe: used only on the server thread.
/// </summary>
internal sealed unsafe class ValueBuffer : IDisposable
{
    private const int BlockSize = 4096;
    private readonly Server server;
    private byte* block;
    private int used;
    private List<nint>? overflow;
    private List<long>? functionLeases;
    private bool rented;
    private ValueBuffer(Server server) => this.server = server;

    internal static ValueBuffer Rent(Server server)
    {
        ValueBuffer buffer = server.Bridge.BufferPool.Count > 0 ? server.Bridge.BufferPool.Pop() : new ValueBuffer(server);
        buffer.rented = true;
        return buffer;
    }

    internal byte* Text(string text)
    {
        int length = Encoding.UTF8.GetByteCount(text);
        byte* memory = (byte*)Allocate(length + 1);
        Encoding.UTF8.GetBytes(text, new Span<byte>(memory, length));
        memory[length] = 0;
        return memory;
    }

    internal NativeValue* Values(IReadOnlyList<object?> values, int depth = 0)
    {
        if (depth > 32) throw new ArgumentException("Value nesting exceeds 32 levels.");
        var memory = (NativeValue*)Allocate(checked(values.Count * sizeof(NativeValue)));
        for (int i = 0; i < values.Count; i++) memory[i] = Value(values[i], depth);
        return memory;
    }

    private void* Allocate(int size)
    {
        size = (Math.Max(size, 1) + 7) & ~7; // keep NativeValue 8-byte aligned
        if (block == null) block = (byte*)NativeMemory.AlignedAlloc(BlockSize, 8);
        if (used + size <= BlockSize)
        {
            void* slot = block + used;
            used += size;
            return slot;
        }
        // Rare large payloads (long strings, blobs, big arrays) get their own allocation.
        void* memory = NativeMemory.Alloc((nuint)size);
        if (memory == null) throw new OutOfMemoryException();
        (overflow ??= []).Add((nint)memory);
        return memory;
    }

    private NativeValue Value(object? value, int depth)
    {
        switch (value)
        {
            case null: return default;
            case bool flag: return new() { Kind = ValueKind.Bool, Integer = flag ? 1 : 0 };
            case string text: return new() { Kind = ValueKind.String, Length = Encoding.UTF8.GetByteCount(text), Data = Text(text) };
            case int integer32: return new() { Kind = ValueKind.Integer, Integer = integer32 };
            case long integer64: return new() { Kind = ValueKind.Integer, Integer = integer64 };
            case sbyte or byte or short or ushort or uint or ulong:
                return new() { Kind = ValueKind.Integer, Integer = Convert.ToInt64(value) };
            case float or double:
                double number = Convert.ToDouble(value);
                if (!double.IsFinite(number)) throw new ArgumentOutOfRangeException(nameof(value), "Expected a finite number.");
                return new() { Kind = ValueKind.Float, Number = number };
            case Enum:
                throw new ArgumentException("Enums must be mapped to G2O constants. Use the typed SDK, or pass an explicit native integer to Scripting.Call.");
            case GameObject instance:
                return new() { Kind = ValueKind.Object, Integer = instance.GetHandle(server) };
            case BlobPayload blob:
            {
                void* memory = Allocate(blob.Bytes.Length);
                blob.Bytes.CopyTo(new Span<byte>(memory, blob.Bytes.Length));
                return new() { Kind = ValueKind.Blob, Length = blob.Bytes.Length, Data = memory };
            }
            case CallbackValue callback:
                long token = server.Functions.Register(callback);
                (functionLeases ??= []).Add(token);
                return new() { Kind = ValueKind.Function, Integer = token };
            case object?[] array:
                // Fast path (deferred calls, argument lists): no copy into a List.
                return new() { Kind = ValueKind.Array, Length = array.Length, Data = Values(array, depth + 1) };
            case IDictionary table:
            {
                List<object?> entries = [];
                foreach (DictionaryEntry entry in table) { entries.Add(entry.Key); entries.Add(entry.Value); }
                return new() { Kind = ValueKind.Table, Length = entries.Count, Data = Values(entries, depth + 1) };
            }
            case IEnumerable sequence:
            {
                List<object?> items = [];
                foreach (object? item in sequence)
                {
                    if (items.Count >= 100000) throw new ArgumentException("Array exceeds 100000 elements.");
                    items.Add(item);
                }
                return new() { Kind = ValueKind.Array, Length = items.Count, Data = Values(items, depth + 1) };
            }
            default: throw new ArgumentException($"Unsupported G2O argument type: {value.GetType().FullName}.");
        }
    }

    public void Dispose()
    {
        if (!rented) return;
        rented = false;
        if (functionLeases is { Count: > 0 })
        {
            foreach (long token in functionLeases) server.Functions.Reference(token, -1);
            functionLeases.Clear();
        }
        if (overflow is { Count: > 0 })
        {
            foreach (nint memory in overflow) NativeMemory.Free((void*)memory);
            overflow.Clear();
        }
        used = 0;
        if (server.IsDisposed || server.Bridge.BufferPool.Count >= 32) Release();
        else server.Bridge.BufferPool.Push(this);
    }
    /// <summary>Frees the reusable block; called when the buffer leaves the pool.</summary>
    internal void Release()
    {
        if (block != null) { NativeMemory.AlignedFree(block); block = null; }
    }
}
