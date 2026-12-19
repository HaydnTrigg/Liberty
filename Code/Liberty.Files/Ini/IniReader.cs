using System;
using System.IO;
using Liberty.Files.Text;
using Liberty.Platform;

namespace Liberty.Files.Ini;

public readonly record struct IniPosition(int Section, int Entry, bool AtEnd)
{
    public static IniPosition Start { get; } = new(0, -1, false);
}

public class IniReader
{
    private IniDocument _document = IniDocument.Empty;

    public IniPosition Position { get; set; } = IniPosition.Start;

    public string FileName => _document.FileName;

    public bool IsEnd => Position.AtEnd || (Position.Entry < 0 ? Section.EndsFile : Entry.EndsFile);

    public string Header => Section.Name;

    public string Name => Entry.Name;

    public string Value => Entry.Value;

    public string Line => Position.Entry < 0 ? "" : $"{Entry.Name} = {Entry.Value}";

    public uint ParameterCount => (uint)Entry.Values.Length;

    private IniSection Section => Position.Section < _document.Sections.Count ? _document.Sections[Position.Section] : IniSection.None;

    private IniEntry Entry => Position.Entry >= 0 ? Section.Entries[Position.Entry] : IniEntry.None;

    public static Action? Opening { get; set; }

    public bool Open(string path)
    {
        Opening?.Invoke();
        byte[] content;
        try
        {
            content = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
        return content.Length != 0 && Load(IniDocument.Parse(content, path));
    }

    public bool Open(ReadOnlySpan<byte> text) => text.Length != 0 && Load(IniDocument.ParseText(text, ""));

    public void Close() => Load(IniDocument.Empty);

    public void Reset() => Position = IniPosition.Start;

    public bool FindHeader(string? name)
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

    public bool IsHeader(string? name) => string.Equals(Header, name, StringComparison.OrdinalIgnoreCase);

    public bool IsValue(string? name) => string.Equals(Name, name, StringComparison.OrdinalIgnoreCase);

    public bool ReadHeader()
    {
        bool found = Position.Section + 1 < _document.Sections.Count;
        Position = found ? new IniPosition(Position.Section + 1, -1, false) : new IniPosition(_document.Sections.Count, -1, true);
        return found;
    }

    public bool ReadValue()
    {
        if (Position.Entry + 1 < Section.Entries.Count)
        {
            Position = Position with { Entry = Position.Entry + 1 };
            return true;
        }
        if (Position.Section >= _document.Sections.Count - 1)
        {
            Position = Position with { AtEnd = true };
        }
        return false;
    }

    public bool IsEmpty(uint index) => index >= ParameterCount || _document.IsText && Entry.Values[index].Text.Length == 0;

    public bool GetBool(uint index)
    {
        IniValue value = Parameter(index);
        if (value.Kind != IniValueKind.Field)
        {
            return value.Bool;
        }
        string text = value.Text;
        if (AsciiCase.EqualsIgnoreCase(text, "true") || AsciiCase.EqualsIgnoreCase(text, "1"))
        {
            return true;
        }
        if (!AsciiCase.EqualsIgnoreCase(text, "false") && !AsciiCase.EqualsIgnoreCase(text, "0"))
        {
            Log.Error($"Invalid bool value {text} in .ini file {FileName}");
        }
        return false;
    }

    public int GetInt(uint index) => Parameter(index).Int;

    public float GetFloat(uint index) => Parameter(index).Float;

    public string GetString(uint index) => Parameter(index).String;

    private bool Load(IniDocument document)
    {
        _document = document;
        Reset();
        return true;
    }

    private IniValue Parameter(uint index)
    {
        IniValue[] values = Entry.Values;
        if (index < values.Length)
        {
            return values[index];
        }
        if (_document.IsText)
        {
            return IniValue.EmptyField;
        }
        if (Position.Entry >= 0)
        {
            Log.Error($"header [{Header}] value {Name} missing parameter {index}");
        }
        return IniValue.None;
    }
}
