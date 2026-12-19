using GothicOnline.Api;

namespace GothicOnline.Network;

internal sealed class IncomingPacketPolicy(PacketLimits limits)
{
    private readonly Dictionary<PlayerId, (long Second, int Count)> budgets = [];
    internal PacketLimits Limits { get; } = limits;

    internal bool Accept(PlayerId player, Packet packet, long second)
    {
        if (packet.BytesUsed > Limits.MaximumBytes) return false;
        if (Limits.MessagesPerSecond is not { } maximum) return true;
        if (!budgets.TryGetValue(player, out var budget) || budget.Second != second) budget = (second, 0);
        if (budget.Count >= maximum) return false;
        budgets[player] = (second, budget.Count + 1);
        return true;
    }

    internal void Remove(PlayerId player) => budgets.Remove(player);
}
