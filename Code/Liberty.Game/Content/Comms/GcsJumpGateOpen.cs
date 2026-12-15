using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsJumpGateOpen : GcsLine
{
    public GcsJumpGateOpen(SystemInfo system, ObjectId sender, ObjectId receiver, SystemId destination) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.DockRequestDocker))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 3);
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_jumpgateopen", "-", Voice));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_goingto", "+", Voice));
        AddLine(GcsLineParts.GetSystemLine(destination));
    }
}
