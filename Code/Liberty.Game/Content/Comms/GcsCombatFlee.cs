using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatFlee : GcsLine
{
    public GcsCombatFlee(SystemInfo system, ObjectId sender, ObjectId receiver, ShipAi.IContentCallback.FleeReason reason) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 2);
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_announce_flee", "-", Voice));
        AddLine(GcsLineParts.FleeReasonLine(reason, Voice));
    }
}
