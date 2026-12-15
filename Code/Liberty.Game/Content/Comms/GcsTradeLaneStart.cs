using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsTradeLaneStart : GcsLine
{
    public GcsTradeLaneStart(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.DockRequestDocker))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 1);
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_tradelanestart", "-", Voice));
    }
}
