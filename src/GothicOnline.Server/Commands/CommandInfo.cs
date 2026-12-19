namespace GothicOnline.Commands;

/// <summary>Metadata for a registered chat command, exposed to help and tooling.</summary>
public sealed record CommandInfo(string Name, IReadOnlyList<string> Aliases, string? Description, string? Permission, string Usage);
