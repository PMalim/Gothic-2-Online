namespace GothicOnline.Commands;

/// <summary>Optional player-facing templates supplied by the game mode.</summary>
public sealed class CommandMessages
{
    /// <summary>Receives the generated command usage.</summary>
    public string? Usage { get; set; }
    /// <summary>Receives the parameter name and the configured error detail. Either may be empty.</summary>
    public string? InvalidArgument { get; set; }
    /// <summary>Receives the command name.</summary>
    public string? NoPermission { get; set; }
    /// <summary>Receives the command name.</summary>
    public string? Failed { get; set; }
    /// <summary>Receives the requested command name.</summary>
    public string? UnknownHelp { get; set; }
    /// <summary>Plain text shown before the command list.</summary>
    public string? HelpHeader { get; set; }
    /// <summary>Receives generated usage for a command.</summary>
    public string? HelpEntry { get; set; }
    /// <summary>Receives generated usage and the command description. Falls back to HelpEntry when omitted.</summary>
    public string? HelpEntryWithDescription { get; set; }
    /// <summary>Receives a comma-separated list of aliases, each prefixed with a slash.</summary>
    public string? HelpAliases { get; set; }
    /// <summary>Error detail templates. {0} receives any supplied values and {1} receives the parameter name.</summary>
    public Dictionary<CommandArgumentError, string> ArgumentErrors { get; init; } = [];
}
