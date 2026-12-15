using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Liberty.Files.Ini;

namespace Liberty.Game.Common;

public class CensusWriter
{
    private readonly System.IO.StreamWriter _file;
    private bool _failed;
    private string _path = "";
    private readonly System.Collections.Generic.Stack<int> _lengths = new();

    private CensusWriter(StreamWriter file)
    {
        _file = file;
    }

    public static CensusWriter? Create(string path)
    {
        try
        {
            return new CensusWriter(new StreamWriter(path, false, Encoding.Latin1) { NewLine = "\r\n" });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    public bool Close()
    {
        try
        {
            _file.Dispose();
        }
        catch (IOException)
        {
            _failed = true;
        }
        return !_failed;
    }

    public void Section(string? name)
    {
        Write($"[{name}]");
    }

    public void Push(string name)
    {
        _lengths.Push(_path.Length);
        if (_path.Length != 0 && !name.StartsWith('['))
        {
            _path += ".";
        }
        _path += name;
    }

    public void Pop()
    {
        if (_lengths.Count != 0)
        {
            _path = _path[.._lengths.Pop()];
        }
    }

    private void Line(string? key, string value)
    {
        bool dot = _path.Length != 0 && !string.IsNullOrEmpty(key) && key[0] != '[';
        Write($"{_path}{(dot ? "." : "")}{key} = {value}");
    }

    private void Write(string text)
    {
        try
        {
            _file.WriteLine(text);
        }
        catch (IOException)
        {
            _failed = true;
        }
    }

    public void Text(string? key, string? value)
    {
        if (value == null)
        {
            Line(key, "(null)");
            return;
        }

        StringBuilder quoted = new("\"");
        foreach (byte character in Encoding.Latin1.GetBytes(value))
        {
            if (character == 0)
            {
                break;
            }
            switch (character)
            {
                case (byte)'"':
                    quoted.Append("\\\"");
                    break;
                case (byte)'\\':
                    quoted.Append("\\\\");
                    break;
                case (byte)'\n':
                    quoted.Append("\\n");
                    break;
                case (byte)'\r':
                    quoted.Append("\\r");
                    break;
                case (byte)'\t':
                    quoted.Append("\\t");
                    break;
                default:
                    if (character < 0x20 || character >= 0x7F)
                    {
                        quoted.Append($"\\x{character:x2}");
                    }
                    else
                    {
                        quoted.Append((char)character);
                    }
                    break;
            }
        }
        quoted.Append('"');
        Line(key, quoted.ToString());
    }

    public void Wide(string? key, string? value)
    {
        if (value == null)
        {
            Line(key, "(null)");
            return;
        }

        StringBuilder narrow = new("\"");
        foreach (char character in value)
        {
            if (character == '\0')
            {
                break;
            }
            if (character >= 0x20 && character < 0x7F && character != '\\' && character != '"')
            {
                narrow.Append(character);
            }
            else
            {
                narrow.Append($"\\u{(int)character:x4}");
            }
        }
        narrow.Append('"');
        Line(key, narrow.ToString());
    }

    public void Integer(string? key, long value)
    {
        Line(key, value.ToString(CultureInfo.InvariantCulture));
    }

    public void Integer(string? key, StringId value)
    {
        Integer(key, (int)value);
    }

    public void Hex(string? key, uint value)
    {
        Line(key, $"0x{value:x8}");
    }

    public void Real(string? key, float value)
    {
        Line(key, FormatReal(value));
    }

    public void Double(string? key, double value)
    {
        Line(key, $"{FormatFloat(value, 17)} (0x{BitConverter.DoubleToUInt64Bits(value):x16})");
    }

    public void Flag(string? key, bool value)
    {
        Line(key, value ? "true" : "false");
    }

    public void Vector(string? key, in Vector value)
    {
        Line(key, $"{FormatReal(value.X)}, {FormatReal(value.Y)}, {FormatReal(value.Z)}");
    }

    public void Matrix(string? key, in Matrix3 value)
    {
        List<string> numbers = [];
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                numbers.Add(FormatReal(value[row, column]));
            }
        }
        Line(key, string.Join(", ", numbers));
    }

    public void Csys(string key, Csys value)
    {
        using CensusScope scope = new(this, key);
        Vector("pos", value.Position);
        Matrix("orient", value.Orientation);
    }

    internal static string FormatFloat(double value, int digits)
    {
        if (double.IsNaN(value))
        {
            return "nan";
        }
        if (double.IsInfinity(value))
        {
            return value < 0.0 ? "-inf" : "inf";
        }
        return Numbers.FormatG(value, digits, 2);
    }

    internal static string FormatReal(float value)
    {
        return $"{CensusWriter.FormatFloat(value, 9)} (0x{BitConverter.SingleToUInt32Bits(value):x8})";
    }
}
