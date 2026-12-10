namespace Liberty.Network;

public enum ConnectResult
{
    Ok = 0,

    Failed = -1,

    SessionFull = -2,

    InvalidPassword = -3,

    WrongProtocol = -4,
}

public enum NetworkEventType
{
    Receive = 0,

    Connected = 1,

    Disconnected = 2,

    HostFound = 3,
}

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

    public bool Password { get; } = password;

    public bool Lan { get; } = lan;

    public string Name { get; } = name;

    public byte[] Response { get; } = response;
}

public readonly struct ConnectionStats(
    long bytesSent,
    long bytesReceived,
    long messagesSent,
    long messagesReceived,
    long throughput,
    long queuedMessages,
    long queuedBytes)
{
    public long BytesSent { get; } = bytesSent;

    public long BytesReceived { get; } = bytesReceived;

    public long MessagesSent { get; } = messagesSent;

    public long MessagesReceived { get; } = messagesReceived;

    public long Throughput { get; } = throughput;

    public long QueuedMessages { get; } = queuedMessages;

    public long QueuedBytes { get; } = queuedBytes;
}
