using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsTradeLaneStop : GcsLine
{
    public GcsTradeLaneStop(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.DockRequestDocker))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 2);
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_thisourstop", "-", Voice));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_thankshelp", "-", Voice));
    }
}
