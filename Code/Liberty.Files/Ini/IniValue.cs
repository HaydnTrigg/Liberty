using System;
using System.Globalization;
using Liberty.Files.Text;

namespace Liberty.Files.Ini;

internal enum IniValueKind : byte
{
    Byte,
    Int,
    Float,
    String,
    Field,
    None,
}

internal readonly struct IniValue(IniValueKind kind, int bits, string text)
{
    public static IniValue EmptyField { get; } = new(IniValueKind.Field, 0, "");

    public static IniValue None { get; } = new(IniValueKind.None, 0, "");

    public IniValueKind Kind { get; } = kind;

    public string Text => text ?? "";

    private float Single => BitConverter.Int32BitsToSingle(bits);

    public bool Bool => Kind switch
    {
        IniValueKind.Byte or IniValueKind.Int => bits != 0,
        IniValueKind.Float => Single != 0.0,
        IniValueKind.String => AsciiCase.EqualsIgnoreCase(Text, "true") ||
            !AsciiCase.EqualsIgnoreCase(Text, "false") && Numbers.ParseInt(Text) != 0,
        _ => false,
    };

    public int Int => Kind switch
    {
        IniValueKind.Byte or IniValueKind.Int => bits,
        IniValueKind.Float => Numbers.TruncateToInt(Single),
        IniValueKind.String or IniValueKind.Field => Numbers.ParseInt(Text),
        _ => 0,
    };

    public float Float => Kind switch
    {
        IniValueKind.Byte or IniValueKind.Int => bits,
        IniValueKind.Float => Single,
        IniValueKind.String => (float)Numbers.ParseDouble(Text),
        IniValueKind.Field => (float)Numbers.ParseNumber(Text),
        _ => 0.0f,
    };

    public string String => Kind switch
    {
        IniValueKind.Byte or IniValueKind.Int => bits.ToString(CultureInfo.InvariantCulture),
        IniValueKind.Float => Numbers.FormatG(Single),
        _ => Text,
    };
}
