using System;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public abstract class GcsEvent
{
    public GcsEvent(SystemInfo? system)
    {
        this.System = system;
    }

    public abstract GcsEventKind GetEventType();

    public SystemInfo? System;

    public SystemInfo RequiredSystem => System ?? throw new InvalidOperationException("The comm event has no system.");
}
