using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatComingIn : GcsLine
{
    public GcsCombatComingIn(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        NpcDirectives? npc = system.FindShip(Sender);
        if (npc == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 2);
        AddLine(GcsLineParts.GetLineVariant("gcs_misc_ack", "-", Voice));
        AddLine(GcsLineParts.GetLineVariant(GcsLineParts.NumberLine("gcs_combat_comingin", GcsSpeakers.InGroup(npc), ""), "-", Voice));
    }
}
