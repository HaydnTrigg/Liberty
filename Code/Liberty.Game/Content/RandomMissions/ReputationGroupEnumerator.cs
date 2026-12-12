namespace Liberty.Game.Content.RandomMissions;

public class ReputationGroupEnumerator : Reputations.Enumerator
{
    public override bool Process(uint group)
    {
        Groups.AddUnique(group);
        return true;
    }

    public VectorSet<uint> Groups = new();
}
