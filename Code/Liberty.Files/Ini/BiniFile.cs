using System;
using System.Buffers.Binary;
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

    private readonly int strings;
    private readonly TextBuffer parameterText = new(64);
    private readonly TextBuffer valueText = new(0x100);
    private readonly TextBuffer line = new(0x200);
    private int block = -1;
    private short valueIndex;
    private int value = -1;
    private int valueData = -1;

    public BiniFile(ReadOnlySpan<byte> content, string fileName) : base(content, fileName)
    {
        strings = (int)BinaryPrimitives.ReadUInt32LittleEndian(content[8..]);
        Seek(HeaderSize);
    }

    public static bool IsBinary(ReadOnlySpan<byte> content) =>
        content.Length >= HeaderSize && BinaryPrimitives.ReadUInt32LittleEndian(content) == Signature &&
        BinaryPrimitives.ReadUInt32LittleEndian(content[8..]) < (uint)content.Length;

    public override bool IsEnd => Position >= strings;

    public override int LineNumber
    {
        get
        {
            Log.Warning("INI_Reader behavior here differs from traditional behavior.");
            return 0;
        }
    }

    public override CText Header => block < 0 ? Empty.Text : TextAt(strings + ReadUInt16(block));

    public override CText Name => value < 0 ? Empty.Text : TextAt(strings + ReadUInt16(value));

    public override uint ParameterCount => value < 0 ? 0u : ValueCount;

    private int BlockCount => ReadUInt16(block + 2);

    private byte ValueCount => Data[value + 2];

    public override void Reset()
    {
        block = -1;
        value = -1;
        Seek(HeaderSize);
    }

    public override bool ReadHeader()
    {
        if (block >= 0)
        {
            while (valueIndex < BlockCount)
            {
                if (ReadRecord(ValueSize, out value))
                {
                    Seek(Position + ValueCount * ParameterSize);
                }
                valueIndex++;
            }
        }
        block = -1;
        value = -1;
        if (Position < strings && ReadRecord(BlockSize, out block))
        {
            valueIndex = 0;
            return true;
        }
        return false;
    }

    public override bool ReadValue()
    {
        if (block < 0 || valueIndex >= BlockCount || !ReadRecord(ValueSize, out value))
        {
            return false;
        }
        int length = ValueCount * ParameterSize;
        valueData = Position < Size ? Position : -1;
        Seek(Position + length);
        valueIndex++;
        return true;
    }

    public override bool IsEmpty(uint index) => value < 0 || index >= ValueCount;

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
                return CNumbers.ReadFloat(bytes) != 0.0;
            case StringParameter:
                ReadOnlySpan<byte> text = StringOf(bytes).Span;
                if (CNumbers.EqualsIgnoreCase(text, "true"u8))
                {
                    return true;
                }
                return !CNumbers.EqualsIgnoreCase(text, "false"u8) && CNumbers.LegacyAtoi(text) != 0;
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
            FloatParameter => CNumbers.LegacyFtol(CNumbers.ReadFloat(bytes)),
            StringParameter => CNumbers.LegacyAtoi(StringOf(bytes).Span),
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
            FloatParameter => CNumbers.ReadFloat(bytes),
            StringParameter => (float)CNumbers.Atof(StringOf(bytes).Span),
            _ => 0.0f,
        };
    }

    public override CText GetString(uint index)
    {
        if (!HasParameter(index))
        {
            return Empty.Text;
        }
        ReadOnlySpan<byte> bytes = Parameter(index, out byte type);
        switch (type)
        {
            case ByteParameter:
                parameterText.Set(Encoding.ASCII.GetBytes(bytes[0].ToString()));
                break;
            case IntParameter:
                parameterText.Set(Encoding.ASCII.GetBytes(BinaryPrimitives.ReadInt32LittleEndian(bytes).ToString()));
                break;
            case FloatParameter:
                parameterText.Set(Encoding.ASCII.GetBytes(CNumbers.FormatG(CNumbers.ReadFloat(bytes))));
                break;
            case StringParameter:
                return StringOf(bytes);
            default:
                parameterText.Clear();
                break;
        }
        return parameterText.Text;
    }

    public override CText GetValue()
    {
        byte[] text = [];
        for (uint index = 0; value >= 0 && index < ValueCount; index++)
        {
            ReadOnlySpan<byte> parameter = GetString(index).Span;
            text = index == 0 ? parameter.ToArray() : [.. text, .. ", "u8, .. parameter];
        }
        valueText.Set(text);
        return valueText.Text;
    }

    public override CText GetLine()
    {
        if (value < 0)
        {
            return Empty.Text;
        }
        line.Set([.. Name.Span, .. " = "u8, .. GetValue().Span]);
        return line.Text;
    }

    public override void GetState(Span<byte> state)
    {
        state[..StateSize].Clear();
        BinaryPrimitives.WriteInt32LittleEndian(state, Position);
        BinaryPrimitives.WriteInt32LittleEndian(state[4..], block);
        BinaryPrimitives.WriteInt16LittleEndian(state[8..], valueIndex);
        BinaryPrimitives.WriteInt32LittleEndian(state[12..], value);
        BinaryPrimitives.WriteInt32LittleEndian(state[16..], valueData);
    }

    public override void SetState(ReadOnlySpan<byte> state)
    {
        Seek(BinaryPrimitives.ReadInt32LittleEndian(state));
        block = BinaryPrimitives.ReadInt32LittleEndian(state[4..]);
        valueIndex = BinaryPrimitives.ReadInt16LittleEndian(state[8..]);
        value = BinaryPrimitives.ReadInt32LittleEndian(state[12..]);
        valueData = BinaryPrimitives.ReadInt32LittleEndian(state[16..]);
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
        if (value < 0)
        {
            return false;
        }
        if (index >= ValueCount)
        {
            Log.Error($"header [{Encoding.Latin1.GetString(Header.Span)}] value {Encoding.Latin1.GetString(Name.Span)} " +
                $"missing parameter {index}");
            return false;
        }
        return true;
    }

    private ReadOnlySpan<byte> Parameter(uint index, out byte type)
    {
        int offset = Math.Max(valueData, 0) + (int)index * ParameterSize;
        type = Data[offset];
        return Data.AsSpan(offset + 1, 4);
    }

    private CText StringOf(ReadOnlySpan<byte> bytes) => TextAt(strings + BinaryPrimitives.ReadInt32LittleEndian(bytes));

    private int ReadUInt16(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(Data.AsSpan(offset));
}
