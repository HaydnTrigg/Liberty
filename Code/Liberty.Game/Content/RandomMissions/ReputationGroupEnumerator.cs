namespace Liberty.Game.Content.RandomMissions;

public class ReputationGroupEnumerator : Reputations.Enumerator
{
    public override bool Process(ReputationGroupId group)
    {
        Groups.AddUnique(group);
        return true;
    }

    public VectorSet<ReputationGroupId> Groups = new();
}
