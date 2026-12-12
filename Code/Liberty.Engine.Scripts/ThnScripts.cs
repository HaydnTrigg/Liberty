using System;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Liberty.Engine.Thorn;

public static partial class ThnScripts
{
    public static ThnTable? Find(ReadOnlySpan<byte> bytes) => Create(KeyOf(bytes));

    public static ulong KeyOf(ReadOnlySpan<byte> bytes) =>
        BinaryPrimitives.ReadUInt64LittleEndian(SHA256.HashData(bytes));

    private static partial ThnTable? Create(ulong key);

    private static ThnTable Table(params ThnValue[] keysAndValues) => new(keysAndValues);

    private static ThnTable List(params ThnValue[] values)
    {
        ThnValue[] keysAndValues = new ThnValue[2 * values.Length];
        for (int index = 0; index < values.Length; index++)
        {
            keysAndValues[2 * index] = index + 1;
            keysAndValues[2 * index + 1] = values[index];
        }
        return new ThnTable(keysAndValues);
    }

    private static ThnTable NumberList(params ReadOnlySpan<double> values)
    {
        ThnValue[] keysAndValues = new ThnValue[2 * values.Length];
        for (int index = 0; index < values.Length; index++)
        {
            keysAndValues[2 * index] = index + 1;
            keysAndValues[2 * index + 1] = values[index];
        }
        return new ThnTable(keysAndValues);
    }
}
