namespace Liberty.Game.Server;

public class GroupEnumerator : Reputation.GroupCallback
{
    public GroupEnumerator(Reputations.Enumerator target)
    {
        Enumerator = target;
    }

    public override bool Process(ReputationGroupId group)
    {
        return Enumerator.Process(group);
    }

    public Reputations.Enumerator Enumerator;
}
