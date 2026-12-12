using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsLaunchSequence : GcsSequence
{
    public override bool IsValid()
    {
        return System != null;
    }

    public SystemInfo? System;

    public uint Station;

    public uint Ship;

    public int DockType;

    public GcsLaunchSequence(GcsLaunchEvent? @event)
    {
        System = @event.System;
        Station = @event.Sender;
        Ship = @event.Receiver;
        DockType = @event.DockType;

        Lines.EnsureCapacity(2);

        if (GcsSequence.AddSequenceLine(this, ref System, new GcsDockLaunch(System, Station, Ship, DockType)) &&
            ContentPlayer.FindByShip(Ship) == null)
        {
            GcsSequence.AddSequenceLine(this, ref System, new GcsAcknowledge(System, Ship, Station));
        }
    }
}
