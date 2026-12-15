using System.Collections.Generic;

using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteOfferLine
{
    public VignetteOfferLine()
    {
        StringId = StringId.None;
        GrammaticalNumber = GrammaticalNumber.Any;
    }

    public bool HasParameter(EncounterTextParameter parameter)
    {
        foreach (EncounterTextParameter value in Parameters)
        {
            if (value == parameter)
            {
                return true;
            }
        }
        return false;
    }

    public StringId StringId;

    public GrammaticalNumber GrammaticalNumber;

    public List<EncounterTextParameter> Parameters = new();
}
