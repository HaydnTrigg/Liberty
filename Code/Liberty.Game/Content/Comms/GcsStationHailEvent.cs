using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsStationHailEvent : GcsCommEvent
{
    public GcsStationHailEvent(SystemInfo? system) : base(system)
    {
    }

    public override int GetEventType()
    {
        return 1;
    }
}
