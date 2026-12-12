using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public abstract class GcsEvent
{
    public GcsEvent(SystemInfo? system)
    {
        this.System = system;
    }

    public abstract int GetEventType();

    public SystemInfo? System;
}
