using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatDeathSympathy : GcsLine
{
    public GcsCombatDeathSympathy(SystemInfo system, ObjectId sender) : base(system, sender, ObjectId.None)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_deathsympathy");
    }
}
