using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsAcknowledge : GcsLine
{
    public GcsAcknowledge(SystemInfo? system, uint sender, uint receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.MiscChatter, "gcs_misc_ack");
    }
}
