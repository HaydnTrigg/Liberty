namespace Liberty.Game.Common;

public struct IdString
{
    public IdString()
    {
        Clear();
    }

    public IdString(string? name)
    {
        Id = NicknameId.Create(name);
    }

    public void CopyFrom(string? name)
    {
        Id = NicknameId.Create(name);
    }

    public static implicit operator IdString(string? name) => new(name);

    public readonly uint GetId()
    {
        return Id;
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is IdString other && Id == other.Id;
    }

    public override readonly int GetHashCode()
    {
        return (int)Id;
    }

    public uint Id;

    public void Clear()
    {
        Id = 0;
    }

    public readonly bool IsEmpty()
    {
        return Id == 0;
    }

    public readonly string GetString()
    {
        return $"0x{Id:x}";
    }
}
