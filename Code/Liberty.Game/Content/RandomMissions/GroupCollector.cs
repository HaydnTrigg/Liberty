namespace Liberty.Game.Content.RandomMissions;

public class GroupCollector : Reputations.Enumerator
{
    public override bool Process(ReputationGroupId group)
    {
        ContentModule.Current._factionGroups.AddUnique(group);
        return true;
    }
}
