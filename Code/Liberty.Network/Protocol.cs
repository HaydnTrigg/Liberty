namespace Liberty.Network;

internal static class Protocol
{
    public const ushort Version = 1;

    public const int ApplicationSize = 16;

    public const int FrameHeaderSize = 5;

    public const int MaxFrameSize = 1 << 20;

    public const int MaxBatchContent = 512 << 10;

    public const int MaxMessageSize = MaxBatchContent - sizeof(uint);

    public const int CompressMinimum = 32;

    public const int MaxEnumResponse = 1024;

    public const int MaxText = 259;

    public const ushort DefaultPort = 2302;

    public const int SendBufferSize = 32 << 10;

    public const int ConnectTimeout = 3000;

    public const int HandshakeTimeout = 5000;

    public const int KeepAliveInterval = 1000;

    public const int DeadTimeout = 30000;

    public const int PingInterval = 1000;

    public const int CloseTimeout = 2000;
}

internal enum FrameKind : byte
{
    Hello = 1,

    Welcome = 2,

    Reject = 3,

    Batch = 4,

    Ping = 5,

    Pong = 6,

    KeepAlive = 7,

    Goodbye = 8,
}

internal enum RejectReason : byte
{
    SessionFull = 1,
    InvalidPassword = 2,
    WrongProtocol = 3,
}

internal enum GoodbyeReason : byte
{
    Kicked = 1,
    Leaving = 2,
}
