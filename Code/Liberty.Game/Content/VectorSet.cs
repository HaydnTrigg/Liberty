namespace Liberty.Game.Content;

public static class VectorSet
{
    public static VectorSet<uint> Intersection(VectorSet<uint> first, VectorSet<uint> second)
    {
        VectorSet<uint> result = new();
        foreach (uint value in first)
        {
            if (second.Contains(value))
            {
                result.AddUnique(value);
            }
        }
        return result;
    }
}
