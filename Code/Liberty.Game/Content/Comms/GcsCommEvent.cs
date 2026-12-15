using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public abstract class GcsCommEvent : GcsEvent
{
    public GcsCommEvent(SystemInfo? system) : base(system)
    {
    }

    public GcsCommEvent(SystemInfo? system, ObjectId sender, ObjectId receiver) : base(system)
    {
        this.Sender = sender;
        this.Receiver = receiver;
    }

    public ObjectId Sender;
    public ObjectId Receiver;
}
