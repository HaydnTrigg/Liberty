namespace Liberty.Game.Content.RandomMissions;

public struct VignetteRange
{
    public VignetteRange()
    {
        Low = 0.0f;
        High = 0.0f;
    }

    public VignetteRange(float low, float high)
    {
        this.Low = low;
        this.High = high;
    }

    public readonly bool Contains(float value)
    {
        return Low <= value && value <= High;
    }

    public static bool operator ==(VignetteRange left, VignetteRange right)
    {
        return right.Low == left.Low && right.High == left.High;
    }

    public static bool operator !=(VignetteRange left, VignetteRange right)
    {
        return !(left == right);
    }

    public override readonly bool Equals(object? value)
    {
        return value is VignetteRange other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return global::System.HashCode.Combine(Low, High);
    }

    [global::System.Diagnostics.CodeAnalysis.UnscopedRef]
    public void AddAssign(in VignetteRange other)
    {
        Low += other.Low;
        High += other.High;
    }

    public float Low;

    public float High;

    public readonly bool Overlaps(in VignetteRange other)
    {
        return Contains(other.Low) || Contains(other.High) || other.Contains(Low);
    }

    public void Read(IniFileReader ini)
    {
        Low = ini.GetValueFloat(0);
        High = ini.GetValueFloat(1);
    }
}
