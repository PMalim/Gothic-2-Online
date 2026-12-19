namespace GothicOnline.Commands;

/// <summary>
/// Marks a chat command. Its first parameter is the calling <see cref="Player"/>. The parser supports
/// string, int, long, float, double, bool, enums, Player (ID or name), ItemInstance, NpcInstance, AnimationName,
/// WorldName and TimeSpan (such as 30s or 5m). Parameters with defaults and nullable parameters are optional.
/// The last string parameter can use <see cref="RestAttribute"/> to capture the rest of the line.
/// Return void, a reply string or a Task for asynchronous work.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class CommandAttribute(string name) : Attribute
{
    public string Name { get; } = name;
    public string? Description { get; init; }
    public string[] Aliases { get; init; } = [];
    /// <summary>The required permission, checked by <see cref="CommandService.Permissions"/>.</summary>
    public string? Permission { get; init; }
}
