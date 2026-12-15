using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsDockRequest : GcsLine
{
    public GcsDockRequest(SystemInfo system, ObjectId sender, ObjectId receiver, TerminalType dockType) : base(system, sender, receiver)
    {
        NpcDirectives? npc = system.FindShip(Sender);
        if (npc == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.DockRequestDocker))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 10);
        Lines.Add(GameApi.GetNicknameId("gcs_misc_thisis+"));
        AddLine(GcsLineParts.GetFactionLine(npc));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Designation, npc, null));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Wing, npc, null));
        Lines.Add(GameApi.GetNicknameId("gcs_misc_dash"));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Number, npc, null));
        Lines.Add(GameApi.GetNicknameId("gcs_misc_to"));
        AddLine(GcsLineParts.GetDestinationLine(Receiver));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_request", "+", Voice));
        AddLine(GcsLineParts.DockTypeLine(dockType, "-"));
    }
}
