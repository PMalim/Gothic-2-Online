using System.Globalization;
using System.Runtime.CompilerServices;

namespace GothicOnline;

internal static class Validate
{
    internal static string Text(string value, [CallerArgumentExpression(nameof(value))] string? name = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, name);
        if (value.Contains('\0')) throw new ArgumentException("Embedded NUL is not allowed in names.", name);
        return value;
    }
    internal static string Identifier(string value)
    {
        Text(value);
        if (value.Any(c => !(char.IsAsciiLetterOrDigit(c) || c == '_')))
            throw new ArgumentException("A Gothic identifier may contain ASCII letters, digits and underscores.", nameof(value));
        return value.ToUpperInvariant();
    }
    internal static void Range(int value, int min, int max, [CallerArgumentExpression(nameof(value))] string? name = null)
    {
        if (value < min || value > max) throw new ArgumentOutOfRangeException(name, value, $"Expected {min}..{max}.");
    }
    internal static void Finite(float value, [CallerArgumentExpression(nameof(value))] string? name = null)
    {
        if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(name, "Expected a finite number.");
    }
    internal static int Milliseconds(TimeSpan value, int minimum = 0)
    {
        if (value.Ticks % TimeSpan.TicksPerMillisecond != 0 || value.TotalMilliseconds < minimum || value.TotalMilliseconds > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(value), $"Expected whole milliseconds in {minimum}..{int.MaxValue}.");
        return (int)value.TotalMilliseconds;
    }
    internal static void Synchronous(Delegate callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        foreach (var handler in callback.GetInvocationList())
            if (handler.Method.IsDefined(typeof(AsyncStateMachineAttribute), false))
                throw new ArgumentException("Async void callbacks are not supported. Run background work separately and return through Server.Post.", nameof(callback));
    }
    internal static void UserPriority(int priority)
    {
        if (priority == int.MinValue || priority == int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(priority), "The two extreme priorities are reserved for SDK lifecycle bookkeeping.");
    }
}
