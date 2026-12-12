using System.Collections.Generic;

namespace Liberty.Game.Common;

public class WeightedVector<T> : List<(T value, float weight)>
{
    public float GetSumOfWeights()
    {
        float sum = 0.0f;
        foreach ((T _, float weight) in this)
        {
            sum += weight;
        }
        return sum;
    }

    public int Pick()
    {
        float sum = GetSumOfWeights();
        if (sum == 0.0f)
        {
            return -1;
        }

        float pick = GameRandom.NextSingle() * sum;
        float total = 0.0f;
        for (int index = 0; index < Count; index++)
        {
            total += this[index].weight;
            if (pick <= total)
            {
                return index;
            }
        }
        return -1;
    }

    public WeightedVector<T> Clone()
    {
        WeightedVector<T> copy = [.. this];
        return copy;
    }

    public void CopyFrom(WeightedVector<T> other)
    {
        Clear();
        AddRange(other);
    }
}
