using System;
using System.Buffers.Binary;
using System.Text;
using Liberty.Platform;

namespace Liberty.Files.Ini;

internal sealed class TextIniFile : IniFile
{
    public const int TextSize = 0x400;

    private const int LineLength = 1023;

    [ThreadStatic]
    private static TextBuffer? field;

    private readonly TextBuffer header = new(TextSize);
    private readonly TextBuffer name = new(TextSize);
    private readonly TextBuffer value = new(TextSize);
    private readonly TextBuffer line = new(TextSize * 2 + 4);
    private readonly LineParser parser = new();
    private uint lineNumber;

    public TextIniFile(ReadOnlySpan<byte> content, string fileName) : base(content, fileName)
    {
        Reset();
    }

    public override bool IsEnd => Position >= Size;

    public override int LineNumber => (int)lineNumber;

    public override CText Header => header.Text;

    public override CText Name => name.Text;

    public override uint ParameterCount
    {
        get
        {
            ReadOnlySpan<byte> text = value.Text.Span;
            return text.Length == 0 ? 0 : (uint)text.Count((byte)',') + 1;
        }
    }

    public override void Reset()
    {
        lineNumber = 0;
        header.Clear();
        Seek(0);
    }

    public override bool ReadHeader()
    {
        while (ReadLine())
        {
            parser.SkipWhite();
            byte character = parser.Current;
            if (character == 0 || character == ';' || !parser.Skip((byte)'['))
            {
                continue;
            }
            header.Set(parser.ReadTerminator((byte)']'));
            if (header.Text.Span is not [(byte)';', ..])
            {
                return true;
            }
        }
        header.Clear();
        return false;
    }

    public override bool ReadValue()
    {
        while (true)
        {
            uint startLine = lineNumber;
            int start = Position;
            if (!ReadLine())
            {
                name.Clear();
                return false;
            }
            parser.SkipWhite();
            byte character = parser.Current;
            if (character == 0 || character == ';')
            {
                continue;
            }
            if (character == '[')
            {
                lineNumber = startLine;
                Seek(start);
                return false;
            }
            name.Set(parser.ReadTerminator((byte)'=', (byte)';'));
            if (parser.Skip((byte)'='))
            {
                parser.SkipWhite();
                value.Set(parser.ReadTerminator((byte)';'));
            }
            else
            {
                value.Clear();
            }
            return true;
        }
    }

    public override bool IsEmpty(uint index) => CNumbers.StringIndex(value.Text.Span, index).Length == 0;

    public override bool GetBool(uint index)
    {
        ReadOnlySpan<byte> text = CNumbers.StringIndex(value.Text.Span, index);
        if (CNumbers.EqualsIgnoreCase(text, "true"u8) || CNumbers.EqualsIgnoreCase(text, "1"u8))
        {
            return true;
        }
        if (!CNumbers.EqualsIgnoreCase(text, "false"u8) && !CNumbers.EqualsIgnoreCase(text, "0"u8))
        {
            Log.Error($"Invalid bool value {Encoding.Latin1.GetString(text)} in .ini file {FileName}");
        }
        return false;
    }

    public override int GetInt(uint index) => CNumbers.LegacyAtoi(CNumbers.StringIndex(value.Text.Span, index));

    public override float GetFloat(uint index) => (float)CNumbers.ParseNumber(CNumbers.StringIndex(value.Text.Span, index));

    public override CText GetString(uint index) => StringIndex(value.Text.Span, index);

    public override CText GetValue() => value.Text;

    public override CText GetLine()
    {
        ReadOnlySpan<byte> nameText = name.Text.Span;
        ReadOnlySpan<byte> valueText = value.Text.Span;
        byte[] text = new byte[nameText.Length + 3 + valueText.Length];
        nameText.CopyTo(text);
        " = "u8.CopyTo(text.AsSpan(nameText.Length));
        valueText.CopyTo(text.AsSpan(nameText.Length + 3));
        line.Set(text);
        return line.Text;
    }

    public static CText StringIndex(ReadOnlySpan<byte> text, uint index)
    {
        field ??= new TextBuffer(TextSize);
        field.Set(CNumbers.StringIndex(text, index));
        return field.Text;
    }

    public override void GetState(Span<byte> state)
    {
        state[..StateSize].Clear();
        BinaryPrimitives.WriteInt32LittleEndian(state, Position);
        BinaryPrimitives.WriteUInt32LittleEndian(state[4..], lineNumber);
        WriteText(state[12..], header);
        WriteText(state[(12 + TextSize)..], name);
        WriteText(state[(12 + 2 * TextSize)..], value);
    }

    public override void SetState(ReadOnlySpan<byte> state)
    {
        Seek(BinaryPrimitives.ReadInt32LittleEndian(state));
        lineNumber = BinaryPrimitives.ReadUInt32LittleEndian(state[4..]);
        header.Set(CNumbers.CString(state.Slice(12, TextSize)));
        name.Set(CNumbers.CString(state.Slice(12 + TextSize, TextSize)));
        value.Set(CNumbers.CString(state.Slice(12 + 2 * TextSize, TextSize)));
    }

    private static void WriteText(Span<byte> state, TextBuffer text)
    {
        ReadOnlySpan<byte> bytes = text.Text.Span;
        bytes[..Math.Min(bytes.Length, TextSize - 1)].CopyTo(state);
    }

    private bool ReadLine()
    {
        int start = Position;
        lineNumber++;
        if (Position >= Size)
        {
            parser.Set([]);
            return false;
        }
        int length = Math.Min(LineLength, Size - Position);
        ReadOnlySpan<byte> text = Data.AsSpan(Position, length);
        int end = length;
        int next = length;
        for (int index = 0; index < length; index++)
        {
            byte character = text[index];
            if (character is (byte)'\r' or (byte)'\n')
            {
                end = index++;
                if (index < length && text[index] == (character ^ ('\r' ^ '\n')))
                {
                    index++;
                }
                next = index;
                break;
            }
        }
        parser.Set(text[..end]);
        Seek(start + next);
        return true;
    }

    private sealed class LineParser
    {
        private readonly byte[] buffer = new byte[LineLength + 1];
        private readonly byte[] output = new byte[LineLength + 1];
        private int length;
        private int position;

        public byte Current => position < length ? buffer[position] : (byte)0;

        public void Set(ReadOnlySpan<byte> text)
        {
            text.CopyTo(buffer);
            buffer[text.Length] = 0;
            length = text.Length;
            position = 0;
        }

        public void SkipWhite()
        {
            while (buffer[position] is (byte)' ' or (byte)'\t')
            {
                position++;
            }
        }

        public bool Skip(byte character)
        {
            if (position < length && buffer[position] == character)
            {
                position++;
                return true;
            }
            return false;
        }

        public ReadOnlySpan<byte> ReadTerminator(byte terminator, byte otherTerminator = 0)
        {
            int count = 0;
            while (count < length - position && buffer[position + count] != terminator &&
                (otherTerminator == 0 || buffer[position + count] != otherTerminator))
            {
                count++;
            }
            buffer.AsSpan(position, count).CopyTo(output);
            position += count;
            while (count > 0 && output[count - 1] is (byte)' ' or (byte)'\t')
            {
                count--;
            }
            return output.AsSpan(0, count);
        }
    }
}
