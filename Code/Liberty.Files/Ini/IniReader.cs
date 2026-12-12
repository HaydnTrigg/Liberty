using System;
using System.IO;
using System.Text;

namespace Liberty.Files.Ini;

public sealed class IniReader
{
    private readonly IniFile _file;

    private IniReader(IniFile file)
    {
        _file = file;
    }

    public const int StateSize = IniFile.StateSize;

    public string FileName => _file.FileName;

    public bool IsEnd => _file.IsEnd;

    public string Header => FromLatin1(_file.Header);

    public string Name => FromLatin1(_file.Name);

    public string Value => FromLatin1(_file.GetValue());

    public string Line => FromLatin1(_file.GetLine());

    public uint ParameterCount => _file.ParameterCount;

    public static IniReader? Open(string path)
    {
        byte[] content;
        try
        {
            content = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
        if (content.Length == 0)
        {
            return null;
        }
        return new IniReader(BiniFile.IsBinary(content) ? new BiniFile(content, path) : new TextIniFile(content, path));
    }

    public static IniReader? FromText(ReadOnlySpan<byte> text) =>
        text.Length == 0 ? null : new IniReader(new TextIniFile(text, ""));

    public void Reset() => _file.Reset();

    public bool ReadHeader() => _file.ReadHeader();

    public bool ReadValue() => _file.ReadValue();

    public bool IsEmpty(uint index) => _file.IsEmpty(index);

    public bool GetBool(uint index) => _file.GetBool(index);

    public int GetInt(uint index) => _file.GetInt(index);

    public float GetFloat(uint index) => _file.GetFloat(index);

    public string GetString(uint index) => FromLatin1(_file.GetString(index));

    public void GetState(Span<byte> state) => _file.GetState(state);

    public void SetState(ReadOnlySpan<byte> state) => _file.SetState(state);

    public static string CommaSeparatedField(string text, uint index) =>
        Encoding.Latin1.GetString(Numbers.CommaSeparatedField(Encoding.Latin1.GetBytes(text), index));

    public static double ParseNumber(string text) => Numbers.ParseNumber(Encoding.Latin1.GetBytes(text));

    public static bool IsNumber(string text) => Numbers.IsNumber(Encoding.Latin1.GetBytes(text));

    private static string FromLatin1(Text text) => Encoding.Latin1.GetString(text.Span);
}
