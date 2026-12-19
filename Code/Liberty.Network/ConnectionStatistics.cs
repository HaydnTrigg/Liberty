namespace Liberty.Network;

public readonly record struct ConnectionStatistics(long BytesSent, long BytesReceived, long MessagesSent, long MessagesReceived,
    long Throughput, long QueuedBytes);
