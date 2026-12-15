using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatAskForHelp : GcsLine
{
    public GcsCombatAskForHelp(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        NpcDirectives? npc = system.FindShip(Receiver);
        if (npc == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 4);
        AddLine(GcsLineParts.GetFactionLine(npc));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Designation, npc, null));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Wing, npc, "-"));
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_askforhelp", "-", Voice));
    }
}
