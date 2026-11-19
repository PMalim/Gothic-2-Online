using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>Konwersja i zwalnianie wartości odczytanych z mostu (<see cref="NativeBridge.Read"/>).</summary>
internal static class BridgeValues
{
    /// <summary>
    /// Ścisła konwersja: liczby całkowite są zawężane z kontrolą zakresu, double → float tylko dla wartości skończonych.
    /// Niejawne zamiany string/bool/liczba są wyłączone.
    /// </summary>
    internal static T Convert<T>(object? value)
    {
        if (value is T result) return result;
        if (value is null)
        {
            if (default(T) is null) return default!;
            throw new GothicApiContractException($"G2O returned null; expected {typeof(T).Name}.");
        }
        Type target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        try
        {
            object? converted = value switch
            {
                long number when target == typeof(int) => (object)checked((int)number),
                long number when target == typeof(uint) => (object)checked((uint)number),
                long number when target == typeof(short) => (object)checked((short)number),
                long number when target == typeof(ushort) => (object)checked((ushort)number),
                long number when target == typeof(byte) => (object)checked((byte)number),
                long number when target == typeof(sbyte) => (object)checked((sbyte)number),
                long number when target == typeof(ulong) => (object)checked((ulong)number),
                double number when target == typeof(float) && double.IsFinite(number) && number >= -float.MaxValue && number <= float.MaxValue => (object)(float)number,
                _ => null
            };
            if (converted is not null) return (T)converted;
        }
        catch (OverflowException error) { throw new GothicApiContractException($"G2O integer {value} does not fit {target.Name}.", error); }
        throw new GothicApiContractException($"G2O returned {value.GetType().Name}; expected {typeof(T).Name}. Implicit string/bool/number coercion is disabled.");
    }

    /// <summary>Zwalnia referencje Squirrel w odczytanej wartości (GameObject, także w tablicach).</summary>
    internal static void Release(object? value)
    {
        if (value is GameObject instance) instance.Dispose();
        else if (value is object?[] array) foreach (var item in array) Release(item);
    }
}
