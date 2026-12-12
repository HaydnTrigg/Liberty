namespace Liberty.Game.Content;

public class NpcPersonalityInfo : NpcObjectInfo, ICommReferrable
{
    public NpcPersonalityInfo()
    {
        StateGraph = -1;
        HasPersonality = false;
        ReputationGroup = unchecked((uint)-1);
    }

    public int StateGraph;

    public ShipAi.Personality Personality = new();

    public bool HasPersonality;

    public uint ReputationGroup;

    public CommReferrableState CommReferrableState { get; } = new();
}
