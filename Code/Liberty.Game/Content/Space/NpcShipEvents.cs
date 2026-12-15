using System.Collections.Generic;
using Liberty.Game.Server;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Space;

public class NpcShipEvents : List<NpcShipEvent>
{
    public ShipAi.IContentCallback.LeadProgressType LastLead;
    public ShipAi.IContentCallback.TetherStatusType LastTether;

    public void Receive(ControllerMessage message)
    {
        switch (message)
        {
            case TimerExpiredMessage timer:
            {
                NpcShipEvent? @event = Find(waiting => waiting.Timer == timer.Id);
                if (@event == null)
                {
                    break;
                }

                NpcShip npc = @event.Npc;

                switch (@event.Kind)
                {
                    case NpcShipEventKind.Quiet:
                        npc.SetQuiet(false);
                        break;

                    case NpcShipEventKind.Lead:
                        LastLead = ShipAi.IContentCallback.LeadProgressType.None;
                        npc.LeadObjectEvent(@event.Object, @event.Lead, @event.Distance, @event.Position);
                        break;

                    case NpcShipEventKind.Tether:
                        LastTether = ShipAi.IContentCallback.TetherStatusType.None;
                        npc.TetherObjectEvent(npc.Id, @event.Object, @event.Tether, @event.Position);
                        break;
                }
                if (@event.Kind >= NpcShipEventKind.Quiet && @event.Kind <= NpcShipEventKind.Tether)
                {
                    @event.Timer = 0;
                }
                return;
            }

            case ObjectDestroyedMessage destroyed:
            {
                int index = FindIndex(waiting => waiting.Npc.Id == destroyed.Object);
                if (index >= 0)
                {
                    RemoveAt(index);
                    return;
                }
                break;
            }

            case CommCompleteMessage done:
            {
                foreach (NpcShipEvent waiting in this)
                {
                    if (waiting.Npc.Id == done.Sender && waiting.ReportLine == (int)done.Line && done.Result == CommResult.Said)
                    {
                        waiting.Npc.ReportTarget();
                        return;
                    }
                }
                break;
            }
        }
    }

    public void SetReportLine(NpcShip npc, int value)
    {
        NpcShipEvent? found = Find(waiting => waiting.Npc.Id == npc.Id);
        if (found != null)
        {
            found.ReportLine = value;
            return;
        }

        NpcShipEvent @event = new() { Npc = npc };

        @event.Timer = 0;
        @event.ReportLine = value;
        Add(@event);
    }

    public void Cancel(NpcShip npc)
    {
        NpcShipEvent? found = Find(waiting => waiting.Npc.Id == npc.Id);
        if (found != null)
        {
            found.Timer = 0;
        }
    }

    public void Delay(NpcShip npc, float delay)
    {
        uint id = ContentModule.NextTimerId();

        npc.SetQuiet(true);
        npc.ReportCountdown = NpcShip.ReportCountdownStart;

        NpcShipEvent @event = EventOf(npc);
        @event.Timer = id;
        @event.Kind = NpcShipEventKind.Quiet;

        LastLead = ShipAi.IContentCallback.LeadProgressType.None;
        LastTether = ShipAi.IContentCallback.TetherStatusType.None;
        StartTimer(id, delay);
    }

    public void DelayLead(NpcShip npc, ObjectId objectId, ShipAi.IContentCallback.LeadProgressType lead, float distance, in Vector position)
    {
        uint id = ContentModule.NextTimerId();
        NpcShipEvent @event = EventOf(npc);
        @event.Kind = NpcShipEventKind.Lead;
        @event.Timer = id;
        @event.Object = objectId;
        @event.Lead = lead;
        @event.Distance = distance;
        @event.Position = position;

        StartTimer(id, ReportDelay);
        LastLead = lead;
    }

    public void DelayTether(NpcShip npc, ObjectId objectId, ShipAi.IContentCallback.TetherStatusType tether, in Vector position)
    {
        uint id = ContentModule.NextTimerId();
        NpcShipEvent @event = EventOf(npc);
        @event.Kind = NpcShipEventKind.Tether;
        @event.Timer = id;
        @event.Object = objectId;
        @event.Tether = tether;
        @event.Position = position;

        StartTimer(id, ReportDelay);
        LastTether = tether;
    }

    private NpcShipEvent EventOf(NpcShip npc)
    {
        NpcShipEvent? found = Find(waiting => waiting.Npc.Id == npc.Id);
        if (found != null)
        {
            return found;
        }

        NpcShipEvent @event = new() { Npc = npc };
        @event.ReportLine = 0;
        Add(@event);
        return @event;
    }

    internal const float ReportDelay = 30.0f;
    internal static void StartTimer(uint id, float seconds)
    {
        GameApi.SetTimer(ContentModule.Current._spaceSupportId, new TimerExpiredMessage { Id = id }, seconds);
    }
}
