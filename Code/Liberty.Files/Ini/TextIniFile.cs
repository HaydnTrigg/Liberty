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
    private static TextBuffer? t_fieldText;

    private readonly TextBuffer _header = new(TextSize);
    private readonly TextBuffer _name = new(TextSize);
    private readonly TextBuffer _value = new(TextSize);
    private readonly TextBuffer _line = new(TextSize * 2 + 4);
    private readonly LineParser _parser = new();

    public TextIniFile(ReadOnlySpan<byte> content, string fileName) : base(content, fileName)
    {
        Reset();
    }

    public override bool IsEnd => Position >= Size;

    public override Text Header => _header.Text;

    public override Text Name => _name.Text;

    public override uint ParameterCount
    {
        get
        {
            ReadOnlySpan<byte> text = _value.Text.Span;
            return text.Length == 0 ? 0 : (uint)text.Count((byte)',') + 1;
        }
    }

    public override void Reset()
    {
        _header.Clear();
        Seek(0);
    }

    public override bool ReadHeader()
    {
        while (ReadLine())
        {
            _parser.SkipWhite();
            byte character = _parser.Current;
            if (character == 0 || character == ';' || !_parser.Skip((byte)'['))
            {
                continue;
            }
            _header.Set(_parser.ReadUpTo((byte)']'));
            if (_header.Text.Span is not [(byte)';', ..])
            {
                return true;
            }
        }
        _header.Clear();
        return false;
    }

    public override bool ReadValue()
    {
        while (true)
        {
            int start = Position;
            if (!ReadLine())
            {
                _name.Clear();
                return false;
            }
            _parser.SkipWhite();
            byte character = _parser.Current;
            if (character == 0 || character == ';')
            {
                continue;
            }
            if (character == '[')
            {
                Seek(start);
                return false;
            }
            _name.Set(_parser.ReadUpTo((byte)'=', (byte)';'));
            if (_parser.Skip((byte)'='))
            {
                _parser.SkipWhite();
                _value.Set(_parser.ReadUpTo((byte)';'));
            }
            else
            {
                _value.Clear();
            }
            return true;
        }
    }

    public override bool IsEmpty(uint index) => Numbers.CommaSeparatedField(_value.Text.Span, index).Length == 0;

    public override bool GetBool(uint index)
    {
        ReadOnlySpan<byte> text = Numbers.CommaSeparatedField(_value.Text.Span, index);
        if (Numbers.EqualsIgnoreCase(text, "true"u8) || Numbers.EqualsIgnoreCase(text, "1"u8))
        {
            return true;
        }
        if (!Numbers.EqualsIgnoreCase(text, "false"u8) && !Numbers.EqualsIgnoreCase(text, "0"u8))
        {
            Log.Error($"Invalid bool value {Encoding.Latin1.GetString(text)} in .ini file {FileName}");
        }
        return false;
    }

    public override int GetInt(uint index) => Numbers.ParseInt(Numbers.CommaSeparatedField(_value.Text.Span, index));

    public override float GetFloat(uint index) => (float)Numbers.ParseNumber(Numbers.CommaSeparatedField(_value.Text.Span, index));

    public override Text GetString(uint index) => CommaSeparatedField(_value.Text.Span, index);

    public override Text GetValue() => _value.Text;

    public override Text GetLine()
    {
        ReadOnlySpan<byte> nameText = _name.Text.Span;
        ReadOnlySpan<byte> valueText = _value.Text.Span;
        byte[] text = new byte[nameText.Length + 3 + valueText.Length];
        nameText.CopyTo(text);
        " = "u8.CopyTo(text.AsSpan(nameText.Length));
        valueText.CopyTo(text.AsSpan(nameText.Length + 3));
        _line.Set(text);
        return _line.Text;
    }

    public static Text CommaSeparatedField(ReadOnlySpan<byte> text, uint index)
    {
        t_fieldText ??= new TextBuffer(TextSize);
        t_fieldText.Set(Numbers.CommaSeparatedField(text, index));
        return t_fieldText.Text;
    }

    public override void GetState(Span<byte> state)
    {
        state[..StateSize].Clear();
        BinaryPrimitives.WriteInt32LittleEndian(state, Position);
        WriteText(state[sizeof(int)..], _header);
        WriteText(state[(sizeof(int) + TextSize)..], _name);
        WriteText(state[(sizeof(int) + 2 * TextSize)..], _value);
    }

    public override void SetState(ReadOnlySpan<byte> state)
    {
        Seek(BinaryPrimitives.ReadInt32LittleEndian(state));
        _header.Set(Numbers.ZeroTerminated(state.Slice(sizeof(int), TextSize)));
        _name.Set(Numbers.ZeroTerminated(state.Slice(sizeof(int) + TextSize, TextSize)));
        _value.Set(Numbers.ZeroTerminated(state.Slice(sizeof(int) + 2 * TextSize, TextSize)));
    }

    private static void WriteText(Span<byte> state, TextBuffer text)
    {
        ReadOnlySpan<byte> bytes = text.Text.Span;
        bytes[..Math.Min(bytes.Length, TextSize - 1)].CopyTo(state);
    }

    private bool ReadLine()
    {
        int start = Position;
        if (Position >= Size)
        {
            _parser.Set([]);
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
                int pairedLineEnd = character ^ ('\r' ^ '\n');
                if (index < length && text[index] == pairedLineEnd)
                {
                    index++;
                }
                next = index;
                break;
            }
        }
        _parser.Set(text[..end]);
        Seek(start + next);
        return true;
    }

    private sealed class LineParser
    {
        private readonly byte[] _buffer = new byte[LineLength + 1];
        private readonly byte[] _output = new byte[LineLength + 1];
        private int _length;
        private int _position;

        public byte Current => _position < _length ? _buffer[_position] : (byte)0;

        public void Set(ReadOnlySpan<byte> text)
        {
            text.CopyTo(_buffer);
            _buffer[text.Length] = 0;
            _length = text.Length;
            _position = 0;
        }

        public void SkipWhite()
        {
            while (_buffer[_position] is (byte)' ' or (byte)'\t')
            {
                _position++;
            }
        }

        public bool Skip(byte character)
        {
            if (_position < _length && _buffer[_position] == character)
            {
                _position++;
                return true;
            }
            return false;
        }

        public ReadOnlySpan<byte> ReadUpTo(byte terminator, byte otherTerminator = 0)
        {
            int count = 0;
            while (count < _length - _position && _buffer[_position + count] != terminator &&
                (otherTerminator == 0 || _buffer[_position + count] != otherTerminator))
            {
                count++;
            }
            _buffer.AsSpan(_position, count).CopyTo(_output);
            _position += count;
            while (count > 0 && _output[count - 1] is (byte)' ' or (byte)'\t')
            {
                count--;
            }
            return _output.AsSpan(0, count);
        }
    }
}
