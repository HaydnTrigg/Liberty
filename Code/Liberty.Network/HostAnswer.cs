namespace Liberty.Network;

public sealed record HostAnswer(string Address, ushort Port, uint RoundTrip, uint Players, uint MaxPlayers, bool HasPassword,
    bool IsLan, string Name, byte[] Response)
{
    public static HostAnswer None { get; } = new("", 0, 0, 0, 0, false, false, "", []);
}
