
namespace Liberty.Game.Common;

public partial struct ID_String
{
    public ID_String()
    {
        clear();
    }

    public ID_String(string? name)
    {
        id = CreateID(name);
    }

    public ID_String CopyFrom(string? name)
    {
        id = CreateID(name);
        return this;
    }

    public static implicit operator ID_String(string? name) => new(name);

    public readonly uint get_id()
    {
        return id;
    }

    public static bool operator ==(ID_String left, ID_String right)
    {
        return left.id == right.id;
    }

    public static bool operator !=(ID_String left, ID_String right)
    {
        return left.id != right.id;
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is ID_String other && id == other.id;
    }

    public override readonly int GetHashCode()
    {
        return (int)id;
    }

    public uint id;
}
