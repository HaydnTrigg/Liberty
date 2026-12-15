using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsDockHailReceived : GcsLine
{
    public GcsDockHailReceived(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        NpcDirectives? npc = system.FindShip(Receiver);
        if (npc == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.HailDock))
        {
            System = null;
            return;
        }

        GcsLineParts.BeginLine(this, 5);
        AddLine(GcsLineParts.GetLineVariant("gcs_dockhail_dock_transreceived", "+", Voice));
        AddLine(GcsLineParts.GetFactionLine(npc));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Designation, npc, null));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Wing, npc, "-"));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockhail_dock_whereheaded", "+", Voice));
    }
}
