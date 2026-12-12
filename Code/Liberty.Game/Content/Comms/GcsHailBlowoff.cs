using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsHailBlowoff : GcsLine
{
    public GcsHailBlowoff(SystemInfo? system, uint sender, uint receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.HailHailee, "gcs_phail_blowoff");
    }
}
