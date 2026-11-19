using System.Collections;
using GothicOnline.Scripting;

namespace GothicOnline.Api;

/// <summary>Closed representation of values in APIs documented as 'any' or heterogeneous arrays.</summary>
public readonly struct ScriptValue : IEquatable<ScriptValue>, IDisposable
{
    internal object? Value { get; }
    internal ScriptValue(object? value) => Value = value;
    public bool IsNull => Value is null;
    public bool Boolean => Value is bool value ? value : throw Wrong("bool");
    public long Integer => Value switch { long value => value, int value => value, _ => throw Wrong("int") };
    public double Number => Value switch { double value => value, float value => value, _ => throw Wrong("float") };
    public string Text => Value as string ?? throw Wrong("string");
    public IReadOnlyList<ScriptValue> Array => Value as ScriptValue[] ?? throw Wrong("array");
    public ScriptTable Table => Value as ScriptTable ?? throw Wrong("table");
    public NativeObject Instance => Value as NativeObject ?? throw Wrong("instance");
    public ScriptFunction Function => Value as ScriptFunction ?? throw Wrong("function");
    public ScriptClass Class => Value as ScriptClass ?? throw Wrong("class");
    public Blob Blob => Value as Blob ?? throw Wrong("blob");
    public static ScriptValue Null => default;
    public static ScriptValue FromArray(params ScriptValue[] values) => new(values);
    public static implicit operator ScriptValue(bool value) => new(value);
    public static implicit operator ScriptValue(int value) => new((long)value);
    public static implicit operator ScriptValue(long value) => new(value);
    public static implicit operator ScriptValue(float value) => new((double)value);
    public static implicit operator ScriptValue(double value) => new(value);
    public static implicit operator ScriptValue(string? value) => new(value);
    public static implicit operator ScriptValue(NativeObject value) => new(value);
    public bool Equals(ScriptValue other) => Equals(Value, other.Value);
    public override bool Equals(object? value) => value is ScriptValue other && Equals(other);
    public override int GetHashCode() => Value?.GetHashCode() ?? 0;
    public override string ToString() => Value?.ToString() ?? "null";
    private GothicApiContractException Wrong(string type) => new($"Script value is {Value?.GetType().Name ?? "null"}; expected {type}.");
    public void Dispose()
    {
        if (Value is IDisposable disposable) disposable.Dispose();
        else if (Value is ScriptValue[] values) foreach (var value in values) value.Dispose();
    }
}
