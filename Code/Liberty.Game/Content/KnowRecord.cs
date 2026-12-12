using Liberty.Game.Content.Players;

namespace Liberty.Game.Content;

public class KnowRecord
{
    public bool Equal(KnowRecord other)
    {
        return Cost == other.Cost && Knowledge == other.Knowledge && Text == other.Text && ReputationLevel == other.ReputationLevel;
    }

    public uint Cost;

    public uint Knowledge;

    public int Text;

    public uint ReputationLevel;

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

    public bool IsAvailable(ContentPlayer? player, float reputation)
    {
        return reputation >= ReputationLevels.Required[(int)ReputationLevel] && !player!.Knows(Knowledge);
    }

    public bool Read(IniFileReader ini)
    {
        Text = ini.GetValueInt(0);
        Knowledge = (uint)ini.GetValueInt(1);
        Cost = (uint)ini.GetValueInt(2);
        ReputationLevel = (uint)ini.GetValueInt(3);
        return ReputationLevel < 4;
    }
}
