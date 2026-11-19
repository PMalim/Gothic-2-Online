using System.Globalization;
using System.Reflection;
using System.Text;

namespace GothicOnline.Commands;

/// <summary>Komendy czatu oparte na atrybutach. Rejestracja przez <c>server.Commands.Register(this)</c>.</summary>
public sealed class CommandService
{
    private readonly Server server;
    private readonly Dictionary<string, Command> commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Command> ordered = [];
    private IDisposable? subscription;
    internal CommandService(Server server) => this.server = server;

    /// <summary>
    /// Decyduje, czy gracz ma uprawnienie. Gdy null, komendy z <see cref="CommandAttribute.Permission"/> są
    /// dostępne dla nikogo (bezpieczny domyślny wybór).
    /// </summary>
    public Func<Player, string, bool>? Permissions { get; set; }
    public CommandMessages Messages { get; } = new();
    public ColorRgb ErrorColor { get; set; } = new(255, 120, 120);
    public ColorRgb InfoColor { get; set; } = ColorRgb.White;
    /// <summary>Nazwa wbudowanej komendy pomocy; null wyłącza /help.</summary>
    public string? HelpCommand { get; set; } = "help";
    public IReadOnlyList<CommandInfo> Commands => ordered.Select(c => c.Info).ToArray();

    /// <summary>Rejestruje wszystkie metody instancji (publiczne i prywatne) oznaczone [Command].</summary>
    public void Register(object handlers)
    {
        ArgumentNullException.ThrowIfNull(handlers);
        server.CheckThread();
        var found = handlers.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Select(method => (method, attribute: method.GetCustomAttribute<CommandAttribute>()))
            .Where(entry => entry.attribute is not null)
            .Select(entry => Command.Create(entry.method, entry.method.IsStatic ? null : handlers, entry.attribute!))
            .ToArray();
        if (found.Length == 0) throw new ArgumentException($"{handlers.GetType().Name} has no [Command] methods.", nameof(handlers));
        foreach (var command in found)
            foreach (string name in command.Names)
                if (commands.ContainsKey(name) || string.Equals(name, HelpCommand, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException($"Command /{name} is already registered.", nameof(handlers));
        foreach (var command in found)
        {
            foreach (string name in command.Names) commands.Add(name, command);
            ordered.Add(command);
        }
        subscription ??= server.Events.PlayerCommand.Subscribe(Handle);
    }

    /// <summary>Wykonuje komendę tak, jakby gracz ją wpisał (np. z innej komendy lub testu). Zwraca false, gdy nieznana.</summary>
    public bool Execute(Player player, string command, string parameters = "")
    {
        ArgumentNullException.ThrowIfNull(player);
        server.CheckThread();
        string name = command.TrimStart('/');
        if (HelpCommand is not null && string.Equals(name, HelpCommand, StringComparison.OrdinalIgnoreCase))
        {
            ShowHelp(player, parameters.Trim().TrimStart('/'));
            return true;
        }
        if (!commands.TryGetValue(name, out var target)) return false;
        Run(player, target, parameters);
        return true;
    }

    private void Handle(PlayerCommandEvent e) => Execute(e.Player, e.Command, e.Parameters);

    private bool Allowed(Player player, Command command) =>
        command.Info.Permission is null || (Permissions?.Invoke(player, command.Info.Permission) ?? false);

    private void Run(Player player, Command command, string text)
    {
        if (!Allowed(player, command))
        {
            player.SendMessage(ErrorColor, string.Format(CultureInfo.InvariantCulture, Messages.NoPermission, command.Info.Name));
            return;
        }
        object?[] arguments;
        try { arguments = command.Parse(server, player, text); }
        catch (CommandArgumentException error)
        {
            player.SendMessage(ErrorColor, string.Format(CultureInfo.InvariantCulture, Messages.InvalidArgument, error.Parameter, error.Message));
            player.SendMessage(ErrorColor, string.Format(CultureInfo.InvariantCulture, Messages.Usage, command.Info.Usage));
            return;
        }
        try
        {
            object? result = command.Method.Invoke(command.Target, arguments);
            switch (result)
            {
                case string message when player.IsValid: player.SendMessage(InfoColor, message); break;
                case Task task: server.Run(() => task); break;
            }
        }
        catch (TargetInvocationException error)
        {
            server.Log($"Command /{command.Info.Name} failed: {error.InnerException}");
            if (player.IsValid) player.SendMessage(ErrorColor, string.Format(CultureInfo.InvariantCulture, Messages.Failed, command.Info.Name));
        }
    }

    private void ShowHelp(Player player, string name)
    {
        if (name.Length > 0)
        {
            if (!commands.TryGetValue(name, out var command) || !Allowed(player, command))
            {
                player.SendMessage(ErrorColor, string.Format(CultureInfo.InvariantCulture, Messages.UnknownHelp, name));
                return;
            }
            player.SendMessage(InfoColor, Line(command.Info));
            if (command.Info.Aliases.Count > 0) player.SendMessage(InfoColor, "  = " + string.Join(", ", command.Info.Aliases.Select(a => "/" + a)));
            return;
        }
        player.SendMessage(InfoColor, Messages.HelpHeader);
        foreach (var command in ordered.Where(command => Allowed(player, command))) player.SendMessage(InfoColor, Line(command.Info));
    }
    private static string Line(CommandInfo info) => info.Description is null ? info.Usage : $"{info.Usage} - {info.Description}";

    private sealed class Command
    {
        internal required MethodInfo Method { get; init; }
        internal required object? Target { get; init; }
        internal required CommandInfo Info { get; init; }
        internal required ParameterInfo[] Parameters { get; init; }
        internal required bool HasRest { get; init; }
        internal IEnumerable<string> Names => Info.Aliases.Prepend(Info.Name);

        internal static Command Create(MethodInfo method, object? target, CommandAttribute attribute)
        {
            string where = $"{method.DeclaringType?.Name}.{method.Name}";
            Validate.Identifier(attribute.Name);
            foreach (string alias in attribute.Aliases) Validate.Identifier(alias);
            var parameters = method.GetParameters();
            if (parameters.Length == 0 || parameters[0].ParameterType != typeof(Player))
                throw new ArgumentException($"Command {where}: the first parameter must be Player (the caller).");
            if (method.ReturnType != typeof(void) && method.ReturnType != typeof(string) && !typeof(Task).IsAssignableFrom(method.ReturnType))
                throw new ArgumentException($"Command {where}: return void, string or Task.");
            var arguments = parameters.Skip(1).ToArray();
            bool rest = false;
            for (int i = 0; i < arguments.Length; i++)
            {
                var parameter = arguments[i];
                if (parameter.GetCustomAttribute<RestAttribute>() is not null)
                {
                    if (i != arguments.Length - 1 || parameter.ParameterType != typeof(string))
                        throw new ArgumentException($"Command {where}: [Rest] must be the last parameter and a string.");
                    rest = true;
                }
                if (!Parsers.Supports(parameter.ParameterType))
                    throw new ArgumentException($"Command {where}: unsupported parameter type {parameter.ParameterType.Name} ({parameter.Name}).");
                if (i > 0 && Optional(arguments[i - 1]) && !Optional(parameter))
                    throw new ArgumentException($"Command {where}: required parameter {parameter.Name} follows an optional one.");
            }
            string usage = "/" + attribute.Name + string.Concat(arguments.Select(p =>
                Optional(p) ? $" [{p.Name}{(p.HasDefaultValue && p.DefaultValue is not null ? "=" + Convert.ToString(p.DefaultValue, CultureInfo.InvariantCulture) : "")}]"
                : p.GetCustomAttribute<RestAttribute>() is not null ? $" <{p.Name}...>" : $" <{p.Name}>"));
            return new Command
            {
                Method = method, Target = target, Parameters = arguments, HasRest = rest,
                Info = new CommandInfo(attribute.Name, attribute.Aliases, attribute.Description, attribute.Permission, usage),
            };
        }

        internal static bool Optional(ParameterInfo parameter) =>
            parameter.HasDefaultValue || Nullable.GetUnderlyingType(parameter.ParameterType) is not null
            || (!parameter.ParameterType.IsValueType && new NullabilityInfoContext().Create(parameter).WriteState == NullabilityState.Nullable);

        internal object?[] Parse(Server server, Player caller, string text)
        {
            var tokens = Tokenize(text, HasRest ? Parameters.Length : int.MaxValue);
            if (tokens.Count > Parameters.Length) throw new CommandArgumentException("argumenty", "za dużo argumentów");
            var values = new object?[Parameters.Length + 1];
            values[0] = caller;
            for (int i = 0; i < Parameters.Length; i++)
            {
                var parameter = Parameters[i];
                if (i >= tokens.Count)
                {
                    if (!Optional(parameter)) throw new CommandArgumentException(parameter.Name!, "brak wartości");
                    values[i + 1] = parameter.HasDefaultValue ? parameter.DefaultValue : null;
                    continue;
                }
                try { values[i + 1] = Parsers.Parse(server, parameter.ParameterType, tokens[i]); }
                catch (Exception error) when (error is FormatException or OverflowException or ArgumentException or KeyNotFoundException)
                { throw new CommandArgumentException(parameter.Name!, error.Message); }
            }
            return values;
        }

        // Splits on whitespace, honours "quoted text"; the last allowed token keeps the rest of the line.
        private static List<string> Tokenize(string text, int maximum)
        {
            var tokens = new List<string>();
            int i = 0;
            while (i < text.Length)
            {
                while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
                if (i >= text.Length) break;
                if (tokens.Count == maximum - 1) { tokens.Add(text[i..].TrimEnd()); break; }
                var token = new StringBuilder();
                if (text[i] == '"')
                {
                    i++;
                    while (i < text.Length && text[i] != '"') token.Append(text[i++]);
                    i++;
                }
                else while (i < text.Length && !char.IsWhiteSpace(text[i])) token.Append(text[i++]);
                tokens.Add(token.ToString());
            }
            return tokens;
        }
    }

    private sealed class CommandArgumentException(string parameter, string message) : Exception(message)
    {
        internal string Parameter { get; } = parameter;
    }

    private static class Parsers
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
            if (type == typeof(int)) return int.Parse(token, NumberStyles.Integer, culture);
            if (type == typeof(long)) return long.Parse(token, NumberStyles.Integer, culture);
            if (type == typeof(float)) return float.Parse(token.Replace(',', '.'), NumberStyles.Float, culture);
            if (type == typeof(double)) return double.Parse(token.Replace(',', '.'), NumberStyles.Float, culture);
            if (type == typeof(bool)) return token.ToLowerInvariant() switch
            {
                "1" or "true" or "tak" or "on" or "yes" => true,
                "0" or "false" or "nie" or "off" or "no" => false,
                _ => throw new FormatException("oczekiwano tak/nie"),
            };
            if (type.IsEnum)
            {
                if (Enum.TryParse(type, token, ignoreCase: true, out object? value) && Enum.IsDefined(type, value!)) return value!;
                throw new FormatException("dozwolone: " + string.Join(", ", Enum.GetNames(type)));
            }
            if (type == typeof(ItemInstance)) return new ItemInstance(token);
            if (type == typeof(NpcInstance)) return new NpcInstance(token);
            if (type == typeof(AnimationName)) return new AnimationName(token);
            if (type == typeof(WorldName)) return new WorldName(token);
            if (type == typeof(TimeSpan)) return ParseDuration(token);
            if (type == typeof(Player)) return FindPlayer(server, token);
            throw new FormatException("nieobsługiwany typ");
        }
        private static TimeSpan ParseDuration(string token)
        {
            token = token.Trim().ToLowerInvariant();
            char unit = token.Length > 0 && char.IsLetter(token[^1]) ? token[^1] : 's';
            string number = char.IsLetter(unit) && token.Length > 0 && char.IsLetter(token[^1]) ? token[..^1] : token;
            double value = double.Parse(number.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);
            if (!double.IsFinite(value) || value < 0) throw new FormatException("oczekiwano nieujemnego czasu");
            return unit switch
            {
                's' => TimeSpan.FromSeconds(value), 'm' => TimeSpan.FromMinutes(value),
                'h' => TimeSpan.FromHours(value), 'd' => TimeSpan.FromDays(value),
                _ => throw new FormatException("jednostki: s, m, h, d"),
            };
        }
        // Id, exact nick (case-insensitive) or a unique nick prefix.
        private static Player FindPlayer(Server server, string token)
        {
            if (int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out int id))
                return id < server.MaxSlots ? server.Players.Find(new PlayerId(id)) ?? throw new KeyNotFoundException("nie ma gracza o tym id")
                    : throw new KeyNotFoundException("nie ma gracza o tym id");
            var players = server.Players.ToArray();
            var exact = players.Where(p => string.Equals(p.Name, token, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (exact.Length == 1) return exact[0];
            var prefix = players.Where(p => p.Name.StartsWith(token, StringComparison.OrdinalIgnoreCase)).ToArray();
            return prefix.Length switch
            {
                1 => prefix[0],
                0 => throw new KeyNotFoundException("nie ma takiego gracza"),
                _ => throw new KeyNotFoundException("kilku graczy pasuje: " + string.Join(", ", prefix.Take(5).Select(p => p.Name))),
            };
        }
    }
}
