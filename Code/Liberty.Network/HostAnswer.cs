namespace Liberty.Network;

public sealed class HostAnswer(
    string address,
    ushort port,
    uint roundTrip,
    uint players,
    uint maxPlayers,
    bool password,
    bool lan,
    string name,
    byte[] response)
{
    public string Address { get; } = address;

    public ushort Port { get; } = port;

    public uint RoundTrip { get; } = roundTrip;

    public uint Players { get; } = players;

    public uint MaxPlayers { get; } = maxPlayers;

    public bool HasPassword { get; } = password;

    public bool IsLan { get; } = lan;

    public string Name { get; } = name;

    public byte[] Response { get; } = response;
}
