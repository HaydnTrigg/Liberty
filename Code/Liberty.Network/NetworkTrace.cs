using System;
using System.Buffers.Binary;
using Liberty.Platform;

namespace Liberty.Network;

internal static class NetworkTrace
{
    public static bool Enabled { get; } = IsOn(Settings.GetValue("Network", "Trace"));

    public static void Message(string direction, uint connection, byte[] message)
    {
        ushort type = message.Length >= sizeof(ushort) ? BinaryPrimitives.ReadUInt16LittleEndian(message) : (ushort)0;
        Log.Write(LogSeverity.Notice, Log.GeneralKind, $"NETWORK {direction} {connection} {type:X4} {message.Length}");
    }

    public static void Queue(uint connection, long throughput, long queuedBytes, double saturation) =>
        Log.Write(LogSeverity.Notice, Log.GeneralKind,
            $"NETWORK queue {connection} throughput {throughput} queued {queuedBytes} saturation {saturation:F3}");

    private static bool IsOn(string? value) =>
        value != null && (value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase));
}
