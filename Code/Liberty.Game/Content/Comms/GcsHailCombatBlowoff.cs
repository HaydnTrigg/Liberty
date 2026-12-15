using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsHailCombatBlowoff : GcsLine
{
    public GcsHailCombatBlowoff(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.HailHailee, "gcs_phail_combatblowoff");
    }
}
