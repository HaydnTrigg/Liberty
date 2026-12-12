using System.Collections.Generic;

namespace Liberty.Game.Content;

public class MissionRandomEncounter
{
    public MissionRandomEncounter()
    {
        NextGroup = 0;
        ShipsJoined = 0;
    }

    public string Name { get; set => field = NameLimits.Cut(value ?? "", NameLimits.ShortName); } = "";

    public bool Enabled;

    public IdString Id = new();

    public int NextGroup;

    public List<MissionWingGroup> Groups = new();

    public RandomEncounterParameters? Parameters;

    public RandomEncounterParameterizer? Parameterizer;

    public int ShipsJoined;
}
