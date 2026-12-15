using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatResumePatrol : GcsLine
{
    public GcsCombatResumePatrol(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.CombatLevel2, "gcs_combat_resume_patrol");
    }
}
