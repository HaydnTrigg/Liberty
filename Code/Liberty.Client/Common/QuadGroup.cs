namespace Liberty.Client.Common;

public struct QuadGroup
{
    public QuadGroup(uint crc)
    {
        _crc = crc;
    }

    public QuadGroup(string? name)
    {
        _crc = global::Liberty.Engine.Components.DacomCrc.Compute(name!);
    }

    public static bool operator ==(QuadGroup left, QuadGroup right)
    {
        return left._crc == right._crc;
    }

    public override readonly bool Equals(object? value)
    {
        return value is QuadGroup other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return (int)_crc;
    }

    public static bool operator !=(QuadGroup left, QuadGroup right)
    {
        return left._crc != right._crc;
    }

    private uint _crc;
}
