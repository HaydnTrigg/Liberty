using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsScanComply : GcsLine
{
    public GcsScanComply(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.Scan, "gcs_scan_comply");
    }
}
