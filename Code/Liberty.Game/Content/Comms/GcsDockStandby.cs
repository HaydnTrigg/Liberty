using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsDockStandby : GcsLine
{
    public GcsDockStandby(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.DockRequestDock))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 4);
        AddLine(GcsLineParts.GetLineVariant("gcs_misc_ack", "-", Voice));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_standby", "-", Voice));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_delayedreason", "-", Voice));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_willbecleared", "-", Voice));
    }
}
