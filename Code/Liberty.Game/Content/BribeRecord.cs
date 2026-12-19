using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class BribeRecord
{
    public uint Cost;
    public ReputationGroupId Faction;
    public StringId TextId;

    public BribeRecord Clone()
    {
        BribeRecord copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(BribeRecord other)
    {
        Cost = other.Cost;
        Faction = other.Faction;
        TextId = other.TextId;
    }

    public bool IsAvailable(ContentPlayer player)
    {
        float reputation = 0.0f;
        int reputationId = player.GetReputation();
        Reputations.GetReputation(reputationId, Faction, ref reputation);
        return reputation < ReputationScale.Friendly;
    }

    public bool Read(IniReader ini)
    {
        if (!Reputations.GetReputationGroup(ref Faction, ini.GetString(0)))
        {
            return false;
        }

        Cost = (uint)ini.GetInt(1);
        if (Cost == 0)
        {
            return false;
        }

        TextId = (StringId)ini.GetInt(2);
        return true;
    }
}
