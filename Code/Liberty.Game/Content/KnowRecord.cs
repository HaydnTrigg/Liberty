using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class KnowRecord : IOfferContent
{
    public bool Equal(KnowRecord other)
    {
        return Cost == other.Cost && Knowledge == other.Knowledge && Text == other.Text && ReputationLevel == other.ReputationLevel;
    }

    public uint Cost;

    public StringId Knowledge;

    public StringId Text;

    public OfferReputationLevel ReputationLevel;

    public KnowRecord Clone()
    {
        KnowRecord copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(KnowRecord other)
    {
        Cost = other.Cost;
        Knowledge = other.Knowledge;
        Text = other.Text;
        ReputationLevel = other.ReputationLevel;
    }

    public bool IsAvailable(ContentPlayer player, float reputation)
    {
        return reputation >= ReputationLevels.Required[(int)ReputationLevel] && !player.Knows(Knowledge);
    }

    public bool Read(IniReader ini)
    {
        Text = (StringId)ini.GetInt(0);
        Knowledge = (StringId)ini.GetInt(1);
        Cost = (uint)ini.GetInt(2);
        ReputationLevel = (OfferReputationLevel)ini.GetInt(3);
        return ReputationLevel is >= OfferReputationLevel.Level0 and <= OfferReputationLevel.Level3;
    }
}
