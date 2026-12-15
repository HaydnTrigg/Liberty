using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsDockDenied : GcsLine
{
    public GcsDockDenied(SystemInfo system, ObjectId sender, ObjectId receiver, TerminalType dockType) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.DockRequestDock))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 5);
        AddLine(GcsLineParts.GetLineVariant("gcs_misc_ack", "-", Voice));
        Lines.Add(GameApi.GetNicknameId("gcs_dockrequest_yourrequest+"));
        AddLine(GcsLineParts.DockTypeLine(dockType, ""));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_denied", "-", Voice));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_nofit", "-", Voice));
    }
}
