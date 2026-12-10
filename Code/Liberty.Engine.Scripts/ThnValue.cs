namespace Liberty.Engine.Thorn;

public enum ThnKind
{
    Nil,

    Number,

    String,

    Table,
}

public readonly struct ThnValue
{
    private readonly object? reference;

    private ThnValue(double number, object? reference, ThnKind kind)
    {
        Number = number;
        this.reference = reference;
        Kind = kind;
    }

    public ThnKind Kind { get; }

    public double Number { get; }

    public string? String => reference as string;

    public ThnTable? Table => reference as ThnTable;

    public bool IsNil => Kind == ThnKind.Nil;

    public static implicit operator ThnValue(double number) => new(number, null, ThnKind.Number);

    public static implicit operator ThnValue(string text) => new(0, text, ThnKind.String);

    public static implicit operator ThnValue(ThnTable table) => new(0, table, ThnKind.Table);
}
