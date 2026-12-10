using System;
using System.IO;
using System.Text;

namespace Liberty.Files.Ini;

public sealed class IniReader
{
    private readonly IniFile file;

    private IniReader(IniFile file)
    {
        this.file = file;
    }

    public const int StateSize = IniFile.StateSize;

    public string FileName => file.FileName;

    public bool IsBinary => file is BiniFile;

    public bool IsEnd => file.IsEnd;

    public int LineNumber => file.LineNumber;

    public string Header => Latin1(file.Header);

    public string Name => Latin1(file.Name);

    public string Value => Latin1(file.GetValue());

    public string Line => Latin1(file.GetLine());

    public uint ParameterCount => file.ParameterCount;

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

    public void Reset() => file.Reset();

    public bool ReadHeader() => file.ReadHeader();

    public bool ReadValue() => file.ReadValue();

    public bool FindHeader(string name)
    {
        Reset();
        while (ReadHeader())
        {
            if (IsHeader(name))
            {
                return true;
            }
        }
        return false;
    }

    public bool IsHeader(string name) => CNumbers.EqualsIgnoreCase(file.Header.Span, Encoding.Latin1.GetBytes(name));

    public bool IsValue(string name) => CNumbers.EqualsIgnoreCase(file.Name.Span, Encoding.Latin1.GetBytes(name));

    public bool IsEmpty(uint index) => file.IsEmpty(index);

    public bool GetBool(uint index) => file.GetBool(index);

    public int GetInt(uint index) => file.GetInt(index);

    public float GetFloat(uint index) => file.GetFloat(index);

    public string GetString(uint index) => Latin1(file.GetString(index));

    public void GetState(Span<byte> state) => file.GetState(state);

    public void SetState(ReadOnlySpan<byte> state) => file.SetState(state);

    public static string StringIndex(string text, uint index) =>
        Encoding.Latin1.GetString(CNumbers.StringIndex(Encoding.Latin1.GetBytes(text), index));

    public static double ParseNumber(string text) => CNumbers.ParseNumber(Encoding.Latin1.GetBytes(text));

    public static bool IsNumber(string text) => CNumbers.IsNumber(Encoding.Latin1.GetBytes(text));

    private static string Latin1(CText text) => Encoding.Latin1.GetString(text.Span);
}
