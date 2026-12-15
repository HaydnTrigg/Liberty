using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public abstract class GcsCopyableLine : GcsLine
{
    public GcsCopyableLine(SystemInfo? system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
    }

    public abstract GcsCopyableLine CloneLine();
}
