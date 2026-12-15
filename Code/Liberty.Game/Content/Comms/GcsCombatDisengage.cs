using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatDisengage : GcsLine
{
    public GcsCombatDisengage(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatLevel1))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 2);
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_order_disengage", "-", Voice));
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_announce_allclear", "-", Voice));
    }
}
