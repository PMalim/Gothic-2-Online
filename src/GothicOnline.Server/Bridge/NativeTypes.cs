using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using GothicOnline.Scripting;

namespace GothicOnline;

internal enum ValueKind { Null, Bool, Integer, Float, String, Array, Table, Object, Blob, Function }

internal enum Operation { Call, Get, Set, Constant, Binding, Identity, CallValue, Compile, BlobBytes, GetClass, Entries, TypeInfo, Batch }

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
