using System;
using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Liberty.Platform;

namespace Liberty.Files.Ini;

internal sealed class BiniFile : IniFile
{
    private const uint Signature = 0x494E4942;
    private const int HeaderSize = 12;
    private const int BlockSize = 4;
    private const int ValueSize = 3;
    private const int ParameterSize = 5;

    private const byte ByteParameter = 0;
    private const byte IntParameter = 1;
    private const byte FloatParameter = 2;
    private const byte StringParameter = 3;

    private readonly int _strings;
    private readonly TextBuffer _parameterText = new(64);
    private readonly TextBuffer _valueText = new(0x100);
    private readonly TextBuffer _line = new(0x200);
    private int _blockOffset = -1;
    private short _valueIndex;
    private int _valueOffset = -1;
    private int _parametersOffset = -1;

    public BiniFile(ReadOnlySpan<byte> content, string fileName) : base(content, fileName)
    {
        _strings = (int)BinaryPrimitives.ReadUInt32LittleEndian(content[8..]);
        Seek(HeaderSize);
    }

    public static bool IsBinary(ReadOnlySpan<byte> content) =>
        content.Length >= HeaderSize && BinaryPrimitives.ReadUInt32LittleEndian(content) == Signature &&
        BinaryPrimitives.ReadUInt32LittleEndian(content[8..]) < (uint)content.Length;

    public override bool IsEnd => Position >= _strings;

    public override Text Header => _blockOffset < 0 ? Empty.Text : TextAt(_strings + ReadUInt16(_blockOffset));

    public override Text Name => _valueOffset < 0 ? Empty.Text : TextAt(_strings + ReadUInt16(_valueOffset));

    public override uint ParameterCount => _valueOffset < 0 ? 0u : ValueParameterCount;

    private int BlockValueCount => ReadUInt16(_blockOffset + 2);

    private byte ValueParameterCount => Data[_valueOffset + 2];

    public override void Reset()
    {
        _blockOffset = -1;
        _valueOffset = -1;
        Seek(HeaderSize);
    }

    public override bool ReadHeader()
    {
        if (_blockOffset >= 0)
        {
            while (_valueIndex < BlockValueCount)
            {
                if (ReadRecord(ValueSize, out _valueOffset))
                {
                    Seek(Position + ValueParameterCount * ParameterSize);
                }
                _valueIndex++;
            }
        }
        _blockOffset = -1;
        _valueOffset = -1;
        if (Position < _strings && ReadRecord(BlockSize, out _blockOffset))
        {
            _valueIndex = 0;
            return true;
        }
        return false;
    }

    public override bool ReadValue()
    {
        if (_blockOffset < 0 || _valueIndex >= BlockValueCount || !ReadRecord(ValueSize, out _valueOffset))
        {
            return false;
        }
        int length = ValueParameterCount * ParameterSize;
        _parametersOffset = Position < Size ? Position : -1;
        Seek(Position + length);
        _valueIndex++;
        return true;
    }

    public override bool IsEmpty(uint index) => _valueOffset < 0 || index >= ValueParameterCount;

    public override bool GetBool(uint index)
    {
        if (!HasParameter(index))
        {
            return false;
        }
        ReadOnlySpan<byte> bytes = Parameter(index, out byte type);
        switch (type)
        {
            case ByteParameter:
                return bytes[0] != 0;
            case IntParameter:
                return BinaryPrimitives.ReadInt32LittleEndian(bytes) != 0;
            case FloatParameter:
                return Numbers.ReadFloat(bytes) != 0.0;
            case StringParameter:
                ReadOnlySpan<byte> text = StringOf(bytes).Span;
                if (Numbers.EqualsIgnoreCase(text, "true"u8))
                {
                    return true;
                }
                return !Numbers.EqualsIgnoreCase(text, "false"u8) && Numbers.ParseInt(text) != 0;
        }
        return false;
    }

    public override int GetInt(uint index)
    {
        if (!HasParameter(index))
        {
            return 0;
        }
        ReadOnlySpan<byte> bytes = Parameter(index, out byte type);
        return type switch
        {
            ByteParameter => bytes[0],
            IntParameter => BinaryPrimitives.ReadInt32LittleEndian(bytes),
            FloatParameter => Numbers.TruncateToInt(Numbers.ReadFloat(bytes)),
            StringParameter => Numbers.ParseInt(StringOf(bytes).Span),
            _ => 0,
        };
    }

    public override float GetFloat(uint index)
    {
        if (!HasParameter(index))
        {
            return 0.0f;
        }
        ReadOnlySpan<byte> bytes = Parameter(index, out byte type);
        return type switch
        {
            ByteParameter => bytes[0],
            IntParameter => BinaryPrimitives.ReadInt32LittleEndian(bytes),
            FloatParameter => Numbers.ReadFloat(bytes),
            StringParameter => (float)Numbers.ParseDouble(StringOf(bytes).Span),
            _ => 0.0f,
        };
    }

    public override Text GetString(uint index)
    {
        if (!HasParameter(index))
        {
            return Empty.Text;
        }
        ReadOnlySpan<byte> bytes = Parameter(index, out byte type);
        switch (type)
        {
            case ByteParameter:
                _parameterText.Set(Encoding.ASCII.GetBytes(bytes[0].ToString(CultureInfo.InvariantCulture)));
                break;
            case IntParameter:
                _parameterText.Set(Encoding.ASCII.GetBytes(BinaryPrimitives.ReadInt32LittleEndian(bytes).ToString(CultureInfo.InvariantCulture)));
                break;
            case FloatParameter:
                _parameterText.Set(Encoding.ASCII.GetBytes(Numbers.FormatG(Numbers.ReadFloat(bytes))));
                break;
            case StringParameter:
                return StringOf(bytes);
            default:
                _parameterText.Clear();
                break;
        }
        return _parameterText.Text;
    }

    public override Text GetValue()
    {
        byte[] text = [];
        for (uint index = 0; _valueOffset >= 0 && index < ValueParameterCount; index++)
        {
            ReadOnlySpan<byte> parameter = GetString(index).Span;
            text = index == 0 ? parameter.ToArray() : [.. text, .. ", "u8, .. parameter];
        }
        _valueText.Set(text);
        return _valueText.Text;
    }

    public override Text GetLine()
    {
        if (_valueOffset < 0)
        {
            return Empty.Text;
        }
        _line.Set([.. Name.Span, .. " = "u8, .. GetValue().Span]);
        return _line.Text;
    }

    public override void GetState(Span<byte> state)
    {
        state[..StateSize].Clear();
        BinaryPrimitives.WriteInt32LittleEndian(state, Position);
        BinaryPrimitives.WriteInt32LittleEndian(state[4..], _blockOffset);
        BinaryPrimitives.WriteInt16LittleEndian(state[8..], _valueIndex);
        BinaryPrimitives.WriteInt32LittleEndian(state[12..], _valueOffset);
        BinaryPrimitives.WriteInt32LittleEndian(state[16..], _parametersOffset);
    }

    public override void SetState(ReadOnlySpan<byte> state)
    {
        Seek(BinaryPrimitives.ReadInt32LittleEndian(state));
        _blockOffset = BinaryPrimitives.ReadInt32LittleEndian(state[4..]);
        _valueIndex = BinaryPrimitives.ReadInt16LittleEndian(state[8..]);
        _valueOffset = BinaryPrimitives.ReadInt32LittleEndian(state[12..]);
        _parametersOffset = BinaryPrimitives.ReadInt32LittleEndian(state[16..]);
    }

    private bool ReadRecord(int size, out int offset)
    {
        offset = -1;
        if (Position >= Size)
        {
            return false;
        }
        int available = Math.Min(size, Size - Position);
        int start = Position;
        Position += available;
        if (available != size)
        {
            return false;
        }
        offset = start;
        return true;
    }

    private bool HasParameter(uint index)
    {
        if (_valueOffset < 0)
        {
            return false;
        }
        if (index >= ValueParameterCount)
        {
            Log.Error($"header [{Encoding.Latin1.GetString(Header.Span)}] value {Encoding.Latin1.GetString(Name.Span)} " +
                $"missing parameter {index}");
            return false;
        }
        return true;
    }

    private ReadOnlySpan<byte> Parameter(uint index, out byte type)
    {
        int offset = Math.Max(_parametersOffset, 0) + (int)index * ParameterSize;
        type = Data[offset];
        return Data.AsSpan(offset + 1, 4);
    }

    private Text StringOf(ReadOnlySpan<byte> bytes) => TextAt(_strings + BinaryPrimitives.ReadInt32LittleEndian(bytes));

    private int ReadUInt16(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(Data.AsSpan(offset));
}
