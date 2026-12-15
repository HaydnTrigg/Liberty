using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsStationEngage : GcsLine
{
    public GcsStationEngage(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatDock))
        {
            return;
        }

        string baseLine = GcsLineParts.GetDestinationLine(Sender);
        if (baseLine.Length == 0)
        {
            return;
        }

        switch (GameRandom.Index(2))
        {
            case 0:
                GcsLineParts.BeginLine(this, 1);
                AddLine(GcsLineParts.GetLineVariant("gcs_combat_manturrets", "-", Voice));
                break;

            case 1:
                GcsLineParts.BeginLine(this, 4);
                AddLine(GcsLineParts.GetLineVariant("gcs_combat_attentionallunits", "-", Voice));
                Lines.Add(GameApi.GetNicknameId("gcs_misc_thisis+"));
                AddLine(baseLine);
                AddLine(GcsLineParts.GetLineVariant("gcs_combat_announce_engage", "-", Voice));
                break;
        }
    }
}
