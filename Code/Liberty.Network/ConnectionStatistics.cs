namespace Liberty.Network;

public readonly struct ConnectionStatistics(
    long bytesSent,
    long bytesReceived,
    long messagesSent,
    long messagesReceived,
    long throughput,
    long queuedBytes)
{
    public long BytesSent { get; } = bytesSent;

    public long BytesReceived { get; } = bytesReceived;

    public long MessagesSent { get; } = messagesSent;

    public long MessagesReceived { get; } = messagesReceived;

    public long Throughput { get; } = throughput;

    public long QueuedBytes { get; } = queuedBytes;
}
