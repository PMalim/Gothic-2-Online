namespace GothicOnline.Commands;

internal sealed class CommandArgumentException(CommandArgumentError reason, string? detail = null, Exception? innerException = null)
    : Exception(null, innerException)
{
    internal CommandArgumentError Reason { get; } = reason;
    internal string? Detail { get; } = detail;
    internal string? Parameter { get; set; }
}
