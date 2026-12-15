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

    public SystemInfo RequiredSystem => System ?? throw new global::System.InvalidOperationException("The comm event has no system.");
}
