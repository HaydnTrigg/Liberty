namespace Liberty.Network;

public static class Protocol
{
    public const int DefaultPort = 15051;

    public const int ListServerPort = 15052;

    public const string ListServerPath = "/servers";

    public const int ListServerAnnounceInterval = 60;

    public const int ListServerExpiry = 180;

    public const int DefaultMaxPlayers = 16;

    public const int MaxPlayers = 128;

    public const int MaxServerNameLength = 32;

    public const int MaxServerDescriptionLength = 128;

    public const int MaxEnumerationResponse = 1024;

    internal const ushort Version = 3;

    internal const int ApplicationSize = 16;

    internal const int FrameHeaderSize = 5;

    internal const int FrameKindOffset = sizeof(uint);

    internal const byte CompressedBatch = 1;

    internal const int MaxFrameSize = 1 << 20;

    internal const int MaxBatchContent = 512 << 10;

    internal const int MaxMessageSize = MaxBatchContent - sizeof(uint);

    internal const int CompressMinimum = 32;

    internal const int MaxTextLength = 259;

    internal const int DiscoveryPort = 15050;

    internal const string DiscoveryGroup = "ff02::4c42:4e51";

    internal const int SendBufferSize = 32 << 10;

    internal const int ConnectTimeout = 3000;

    internal const int HandshakeTimeout = 5000;

    internal const int KeepAliveInterval = 1000;

    internal const int KeepAliveCheckInterval = 250;

    internal const int DeadTimeout = 30000;

    internal const int PingInterval = 1000;

    internal const int CloseTimeout = 2000;
}
