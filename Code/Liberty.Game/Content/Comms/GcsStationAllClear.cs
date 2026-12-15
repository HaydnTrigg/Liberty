using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsStationAllClear : GcsLine
{
    public GcsStationAllClear(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatDock))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 4);
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_attentionallunits", "-", Voice));
        Lines.Add(GameApi.GetNicknameId("gcs_misc_thisis+"));
        AddLine(GcsLineParts.GetDestinationLine(Sender));
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_announce_allclear", "-", Voice));
    }
}
