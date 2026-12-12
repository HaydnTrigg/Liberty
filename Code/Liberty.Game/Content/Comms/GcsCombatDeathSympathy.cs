using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatDeathSympathy : GcsLine
{
    public GcsCombatDeathSympathy(SystemInfo? system, uint sender) : base(system, sender, 0)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_deathsympathy");
    }
}
