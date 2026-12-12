using System.Collections.Generic;

namespace Liberty.Game.Content;

public class WeightedList<T> : List<(T Value, float Weight)>
{
    public int Pick()
    {
        float sum = 0.0f;
        foreach ((T Value, float Weight) entry in this)
        {
            sum += entry.Weight;
        }
        if (sum == 0.0f)
        {
            return -1;
        }

        float pick = GameRandom.NextSingle() * sum;
        sum = 0.0f;
        for (int index = 0; index < Count; index++)
        {
            sum += this[index].Weight;
            if (pick <= sum)
            {
                return index;
            }
        }
        return -1;
    }
}
