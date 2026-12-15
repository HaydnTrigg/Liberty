using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatInsights : GcsLine
{
    public GcsCombatInsights(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_insights");
    }
}
