using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsScanLootDestroyed : GcsLine
{
    public GcsScanLootDestroyed(SystemInfo? system, uint sender, uint receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.Scan, "gcs_scan_lootdestroyed");
    }
}
