namespace Liberty.Game.Server.Players;

public class CharacterRelationCopier : Reputation.GroupCallback
{
    public CharacterRelationCopier(CharacterData target, ReputationGroupId group)
    {
        Character = target;
        Affiliation = group;
    }

    public override bool Process(ReputationGroupId group)
    {
        Reputation.Relation relation = new Reputation.Relation();
        relation.Group = group;
        relation.Feelings = 0.0f;
        Reputation.GetFeelingsTowards(group, Affiliation, ref relation.Feelings);
        if (relation.Feelings >= 1.0f)
        {
            relation.Feelings = 0.95f;
        }
        Character.Relations.Add(relation);
        return true;
    }

    public CharacterData Character;
    public ReputationGroupId Affiliation;
}
