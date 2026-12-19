using System.Globalization;

namespace GothicOnline.Commands;

internal static class CommandArgumentParser
{
    private static readonly Type[] Simple =
    [
        typeof(string), typeof(int), typeof(long), typeof(float), typeof(double), typeof(bool), typeof(Player),
        typeof(ItemInstance), typeof(NpcInstance), typeof(AnimationName), typeof(WorldName), typeof(TimeSpan),
    ];
    internal static bool Supports(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return Simple.Contains(type) || type.IsEnum;
    }
    internal static object Parse(Server server, Type type, string token)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        var culture = CultureInfo.InvariantCulture;
        if (type == typeof(string)) return token;
        if (type == typeof(int))
            return int.TryParse(token, NumberStyles.Integer, culture, out int int32) ? int32 : throw new CommandArgumentException(CommandArgumentError.ExpectedInt32);
        if (type == typeof(long))
            return long.TryParse(token, NumberStyles.Integer, culture, out long int64) ? int64 : throw new CommandArgumentException(CommandArgumentError.ExpectedInt64);
        if (type == typeof(float))
            return float.TryParse(token.Replace(',', '.'), NumberStyles.Float, culture, out float single) ? single : throw new CommandArgumentException(CommandArgumentError.ExpectedNumber);
        if (type == typeof(double))
            return double.TryParse(token.Replace(',', '.'), NumberStyles.Float, culture, out double real) ? real : throw new CommandArgumentException(CommandArgumentError.ExpectedNumber);
        if (type == typeof(bool)) return token.ToLowerInvariant() switch
        {
            "1" or "true" or "on" or "yes" => true,
            "0" or "false" or "off" or "no" => false,
            _ => throw new CommandArgumentException(CommandArgumentError.ExpectedBoolean),
        };
        if (type.IsEnum)
        {
            if (Enum.TryParse(type, token, ignoreCase: true, out object? value) && Enum.IsDefined(type, value!)) return value!;
            throw new CommandArgumentException(CommandArgumentError.ExpectedEnumValue, string.Join(", ", Enum.GetNames(type)));
        }
        if (type == typeof(ItemInstance)) return new ItemInstance(token);
        if (type == typeof(NpcInstance)) return new NpcInstance(token);
        if (type == typeof(AnimationName)) return new AnimationName(token);
        if (type == typeof(WorldName)) return new WorldName(token);
        if (type == typeof(TimeSpan)) return ParseDuration(token);
        if (type == typeof(Player)) return FindPlayer(server, token);
        throw new CommandArgumentException(CommandArgumentError.InvalidValue);
    }
    private static TimeSpan ParseDuration(string token)
    {
        token = token.Trim().ToLowerInvariant();
        char unit = token.Length > 0 && char.IsLetter(token[^1]) ? token[^1] : 's';
        string number = char.IsLetter(unit) && token.Length > 0 && char.IsLetter(token[^1]) ? token[..^1] : token;
        if (!double.TryParse(number.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            || !double.IsFinite(value) || value < 0)
            throw new CommandArgumentException(CommandArgumentError.InvalidDuration);
        return unit switch
        {
            's' => TimeSpan.FromSeconds(value), 'm' => TimeSpan.FromMinutes(value),
            'h' => TimeSpan.FromHours(value), 'd' => TimeSpan.FromDays(value),
            _ => throw new CommandArgumentException(CommandArgumentError.InvalidDurationUnit),
        };
    }
    // Id, exact nick (case-insensitive) or a unique nick prefix.
    private static Player FindPlayer(Server server, string token)
    {
        if (int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out int id))
        {
            var player = id < server.MaxSlots ? server.Players.Find(new PlayerId(id)) : null;
            return player ?? throw new CommandArgumentException(CommandArgumentError.PlayerNotFoundById);
        }
        var players = server.Players.ToArray();
        var exact = players.Where(p => string.Equals(p.Name, token, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (exact.Length == 1) return exact[0];
        var prefix = players.Where(p => p.Name.StartsWith(token, StringComparison.OrdinalIgnoreCase)).ToArray();
        return prefix.Length switch
        {
            1 => prefix[0],
            0 => throw new CommandArgumentException(CommandArgumentError.PlayerNotFoundByName),
            _ => throw new CommandArgumentException(CommandArgumentError.AmbiguousPlayerName, string.Join(", ", prefix.Take(5).Select(p => p.Name))),
        };
    }
}
