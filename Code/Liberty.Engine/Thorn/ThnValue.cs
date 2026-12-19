namespace Liberty.Engine.Thorn;

public readonly record struct ThnValue
{
    private readonly object? _reference;

    private ThnValue(double number, object? reference, ThnKind kind)
    {
        Number = number;
        _reference = reference;
        Kind = kind;
    }

    public ThnKind Kind { get; }

    public double Number { get; }

    public string? String => _reference as string;

    public ThnTable? Table => _reference as ThnTable;

    public bool IsNil => Kind == ThnKind.Nil;

    public static implicit operator ThnValue(double number) => new(number, null, ThnKind.Number);

    public static implicit operator ThnValue(string text) => new(0, text, ThnKind.String);

    public static implicit operator ThnValue(ThnTable table) => new(0, table, ThnKind.Table);
}
