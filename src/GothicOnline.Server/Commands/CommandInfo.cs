using System.Globalization;
using System.Reflection;
using System.Text;

namespace GothicOnline.Commands;

/// <summary>Opis zarejestrowanej komendy (dla /help i narzędzi).</summary>
public sealed record CommandInfo(string Name, IReadOnlyList<string> Aliases, string? Description, string? Permission, string Usage);

/// <summary>Teksty wysyłane graczom; domyślnie po polsku.</summary>
public sealed class CommandMessages
{
    public string Usage { get; set; } = "Użycie: {0}";
    public string InvalidArgument { get; set; } = "Niepoprawny argument '{0}': {1}";
    public string NoPermission { get; set; } = "Nie masz uprawnień do /{0}.";
    public string Failed { get; set; } = "Komenda /{0} nie powiodła się.";
    public string UnknownHelp { get; set; } = "Nie ma komendy /{0}.";
    public string HelpHeader { get; set; } = "Dostępne komendy:";
}
