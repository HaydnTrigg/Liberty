using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsFidgetPatrol : GcsLine
{
    public GcsFidgetPatrol(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.Fidget, "gcs_fidget_patrolsimple");
    }
}
