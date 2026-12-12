using System.Collections.Generic;

namespace Liberty.Rendering.Alchemy;

internal static class FxKeys
{
    public static int Insert<TKey>(List<TKey> keys, TKey key) where TKey : IFxTimedKey
    {
        int index = 0;
        while (index < keys.Count && !(key.Time < keys[index].Time))
        {
            index++;
        }
        keys.Insert(index, key);
        return index;
    }
}
