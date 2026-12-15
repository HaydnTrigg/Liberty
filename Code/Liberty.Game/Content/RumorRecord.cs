using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content;

public class RumorRecord : IOfferContent
{
    public RumorRecord()
    {
        Zero();
    }

    public StoryState FirstStoryState;
    public StoryState LastStoryState;
    public OfferReputationLevel ReputationLevel;
    public StringId[] Texts = new StringId[8];

    public void Zero()
    {
        FirstStoryState = StoryState.Base0Rank;
        LastStoryState = StoryState.Base0Rank;
        ReputationLevel = OfferReputationLevel.Level0;
        global::System.Array.Clear(Texts);
    }

    public bool Read(IniFileReader ini)
    {
        if (!StoryStates.Find(ini.GetValueString(0), ref FirstStoryState) ||
            !StoryStates.Find(ini.GetValueString(1), ref LastStoryState))
        {
            return false;
        }
        ReputationLevel = (OfferReputationLevel)ini.GetValueInt(2);
        if (ReputationLevel is < OfferReputationLevel.Level0 or > OfferReputationLevel.Level3)
        {
            return false;
        }

        uint count = 0;
        for (uint valueIndex = 3; count < (uint)Texts.Length && !ini.IsValueEmpty(valueIndex); valueIndex++)
        {
            Texts[count++] = (StringId)ini.GetValueInt(valueIndex);
        }
        return true;
    }

    public uint GetWeight(ContentPlayer player, float reputation)
    {
        StoryState state = player.StoryState;
        if (state < FirstStoryState || state > LastStoryState || reputation < ReputationLevels.Required[(int)ReputationLevel] || player.GetKnown(Texts[0]) != 0)
        {
            return 0;
        }

        if (FirstStoryState > StoryState.Base0Rank && LastStoryState < StoryState.End)
        {
            return 64;
        }
        return (uint)(((int)ReputationLevel + 1) * 5);
    }
}
