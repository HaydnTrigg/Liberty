using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Liberty.Network;

namespace Liberty.Server;

internal sealed class BandwidthLog(StreamWriter writer, int slots) : IDisposable
{
    private Dictionary<Connection, ConnectionStatistics> _previous = [];

    public static BandwidthLog? Open(string path, int slots)
    {
        StreamWriter writer;
        try
        {
            writer = new StreamWriter(path, false, Encoding.Latin1);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
        writer.Write("Timestamp,Connection Count");
        for (int client = 1; client <= slots; ++client)
        {
            writer.Write($", Bytes Xmit {client}, Bytes Recv {client}, Packets Xmit {client}, Packets Recv {client}");
        }
        writer.WriteLine();
        return new BandwidthLog(writer, slots);
    }

    public void Sample(RemoteClient remote)
    {
        IReadOnlyDictionary<ClientId, Connection> connections = remote.Connections;
        if (connections.Count == 0)
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        writer.Write($"{(int)now.ToUnixTimeSeconds()}.{(int)(now.ToUnixTimeMilliseconds() % 1000):D4}, {connections.Count}");

        Dictionary<Connection, ConnectionStatistics> sampled = [];
        for (uint slot = 0; slot < slots; ++slot)
        {
            ConnectionStatistics current = default;
            ConnectionStatistics before = default;
            if (connections.TryGetValue(ClientId.FromSlot(slot), out Connection? connection) && connection.IsOpen)
            {
                current = connection.Statistics;
                before = _previous.GetValueOrDefault(connection);
                sampled[connection] = current;
            }
            writer.Write($", {(uint)(current.BytesSent - before.BytesSent)}, {(uint)(current.BytesReceived - before.BytesReceived)}, " +
                $"{(uint)(current.MessagesSent - before.MessagesSent)}, {(uint)(current.MessagesReceived - before.MessagesReceived)}");
        }
        writer.WriteLine();
        writer.Flush();

        _previous = sampled;
    }

    public void Dispose() => writer.Dispose();
}
