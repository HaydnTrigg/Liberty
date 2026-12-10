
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

    public void CopyFrom(string? name)
    {
        id = CreateID(name);
    }

    public static implicit operator ID_String(string? name) => new(name);

    public readonly uint get_id()
    {
        return id;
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
