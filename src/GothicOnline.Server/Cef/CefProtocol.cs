using System.Reflection;
using GothicOnline.Network;

namespace GothicOnline.Cef;

[Message(65533)]
internal sealed record CSharpCefClientMessage(string Name, string Json);

[Message(65534)]
internal sealed record CSharpCefServerMessage(string Name, string Json);

/// <summary>Generates the CEF envelopes alongside a game mode's existing packet types.</summary>
public static class CefProtocol
{
    public const int MaximumPayloadBytes = 16_384;
    internal const int MaximumEventNameLength = 64;
    internal const string ReadySignal = "@ready";
    internal const string CloseSignal = "@close";
    internal const string RequestSignal = "@request";
    internal const string CancelSignal = "@cancel";
    internal const string ResponseSignal = "@response";

    public static string Generate(Assembly? gamemode = null, byte channel = 250, bool registerPacketHandler = true)
    {
        Type[] envelopes = [typeof(CSharpCefClientMessage), typeof(CSharpCefServerMessage)];
        return ProtocolScript.Generate(gamemode is null ? envelopes : MessageSchema.MessageTypes(gamemode).Concat(envelopes).Distinct(),
            channel, registerPacketHandler);
    }

    internal static bool IsEventName(string name) =>
        name.Length is > 0 and <= MaximumEventNameLength
        && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-' or ':');
}
