using System;

namespace Liberty.Files.Ini;

internal abstract class IniFile
{
    private const int Padding = 16;

    protected IniFile(ReadOnlySpan<byte> content, string fileName)
    {
        Data = new byte[content.Length + Padding];
        content.CopyTo(Data);
        Size = content.Length;
        FileName = fileName;
    }

    public const int StateSize = 12 + 3 * TextIniFile.TextSize;

    protected static readonly TextBuffer Empty = new(1);

    public string FileName { get; }

    protected byte[] Data { get; }

    protected int Size { get; }

    protected int Position { get; set; }

    public abstract bool IsEnd { get; }

    public abstract int LineNumber { get; }

    public abstract CText Header { get; }

    public abstract CText Name { get; }

    public abstract uint ParameterCount { get; }

    public abstract void Reset();

    public abstract bool ReadHeader();

    public abstract bool ReadValue();

    public abstract bool IsEmpty(uint index);

    public abstract bool GetBool(uint index);

    public abstract int GetInt(uint index);

    public abstract float GetFloat(uint index);

    public abstract CText GetString(uint index);

    public abstract CText GetValue();

    public abstract CText GetLine();

    public abstract void GetState(Span<byte> state);

    public abstract void SetState(ReadOnlySpan<byte> state);

    protected void Seek(int offset) => Position = Math.Min(offset, Size);

    protected CText TextAt(int offset) => new(Data, offset);
}
