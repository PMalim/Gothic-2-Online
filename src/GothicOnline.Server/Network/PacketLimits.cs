namespace GothicOnline.Network;

/// <summary>Limits for incoming packets of one message type, applied before decoding.</summary>
public sealed record PacketLimits
{
    /// <param name="maximumBytes">Maximum size including the three-byte channel and message header.</param>
    /// <param name="messagesPerSecond">Optional allowance per player per server-clock second.</param>
    public PacketLimits(int maximumBytes, int? messagesPerSecond = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumBytes, 3);
        if (messagesPerSecond is { } count) ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        MaximumBytes = maximumBytes;
        MessagesPerSecond = messagesPerSecond;
    }

    public int MaximumBytes { get; }
    public int? MessagesPerSecond { get; }
}
