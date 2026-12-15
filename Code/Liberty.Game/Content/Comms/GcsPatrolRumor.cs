using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsPatrolRumor : GcsLine
{
    public GcsPatrolRumor(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.Fidget, "gcs_fidget_patrolrumor");
    }
}
