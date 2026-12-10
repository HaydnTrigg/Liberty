using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Liberty.Game.Runtime;

public sealed class MD5Hash
{
    private readonly uint[] state = [0x67452301, 0xefcdab89, 0x98badcfe, 0x10325476];
    private readonly MemoryStream message = new();

    public Span<byte> GetStatePtr() => MemoryMarshal.AsBytes(state.AsSpan());

    public bool AddData(ReadOnlySpan<byte> data)
    {
        message.Write(data);
        return true;
    }

    public bool CalcValue()
    {
        Span<byte> digest = stackalloc byte[16];
        MD5.HashData(message.GetBuffer().AsSpan(0, (int)message.Length), digest);
        for (int index = 0; index < 4; index++)
        {
            state[index] = BinaryPrimitives.ReadUInt32LittleEndian(digest[(index * 4)..]);
        }
        return true;
    }

    public string AsString() => CFormat.Sprintf("%08lx-%08lx-%08lx-%08lx", state[0], state[1], state[2], state[3]);

    public void FromString(string hash)
    {
        int count = CFormat.Sscanf(hash, "%lx-%lx-%lx-%lx", out ScanValues values);
        for (int index = 0; index < count && index < 4; index++)
        {
            state[index] = values.UInt(index);
        }
    }

    public bool Compare(MD5Hash other) => state.AsSpan().SequenceEqual(other.state);
}
