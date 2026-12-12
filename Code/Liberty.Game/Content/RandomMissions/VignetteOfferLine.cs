using System.Collections.Generic;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteOfferLine
{
    public VignetteOfferLine()
    {
        StringId = 0;
        GrammaticalNumber = 3;
    }

    public bool HasParameter(int parameter)
    {
        foreach (int value in Parameters)
        {
            if (value == parameter)
            {
                return true;
            }
        }
        return false;
    }

    public uint StringId;

    public int GrammaticalNumber;

    public List<int> Parameters = new();
}
