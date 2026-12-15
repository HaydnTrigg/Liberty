using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsJumpGateDelayed : GcsLine
{
    public GcsJumpGateDelayed(SystemInfo system, ObjectId sender, ObjectId receiver, SystemId destination) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.DockRequestDocker))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 2);
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_jumpgatedelayed", "-", Voice));
        AddLine(GcsLineParts.GetSystemLine(destination));
    }
}
