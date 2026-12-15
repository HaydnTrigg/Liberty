using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatFriendlyFire : GcsLine
{
    public GcsCombatFriendlyFire(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_announce_ff");
    }
}
