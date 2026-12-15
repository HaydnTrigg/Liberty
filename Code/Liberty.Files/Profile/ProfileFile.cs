using System;
using System.IO;
using System.Text;

namespace Liberty.Files.Profile;

public sealed class ProfileFile
{
    private readonly byte[] _buffer;

    private const int ZeroPadding = 8;
    private const int LineBufferSize = 1024;

    private ProfileFile(ReadOnlySpan<byte> text)
    {
        _buffer = new byte[text.Length + ZeroPadding];
        text.CopyTo(_buffer.AsSpan(1));
        MarkSections();
    }

    public static ProfileFile? Dacom { get; private set; }

    public static bool OpenDacom(string path)
    {
        try
        {
            Dacom = new ProfileFile(File.ReadAllBytes(path));
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        return true;
    }

    private int FindSection(ReadOnlySpan<byte> name)
    {
        for (int section = NextSection(0); section != 0; section = NextSection(section))
        {
            if (EqualsIgnoreCase(ZeroTerminatedAt(section), name))
            {
                return section;
            }
        }
        return 0;
    }

    private uint ReadLine(int section, uint line, Span<byte> output, uint size, bool hasBuffer)
    {
        int start = GetLine(section, (int)line + 1);
        return start < 0 ? 0 : CopyLine(start, output, size, hasBuffer);
    }

    public ProfileSection? Section(string name)
    {
        int section = FindSection(Encoding.Latin1.GetBytes(name));
        if (section == 0)
        {
            return null;
        }
        StringBuilder text = new();
        byte[] line = new byte[LineBufferSize];
        for (uint number = 0; ReadLine(section, number, line, (uint)line.Length, true) is uint length and > 0; number++)
        {
            text.Append(Encoding.Latin1.GetString(line, 0, (int)length)).Append('\n');
        }
        return new ProfileSection(text.ToString());
    }

    private void MarkSections()
    {
        int position = 1;
        while (_buffer[position] == ' ')
        {
            position++;
        }
        do
        {
            if (_buffer[position] == '[')
            {
                int close = IndexOf(position, (byte)']');
                if (close >= 0)
                {
                    int newLine = IndexOf(position, (byte)'\n');
                    if (newLine < 0 || newLine > close)
                    {
                        _buffer[position - 1] = 0;
                        _buffer[position] = 0;
                        _buffer[close] = 0;
                        position = close + 1;
                    }
                }
            }
            position = GetLine(position, 1);
        }
        while (position >= 0);
    }

    private int GetLine(int position, int count)
    {
        while (count > 0)
        {
            int newLine = IndexOf(position, (byte)'\n');
            if (newLine < 0)
            {
                position += Length(position) + 1;
                if (_buffer[position] == 0)
                {
                    return -1;
                }
            }
            else
            {
                position = newLine + 1;
                switch (_buffer[position])
                {
                    case 0:
                        return -1;
                    case (byte)'\r':
                        position++;
                        break;
                }
                while (_buffer[position] == ' ')
                {
                    position++;
                }
                if (_buffer[position] == 0)
                {
                    return -1;
                }
                count--;
            }
        }
        return position;
    }

    private int NextSection(int position)
    {
        for (;;)
        {
            position += Length(position);
            if (_buffer[position + 1] != 0)
            {
                position++;
            }
            else if (_buffer[position + 2] != 0)
            {
                return position + 2;
            }
            else
            {
                return 0;
            }
        }
    }

    private uint CopyLine(int start, Span<byte> output, uint size, bool hasBuffer)
    {
        int newLine = IndexOf(start, (byte)'\n');
        uint length;
        if (newLine >= 0)
        {
            length = (uint)(newLine - start);
            if (length > 0 && _buffer[start + length - 1] == '\r')
            {
                length--;
            }
        }
        else
        {
            length = (uint)Length(start);
        }
        if (size < unchecked(length + 1))
        {
            length = unchecked(size - 1);
        }
        if (hasBuffer)
        {
            if (length == 0 && size > 1)
            {
                output[0] = (byte)' ';
                length++;
            }
            else
            {
                _buffer.AsSpan(start, (int)length).CopyTo(output);
            }
            output[(int)length] = 0;
        }
        else if (length == 0)
        {
            length++;
        }
        return length;
    }

    private int IndexOf(int position, byte value)
    {
        int index = ZeroTerminatedAt(position).IndexOf(value);
        return index < 0 ? -1 : position + index;
    }

    private int Length(int position) => ZeroTerminatedAt(position).Length;

    private ReadOnlySpan<byte> ZeroTerminatedAt(int position)
    {
        ReadOnlySpan<byte> rest = _buffer.AsSpan(position);
        int end = rest.IndexOf((byte)0);
        return end < 0 ? rest : rest[..end];
    }

    private static bool EqualsIgnoreCase(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }
        for (int index = 0; index < left.Length; index++)
        {
            if (ToLower(left[index]) != ToLower(right[index]))
            {
                return false;
            }
        }
        return true;
    }

    private static byte ToLower(byte value) => value is >= (byte)'A' and <= (byte)'Z' ? (byte)(value + 32) : value;
}
