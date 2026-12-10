
namespace Liberty.Game.Content;
using static Liberty.Game.Content.MissionScripts_cpp;

public static partial class Globals
{
    public static void AddMissionScripts(Character character, CharacterBehaviorDescription desc, uint posture, MPlayer? player)
    {
        desc.offerType = 3;
        AddScript(desc, SEGMENT_F01jG, character, posture, 0);

        if (!IsNullID(player!.get_mission()))
        {
            AddScript(desc, SEGMENT_F04fG, character, posture, 0);
            return;
        }

        MissionOffer? offer = character.offer.mission;
        FmtStr text = new();
        int reason = 0;
        if (offer!.mission!.accept(offer.parms, text, ref reason))
        {
            AddMissionAcceptScripts(character, desc, posture, player, offer);
            return;
        }

        switch (reason)
        {
            case 1:
                AddScript(desc, SEGMENT_F04dG, character, posture, 0);
                break;
            case 2:
                AddScript(desc, SEGMENT_F04aG, character, posture, 0);
                break;
        }
    }
}

internal static partial class MissionScripts_cpp
{
    internal static void AddMissionAcceptScripts(Character character, CharacterBehaviorDescription desc, uint posture, MPlayer? player, MissionOffer? offer)
    {
        RandomMissionInfo? info = (RandomMissionInfo?)offer!.parms;

        if (!Pub.SinglePlayer())
        {
            AddScript(desc, SEGMENT_F06aP, character, posture, 0);
        }
        else
        {
            AddScript(desc, SEGMENT_F04gP, character, posture, 0);

            int difficulty = CompareMissionDifficulty(player, info!.difficulty);
            if (difficulty < 0)
            {
                AddScript(desc, SEGMENT_F05aG, character, posture, 0);
            }
            else if (difficulty == 0)
            {
                AddScript(desc, SEGMENT_F05bG, character, posture, 0);
            }
            else
            {
                AddScript(desc, SEGMENT_F05cG, character, posture, 0);
            }
        }

        AddScript(desc, SEGMENT_C01aR, character, posture, 1);
        AddScript(desc, SEGMENT_F07aP, character, posture, 2);
        AddScript(desc, SEGMENT_F10aR, character, posture, 2);
        AddScript(desc, SEGMENT_F07cP, character, posture, 3);
        AddScript(desc, Pub.SinglePlayer() ? SEGMENT_F10bR : SEGMENT_F10bRm, character, posture, 3);
        AddScript(desc, SEGMENT_F04fG, character, posture, 6);
        desc.text1.CopyFrom(info!.text);
    }
}
