using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsScanAnnounce : GcsLine
{
    public GcsScanAnnounce(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        NpcDirectives? npc = system.FindShip(Sender);
        NpcDirectives? target = system.FindShip(Receiver);
        if (npc == null || target == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.Scan))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 11);
        Lines.Add(GameApi.GetNicknameId("gcs_misc_thisis+"));
        AddLine(GcsLineParts.GetFactionLine(npc));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Designation, npc, null));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Wing, npc, null));
        Lines.Add(GameApi.GetNicknameId("gcs_misc_to"));
        AddLine(GcsLineParts.GetFactionLine(target));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Designation, target, null));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Wing, target, null));
        Lines.Add(GameApi.GetNicknameId("gcs_misc_dash"));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Number, target, null));
        AddLine(GcsLineParts.GetLineVariant("gcs_scan_announce", "-", Voice));
    }
}
