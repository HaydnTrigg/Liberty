using Liberty.Game.Content.Players;

namespace Liberty.Game.Content;

public class RumorRecord
{
    public RumorRecord()
    {
        Zero();
    }

    public int FirstStoryState;
    public int LastStoryState;
    public int ReputationLevel;
    public uint[] Texts = new uint[8];

    public void Zero()
    {
        FirstStoryState = 0;
        LastStoryState = 0;
        ReputationLevel = 0;
        global::System.Array.Clear(Texts);
    }

    public bool Read(IniFileReader ini)
    {
        if (!NamedValue.Find(StoryStates.Names, 43, ini.GetValueString(0), ref FirstStoryState) ||
            !NamedValue.Find(StoryStates.Names, 43, ini.GetValueString(1), ref LastStoryState))
        {
            return false;
        }
        ReputationLevel = ini.GetValueInt(2);
        if (ReputationLevel < 0 || ReputationLevel > 3)
        {
            return false;
        }

        uint count = 0;
        for (uint valueIndex = 3; count < (uint)Texts.Length && !ini.IsValueEmpty(valueIndex); valueIndex++)
        {
            Texts[count++] = (uint)ini.GetValueInt(valueIndex);
        }
        return true;
    }

    public uint GetWeight(ContentPlayer? player, float reputation)
    {
        int state = player!.StoryState;
        if (state < FirstStoryState || state > LastStoryState || reputation < ReputationLevels.Required[ReputationLevel] || player.GetKnown(Texts[0]) != 0)
        {
            return 0;
        }

        if (FirstStoryState > 0 && LastStoryState < StoryStates.End)
        {
            return 64;
        }
        return (uint)((ReputationLevel + 1) * 5);
    }
}
