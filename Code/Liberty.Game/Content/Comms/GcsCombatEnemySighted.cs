using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatEnemySighted : GcsLine
{
    public GcsCombatEnemySighted(SystemInfo? system, uint sender, uint receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_announce_enemysighted");
    }
}
