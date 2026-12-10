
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

                for (Iterator it = begin(); it != end(); ++it)
                {
                    if (it.Value.timer != timer.id)
                    {
                        continue;
                    }

                    NpcShip? npc = it.Value.npc;

                    switch (it.Value.kind)
                    {
                        case EVENT_QUIET:
                            npc.set_quiet(false);
                            break;

                        case EVENT_LEAD:
                            last_lead = NO_LEAD;
                            npc.lead_object_event(npc.id, it.Value.@object, it.Value.lead, it.Value.distance, it.Value.position);
                            break;

                        case EVENT_FOLLOW:
                            last_follow = NO_FOLLOW;
                            npc.follow_event(npc.id, it.Value.@object, it.Value.follow, it.Value.distance);
                            break;

                        case EVENT_TETHER:
                            last_tether = NO_TETHER;
                            npc.tether_object_event(npc.id, it.Value.@object, it.Value.tether, it.Value.position);
                            break;
                    }
                    if (it.Value.kind >= EVENT_QUIET && it.Value.kind <= EVENT_TETHER)
                    {
                        it.Value.timer = 0;
                    }
                    return;
                }
                break;
            }

            case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
            {
                ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data!;

                for (Iterator it = begin(); it != end(); ++it)
                {
                    if (it.Value.npc.id == destroyed.@object)
                    {
                        erase(it);
                        return;
                    }
                }
                break;
            }

            case (int)CONTROLLER_MSG_COMM_COMPLETE:
            {
                CommCompleteMessage done = (CommCompleteMessage)data!;

                for (Iterator it = begin(); it != end(); ++it)
                {
                    if (it.Value.npc.id == done.arg1 && it.Value.report_line == (int)done.arg3 && done.result == 0)
                    {
                        it.Value.npc.report_target();
                        return;
                    }
                }
                break;
            }
        }
    }

    public void set_report_line(NpcShip? npc, int value)
    {
        for (Iterator it = begin(); it != end(); ++it)
        {
            if (it.Value.npc.id == npc.id)
            {
                it.Value.report_line = value;
                return;
            }
        }

        NpcShipEvent @event = new();

        @event.npc = npc;
        @event.timer = 0;
        @event.report_line = value;
        push_back(@event);
    }

    public void cancel(NpcShip? npc)
    {
        for (Iterator it = begin(); it != end(); ++it)
        {
            if (it.Value.npc.id == npc.id)
            {
                it.Value.timer = 0;
                return;
            }
        }
    }

    public void delay(NpcShip? npc, float delay)
    {
        uint id = NextTimerId();

        npc.set_quiet(true);
        npc.report_countdown = 5;

        Iterator it = begin();

        while (it != end() && it.Value.npc.id != npc.id)
        {
            ++it;
        }
        if (it == end())
        {
            NpcShipEvent @event = new();

            @event.npc = npc;
            @event.report_line = 0;
            it = insert(end(), @event);
        }
        it.Value.timer = id;
        it.Value.kind = EVENT_QUIET;

        last_lead = NO_LEAD;
        last_follow = NO_FOLLOW;
        last_tether = NO_TETHER;
        StartTimer(id, delay);
    }

    public void delay_lead(NpcShip? npc, uint @object, Pub.AI.ContentCallback.LeadProgressType lead, float distance, in Vector position)
    {
        uint id = NextTimerId();
        Iterator it = begin();

        while (it != end() && it.Value.npc.id != npc.id)
        {
            ++it;
        }
        if (it == end())
        {
            NpcShipEvent @event = new();

            @event.npc = npc;
            @event.report_line = 0;
            it = insert(end(), @event);
        }
        it.Value.kind = EVENT_LEAD;
        it.Value.timer = id;
        it.Value.@object = @object;
        it.Value.lead = lead;
        it.Value.distance = distance;
        it.Value.position = position;

        StartTimer(id, REPORT_DELAY);
        last_lead = lead;
    }

    public void delay_tether(NpcShip? npc, uint @object, Pub.AI.ContentCallback.TetherStatusType tether, in Vector position)
    {
        uint id = NextTimerId();
        Iterator it = begin();

        while (it != end() && it.Value.npc.id != npc.id)
        {
            ++it;
        }
        if (it == end())
        {
            NpcShipEvent @event = new();

            @event.npc = npc;
            @event.report_line = 0;
            it = insert(end(), @event);
        }
        it.Value.kind = EVENT_TETHER;
        it.Value.timer = id;
        it.Value.@object = @object;
        it.Value.tether = tether;
        it.Value.position = position;

        StartTimer(id, REPORT_DELAY);
        last_tether = tether;
    }
}

internal static partial class ShipEvents_cpp
{
    internal const float REPORT_DELAY = 30.0f;
    internal const Pub.AI.ContentCallback.LeadProgressType NO_LEAD = (Pub.AI.ContentCallback.LeadProgressType)0;
    internal const Pub.AI.ContentCallback.FollowStatusType NO_FOLLOW = (Pub.AI.ContentCallback.FollowStatusType)0;
    internal const Pub.AI.ContentCallback.TetherStatusType NO_TETHER = (Pub.AI.ContentCallback.TetherStatusType)0;
    internal const int EVENT_QUIET = 0;
    internal const int EVENT_LEAD = 1;
    internal const int EVENT_FOLLOW = 2;
    internal const int EVENT_TETHER = 3;

    internal static void StartTimer(uint id, float seconds)
    {
        Pub.Controller.TimerExpired timer = new(id);

        Pub.SetTimer(g_space_support_id, timer, seconds);
    }
}
