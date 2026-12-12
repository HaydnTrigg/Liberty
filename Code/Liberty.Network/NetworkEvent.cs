namespace Liberty.Network;

public sealed class NetworkEvent(
    NetworkEventType type,
    uint connection = 0,
    ConnectResult result = ConnectResult.Ok,
    byte[]? data = null,
    HostAnswer? host = null)
{
    public NetworkEventType Type { get; } = type;

    public uint Connection { get; } = connection;

    public ConnectResult Result { get; } = result;

    public byte[]? Data { get; } = data;

    public HostAnswer? Host { get; } = host;
}
