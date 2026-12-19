using System;
using System.Buffers.Binary;
using Liberty.Platform;

namespace Liberty.Network;

internal static class NetworkTrace
{
    public static bool Enabled { get; } = Settings.Flag("Network", "Trace", false);

    public static void Message(string direction, uint connection, ReadOnlySpan<byte> message)
    {
        ushort type = message.Length >= sizeof(ushort) ? BinaryPrimitives.ReadUInt16LittleEndian(message) : (ushort)0;
        Log.Write(LogSeverity.Notice, $"NETWORK {direction} {connection} {type:X4} {message.Length}");
    }

    public static void Queue(uint connection, long throughput, long queuedBytes, double saturation) =>
        Log.Write(LogSeverity.Notice,
            $"NETWORK queue {connection} throughput {throughput} queued {queuedBytes} saturation {saturation:F3}");
}
