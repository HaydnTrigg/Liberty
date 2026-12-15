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

    public ObjectId Station;

    public ObjectId Ship;

    public TerminalType DockType;

    public GcsLaunchSequence(GcsLaunchEvent @event)
    {
        SystemInfo system = @event.RequiredSystem;
        System = system;
        Station = @event.Sender;
        Ship = @event.Receiver;
        DockType = @event.DockType;

        Lines.EnsureCapacity(2);

        if (GcsSequence.AddSequenceLine(this, ref System, new GcsDockLaunch(system, Station, Ship, DockType)) &&
            ContentPlayer.FindByShip(Ship) == null)
        {
            GcsSequence.AddSequenceLine(this, ref System, new GcsAcknowledge(system, Ship, Station));
        }
    }
}
