using System;
using System.Collections.Generic;
using System.Text;

namespace Liberty.ThnGenerator;

internal sealed class LuaChunk
{
    private const int Version = 0x32;
    private const byte NumberConstant = 1;
    private const byte StringConstant = 2;
    private const byte FunctionConstant = 4;
    private const byte NilConstant = 6;

    private readonly byte[] _bytes;
    private int _position;

    private LuaChunk(byte[] bytes)
    {
        _bytes = bytes;
    }

    public byte[] Code { get; private set; } = [];

    public List<object?> Constants { get; } = [];

    public static LuaChunk Load(byte[] bytes)
    {
        LuaChunk chunk = new(bytes);
        chunk.LoadHeader();
        chunk.LoadFunction();
        if (chunk._position != bytes.Length)
        {
            throw new FormatException("bytes after the chunk");
        }
        return chunk;
    }

    private void LoadHeader()
    {
        if (ReadByte() != 0x1B || ReadByte() != 'L' || ReadByte() != 'u' || ReadByte() != 'a')
        {
            throw new FormatException("not a Lua binary chunk");
        }
        int version = ReadByte();
        int numberSize = ReadByte();
        if (version != Version || numberSize != 0)
        {
            throw new FormatException($"Lua version 0x{version:X2} with number size {numberSize}");
        }
    }

    private void LoadFunction()
    {
        ReadLong();
        ReadString();
        int codeSize = checked((int)ReadLong());
        Code = ReadBlock(codeSize);
        if (Code.Length == 0 || Code[^1] != 0)
        {
            throw new FormatException("code does not end with ENDCODE");
        }
        if (ReadLong() != 0)
        {
            throw new FormatException("local variables");
        }
        uint constantCount = ReadLong();
        for (uint index = 0; index < constantCount; index++)
        {
            switch (ReadByte())
            {
                case NumberConstant:
                    Constants.Add(LuaNumber.ParseConstant(Encoding.Latin1.GetString(ReadBlock(ReadByte()))));
                    break;
                case StringConstant:
                    Constants.Add(ReadString());
                    break;
                case NilConstant:
                    Constants.Add(null);
                    break;
                case FunctionConstant:
                    throw new FormatException("a function");
                default:
                    throw new FormatException("an unknown constant");
            }
        }
    }

    private byte ReadByte()
    {
        if (_position >= _bytes.Length)
        {
            throw new FormatException("unexpected end of the chunk");
        }
        return _bytes[_position++];
    }

    private uint ReadWord() => (uint)(ReadByte() << 8 | ReadByte());

    private uint ReadLong() => ReadWord() << 16 | ReadWord();

    private byte[] ReadBlock(int size)
    {
        if (size > _bytes.Length - _position)
        {
            throw new FormatException("unexpected end of the chunk");
        }
        byte[] block = _bytes.AsSpan(_position, size).ToArray();
        _position += size;
        return block;
    }

    private string? ReadString()
    {
        int size = checked((int)ReadLong());
        return size == 0 ? null : Encoding.Latin1.GetString(ReadBlock(size), 0, size - 1);
    }
}
