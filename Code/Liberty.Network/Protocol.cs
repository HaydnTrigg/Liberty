namespace Liberty.Network;

internal static class Protocol
{
    public const ushort Version = 1;

    public const int ApplicationSize = 16;

    public const int FrameHeaderSize = 5;

    public const int FrameKindOffset = sizeof(uint);

    public const byte CompressedBatch = 1;

    public const int MaxFrameSize = 1 << 20;

    public const int MaxBatchContent = 512 << 10;

    public const int MaxMessageSize = MaxBatchContent - sizeof(uint);

    public const int CompressMinimum = 32;

    public const int MaxEnumerationResponse = 1024;

    public const int MaxTextLength = 259;

    public const ushort DefaultPort = 2302;

    public const int SendBufferSize = 32 << 10;

    public const int ConnectTimeout = 3000;

    public const int HandshakeTimeout = 5000;

    public const int KeepAliveInterval = 1000;

    public const int KeepAliveCheckInterval = 250;

    public const int DeadTimeout = 30000;

    public const int PingInterval = 1000;

    public const int CloseTimeout = 2000;
}
