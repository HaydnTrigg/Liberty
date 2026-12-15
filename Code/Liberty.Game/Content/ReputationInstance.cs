namespace Liberty.Game.Content;

public class ReputationInstance : IReferenceCounted
{
    public int Reputation;

    public int ReferenceCount { get; set; } = 1;

    public ReputationInstance()
    {
        Reputation = -1;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public int GetReputation()
    {
        return Reputation;
    }

    public ReputationGroupId GetAffiliation()
    {
        ReputationGroupId affiliation = default;
        Reputations.GetAffiliation(GetReputation(), ref affiliation);
        return affiliation;
    }
}
