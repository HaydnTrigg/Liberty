
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ShipEvents_cpp;

public partial class NpcShipEvents
{
    public void receive(int message, object? data)
    {
        switch (message)
        {
            case (int)CONTROLLER_MSG_TIMER_EXPIRED:
            {
                Pub.Controller.TimerExpired timer = (Pub.Controller.TimerExpired)data!;

                NpcShipEvent? @event = Find(waiting => waiting.timer == timer.id);
                if (@event == null)
                {
                    break;
                }

                NpcShip? npc = @event.npc;

                switch (@event.kind)
                {
                    case EVENT_QUIET:
                        npc.set_quiet(false);
                        break;

                    case EVENT_LEAD:
                        last_lead = NO_LEAD;
                        npc.lead_object_event(@event.@object, @event.lead, @event.distance, @event.position);
                        break;

                    case EVENT_TETHER:
                        last_tether = NO_TETHER;
                        npc.tether_object_event(npc.id, @event.@object, @event.tether, @event.position);
                        break;
                }
                if (@event.kind >= EVENT_QUIET && @event.kind <= EVENT_TETHER)
                {
                    @event.timer = 0;
                }
                return;
            }

            case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
            {
                ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data!;

                int index = FindIndex(waiting => waiting.npc.id == destroyed.@object);
                if (index >= 0)
                {
                    RemoveAt(index);
                    return;
                }
                break;
            }

            case (int)CONTROLLER_MSG_COMM_COMPLETE:
            {
                CommCompleteMessage done = (CommCompleteMessage)data!;

                foreach (NpcShipEvent waiting in this)
                {
                    if (waiting.npc.id == done.sender && waiting.report_line == (int)done.line && done.result == 0)
                    {
                        waiting.npc.report_target();
                        return;
                    }
                }
                break;
            }
        }
    }

    public void set_report_line(NpcShip? npc, int value)
    {
        NpcShipEvent? found = Find(waiting => waiting.npc.id == npc.id);
        if (found != null)
        {
            found.report_line = value;
            return;
        }

        NpcShipEvent @event = new();

        @event.npc = npc;
        @event.timer = 0;
        @event.report_line = value;
        Add(@event);
    }

    public void cancel(NpcShip? npc)
    {
        NpcShipEvent? found = Find(waiting => waiting.npc.id == npc.id);
        if (found != null)
        {
            found.timer = 0;
        }
    }

    public void delay(NpcShip? npc, float delay)
    {
        uint id = NextTimerId();

        npc.set_quiet(true);
        npc.report_countdown = 5;

        NpcShipEvent @event = event_of(npc);
        @event.timer = id;
        @event.kind = EVENT_QUIET;

        last_lead = NO_LEAD;
        last_tether = NO_TETHER;
        StartTimer(id, delay);
    }

    public void delay_lead(NpcShip? npc, uint @object, Pub.AI.ContentCallback.LeadProgressType lead, float distance, in Vector position)
    {
        uint id = NextTimerId();
        NpcShipEvent @event = event_of(npc);
        @event.kind = EVENT_LEAD;
        @event.timer = id;
        @event.@object = @object;
        @event.lead = lead;
        @event.distance = distance;
        @event.position = position;

        StartTimer(id, REPORT_DELAY);
        last_lead = lead;
    }

    public void delay_tether(NpcShip? npc, uint @object, Pub.AI.ContentCallback.TetherStatusType tether, in Vector position)
    {
        uint id = NextTimerId();
        NpcShipEvent @event = event_of(npc);
        @event.kind = EVENT_TETHER;
        @event.timer = id;
        @event.@object = @object;
        @event.tether = tether;
        @event.position = position;

        StartTimer(id, REPORT_DELAY);
        last_tether = tether;
    }

    private NpcShipEvent event_of(NpcShip npc)
    {
        NpcShipEvent? found = Find(waiting => waiting.npc.id == npc.id);
        if (found != null)
        {
            return found;
        }

        NpcShipEvent @event = new();
        @event.npc = npc;
        @event.report_line = 0;
        Add(@event);
        return @event;
    }
}

internal static partial class ShipEvents_cpp
{
    internal const float REPORT_DELAY = 30.0f;
    internal const Pub.AI.ContentCallback.LeadProgressType NO_LEAD = (Pub.AI.ContentCallback.LeadProgressType)0;
    internal const Pub.AI.ContentCallback.TetherStatusType NO_TETHER = (Pub.AI.ContentCallback.TetherStatusType)0;
    internal const int EVENT_QUIET = 0;
    internal const int EVENT_LEAD = 1;
    internal const int EVENT_TETHER = 3;

    internal static void StartTimer(uint id, float seconds)
    {
        Pub.Controller.TimerExpired timer = new(id);

        Pub.SetTimer(ContentModule.Current.g_space_support_id, timer, seconds);
    }
}
