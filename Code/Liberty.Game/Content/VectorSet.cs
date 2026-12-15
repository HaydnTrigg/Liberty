namespace Liberty.Game.Content;

public static class VectorSet
{
    public static VectorSet<T> Intersection<T>(VectorSet<T> first, VectorSet<T> second)
    {
        VectorSet<T> result = new();
        foreach (T value in first)
        {
            if (second.Contains(value))
            {
                result.AddUnique(value);
            }
        }
        return result;
    }
}
