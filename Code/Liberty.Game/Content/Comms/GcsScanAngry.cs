using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsScanAngry : GcsLine
{
    public GcsScanAngry(SystemInfo? system, uint sender, uint receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.Scan, "gcs_scan_angry");
    }
}
