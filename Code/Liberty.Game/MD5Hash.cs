using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;

namespace Liberty.Game;

public sealed class MD5Hash
{
    private const int DigestSize = 16;

    private readonly uint[] _state = [0x67452301, 0xefcdab89, 0x98badcfe, 0x10325476];
    private readonly MemoryStream _message = new();

    public void XorReversed(MD5Hash other)
    {
        Span<byte> mine = stackalloc byte[DigestSize];
        Span<byte> theirs = stackalloc byte[DigestSize];
        for (int index = 0; index < 4; index++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(mine[(index * 4)..], _state[index]);
            BinaryPrimitives.WriteUInt32LittleEndian(theirs[(index * 4)..], other._state[index]);
        }
        for (int index = 0; index < DigestSize; index++)
        {
            mine[index] ^= theirs[DigestSize - 1 - index];
        }
        for (int index = 0; index < 4; index++)
        {
            _state[index] = BinaryPrimitives.ReadUInt32LittleEndian(mine[(index * 4)..]);
        }
    }

    public void AddData(ReadOnlySpan<byte> data)
    {
        _message.Write(data);
    }

    public void ComputeValue()
    {
        Span<byte> digest = stackalloc byte[DigestSize];
        MD5.HashData(_message.GetBuffer().AsSpan(0, (int)_message.Length), digest);
        for (int index = 0; index < 4; index++)
        {
            _state[index] = BinaryPrimitives.ReadUInt32LittleEndian(digest[(index * 4)..]);
        }
    }

    public string AsString() => $"{_state[0]:x8}-{_state[1]:x8}-{_state[2]:x8}-{_state[3]:x8}";

    public void FromString(string hash)
    {
        int position = 0;
        for (int index = 0; index < 4; index++)
        {
            if (index > 0)
            {
                if (position >= hash.Length || hash[position] != '-')
                {
                    return;
                }
                position++;
            }
            while (position < hash.Length && hash[position] is ' ' or (>= '\t' and <= '\r'))
            {
                position++;
            }
            bool negative = false;
            if (position < hash.Length && hash[position] is '-' or '+')
            {
                negative = hash[position] == '-';
                position++;
            }
            if (position + 1 < hash.Length && hash[position] == '0' && (hash[position + 1] | 0x20) == 'x')
            {
                position += 2;
            }
            int start = position;
            ulong value = 0;
            while (position < hash.Length && char.IsAsciiHexDigit(hash[position]))
            {
                char digit = hash[position];
                value = Math.Min(value * 16 + (uint)(char.IsAsciiDigit(digit) ? digit - '0' : (digit | 0x20) - 'a' + 10), uint.MaxValue + 1UL);
                position++;
            }
            if (position == start)
            {
                return;
            }
            uint word = value > uint.MaxValue ? uint.MaxValue : negative ? unchecked(0u - (uint)value) : (uint)value;
            _state[index] = word;
        }
    }

    public bool HasSameState(MD5Hash other) => _state.AsSpan().SequenceEqual(other._state);
}
