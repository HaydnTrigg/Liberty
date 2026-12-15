namespace Liberty.Game.Content;

public class NpcPersonalityInfo : NpcObjectInfo, ICommReferrable
{
    public NpcPersonalityInfo()
    {
        StateGraph = -1;
        HasPersonality = false;
        ReputationGroup = ReputationGroupId.None;
    }

    public int StateGraph;

    public ShipAi.Personality Personality = new();

    public bool HasPersonality;

    public ReputationGroupId ReputationGroup;

    public CommReferrableState CommReferrableState { get; } = new();
}
