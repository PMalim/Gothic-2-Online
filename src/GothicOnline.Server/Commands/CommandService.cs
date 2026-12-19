using System.Globalization;
using System.Reflection;

namespace GothicOnline.Commands;

/// <summary>Attribute-based chat commands. Register handlers through <c>server.Commands.Register(this)</c>.</summary>
public sealed class CommandService
{
    private readonly Server server;
    private readonly Dictionary<string, RegisteredCommand> commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<RegisteredCommand> ordered = [];
    private IDisposable? subscription;
    internal CommandService(Server server) => this.server = server;

    /// <summary>
    /// Checks whether a player has the permission named on a command.
    /// Commands that require a permission are denied by default.
    /// </summary>
    public Func<Player, string, bool>? Permissions { get; set; }
    public CommandMessages Messages { get; set; } = new();
    public ColorRgb ErrorColor { get; set; } = new(255, 120, 120);
    public ColorRgb InfoColor { get; set; } = ColorRgb.White;
    /// <summary>Name of the built-in help command. Set it before registering commands to enable help.</summary>
    public string? HelpCommand { get; set; }
    public IReadOnlyList<CommandInfo> Commands => ordered.Select(c => c.Info).ToArray();

    /// <summary>Registers public and nonpublic methods marked with <c>[Command]</c>.</summary>
    public void Register(object handlers)
    {
        ArgumentNullException.ThrowIfNull(handlers);
        server.CheckThread();
        var found = handlers.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Select(method => (method, attribute: method.GetCustomAttribute<CommandAttribute>()))
            .Where(entry => entry.attribute is not null)
            .Select(entry => RegisteredCommand.Create(entry.method, entry.method.IsStatic ? null : handlers, entry.attribute!))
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

    /// <summary>Executes a command for the given player. Returns false if the name is unknown.</summary>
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

    private bool Allowed(Player player, RegisteredCommand command) =>
        command.Info.Permission is null || (Permissions?.Invoke(player, command.Info.Permission) ?? false);

    private void Run(Player player, RegisteredCommand command, string text)
    {
        if (!Allowed(player, command))
        {
            SendConfigured(player, ErrorColor, Messages.NoPermission, command.Info.Name);
            return;
        }
        object?[] arguments;
        try { arguments = command.Parse(server, player, text); }
        catch (CommandArgumentException error)
        {
            if (!string.IsNullOrWhiteSpace(Messages.InvalidArgument))
            {
                string? detailTemplate = Messages.ArgumentErrors?.GetValueOrDefault(error.Reason);
                string? detail = FormatConfigured(detailTemplate, [error.Detail, error.Parameter]);
                SendConfigured(player, ErrorColor, Messages.InvalidArgument, error.Parameter, detail);
            }
            SendConfigured(player, ErrorColor, Messages.Usage, command.Info.Usage);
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
            if (player.IsValid) SendConfigured(player, ErrorColor, Messages.Failed, command.Info.Name);
        }
    }

    private void ShowHelp(Player player, string name)
    {
        if (name.Length > 0)
        {
            if (!commands.TryGetValue(name, out var command) || !Allowed(player, command))
            {
                SendConfigured(player, ErrorColor, Messages.UnknownHelp, name);
                return;
            }
            SendHelpEntry(player, command.Info);
            if (command.Info.Aliases.Count > 0)
                SendConfigured(player, InfoColor, Messages.HelpAliases, string.Join(", ", command.Info.Aliases.Select(a => "/" + a)));
            return;
        }
        SendConfigured(player, InfoColor, Messages.HelpHeader);
        foreach (var command in ordered.Where(command => Allowed(player, command))) SendHelpEntry(player, command.Info);
    }

    private void SendHelpEntry(Player player, CommandInfo info)
    {
        string? template = info.Description is not null ? Messages.HelpEntryWithDescription ?? Messages.HelpEntry : Messages.HelpEntry;
        SendConfigured(player, InfoColor, template, info.Usage, info.Description);
    }

    private void SendConfigured(Player player, ColorRgb color, string? template, params object?[] values)
    {
        string? text = FormatConfigured(template, values);
        if (!string.IsNullOrWhiteSpace(text)) player.SendMessage(color, text);
    }

    private string? FormatConfigured(string? template, object?[] values)
    {
        if (string.IsNullOrWhiteSpace(template)) return null;
        try { return values.Length == 0 ? template : string.Format(CultureInfo.InvariantCulture, template, values); }
        catch (FormatException error)
        {
            server.Log($"Invalid command message template: {error.Message}");
            return null;
        }
    }
}
