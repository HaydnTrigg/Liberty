using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsDockHailAngry : GcsLine
{
    public GcsDockHailAngry(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.HailHailee))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 1);
        AddLine(GcsLineParts.GetLineVariant("gcs_dhail_angry_response", "-", Voice));
    }
}
