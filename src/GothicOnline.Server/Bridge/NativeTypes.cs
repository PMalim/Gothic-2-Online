using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using GothicOnline.Scripting;

namespace GothicOnline;

internal enum ValueKind { Null, Bool, Integer, Float, String, Array, Table, Object, Blob, Function }

internal enum Operation { Call, Get, Set, Constant, Binding, Identity, CallValue, Compile, BlobBytes, GetClass, Entries, TypeInfo, Batch, Snapshot, HasFunction }

internal enum SnapshotKind { Characters, Npcs }

[Flags]
internal enum SnapshotFlags { HasPosition = 1, HasHealth = 2, Spawned = 4, Dead = 8 }

// Keep this layout in sync with SnapshotRow in src/Native/bridge.h.
[StructLayout(LayoutKind.Sequential, Size = 44)]
internal struct NativeSnapshotRow
{
    internal int EntityId;
    internal SnapshotFlags Flags;
    internal int Health;
    internal int MaxHealth;
    internal int ModeOrVirtualWorld;
    internal int Host;
    internal int PendingActions;
    internal int WorldIndex;
    internal float X, Y, Z;

    internal bool Exists => (Flags & (SnapshotFlags.HasPosition | SnapshotFlags.HasHealth)) == (SnapshotFlags.HasPosition | SnapshotFlags.HasHealth);
    internal bool IsDead => (Flags & SnapshotFlags.Dead) != 0;
    internal bool IsSpawned => (Flags & SnapshotFlags.Spawned) != 0;
    internal Position Position => (Flags & SnapshotFlags.HasPosition) != 0 ? new Position(X, Y, Z) : default;
}

[StructLayout(LayoutKind.Explicit, Size = 32)]
internal unsafe struct NativeValue
{
    [FieldOffset(0)] public ValueKind Kind;
    [FieldOffset(4)] public int Length;
    [FieldOffset(8)] public long Integer;
    [FieldOffset(16)] public double Number;
    [FieldOffset(24)] public void* Data;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeApi
{
    public int Size;
    public int Version;
    public delegate* unmanaged[Cdecl]<Operation, long, byte*, NativeValue*, int, NativeValue*, int> Invoke;
    public delegate* unmanaged[Cdecl]<NativeValue*, void> FreeValue;
    public delegate* unmanaged[Cdecl]<long, int, int> Reference;
    public delegate* unmanaged[Cdecl]<byte*, long, int, int, int> Subscribe; // event, token, priority, argument shape
    public delegate* unmanaged[Cdecl]<long, int> Unsubscribe;
    public delegate* unmanaged[Cdecl]<byte*, void> Log;
    public delegate* unmanaged[Cdecl]<long, long*, int, int, int> SetFilter; // ABI 4: token, ids, count, throttle ms
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ManagedApi
{
    public int Size;
    public int Version;
    public delegate* unmanaged[Cdecl]<long, NativeValue*, int, int> Dispatch;
    public delegate* unmanaged[Cdecl]<void> Stop;
    public delegate* unmanaged[Cdecl]<long, NativeValue*, int, NativeValue**, int> InvokeFunction;
    public delegate* unmanaged[Cdecl]<NativeValue*, void> FreeFunctionResult;
    public delegate* unmanaged[Cdecl]<long, int, int> ReferenceFunction;
    public delegate* unmanaged[Cdecl]<int, int> Control; // hot reload: 0 = poll, 1 = stop watching
}
