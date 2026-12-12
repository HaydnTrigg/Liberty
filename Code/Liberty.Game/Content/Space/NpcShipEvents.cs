using System.Collections.Generic;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Space;

public class NpcShipEvents : List<NpcShipEvent>
{
    public ShipAi.IContentCallback.LeadProgressType LastLead;
    public ShipAi.IContentCallback.TetherStatusType LastTether;

    public void Receive(int message, object? data)
    {
        switch (message)
        {
            case (int)ControllerMessage.TimerExpired:
            {
                Controllers.TimerExpired timer = (Controllers.TimerExpired)data!;

                NpcShipEvent? @event = Find(waiting => waiting.Timer == timer.Id);
                if (@event == null)
                {
                    break;
                }

                NpcShip? npc = @event.Npc;

                switch (@event.Kind)
                {
                    case EventQuiet:
                        npc.SetQuiet(false);
                        break;

                    case EventLead:
                        LastLead = NoLead;
                        npc.LeadObjectEvent(@event.Object, @event.Lead, @event.Distance, @event.Position);
                        break;

                    case EventTether:
                        LastTether = NoTether;
                        npc.TetherObjectEvent(npc.Id, @event.Object, @event.Tether, @event.Position);
                        break;
                }
                if (@event.Kind >= EventQuiet && @event.Kind <= EventTether)
                {
                    @event.Timer = 0;
                }
                return;
            }

            case (int)ControllerMessage.ObjectDestroyed:
            {
                ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data!;

                int index = FindIndex(waiting => waiting.Npc.Id == destroyed.Object);
                if (index >= 0)
                {
                    RemoveAt(index);
                    return;
                }
                break;
            }

            case (int)ControllerMessage.CommComplete:
            {
                CommCompleteMessage done = (CommCompleteMessage)data!;

                foreach (NpcShipEvent waiting in this)
                {
                    if (waiting.Npc.Id == done.Sender && waiting.ReportLine == (int)done.Line && done.Result == 0)
                    {
                        waiting.Npc.ReportTarget();
                        return;
                    }
                }
                break;
            }
        }
    }

    public void SetReportLine(NpcShip? npc, int value)
    {
        NpcShipEvent? found = Find(waiting => waiting.Npc.Id == npc.Id);
        if (found != null)
        {
            found.ReportLine = value;
            return;
        }

        NpcShipEvent @event = new();

        @event.Npc = npc;
        @event.Timer = 0;
        @event.ReportLine = value;
        Add(@event);
    }

    public void Cancel(NpcShip? npc)
    {
        NpcShipEvent? found = Find(waiting => waiting.Npc.Id == npc.Id);
        if (found != null)
        {
            found.Timer = 0;
        }
    }

    public void Delay(NpcShip? npc, float delay)
    {
        uint id = ContentModule.NextTimerId();

        npc.SetQuiet(true);
        npc.ReportCountdown = 5;

        NpcShipEvent @event = EventOf(npc);
        @event.Timer = id;
        @event.Kind = EventQuiet;

        LastLead = NoLead;
        LastTether = NoTether;
        StartTimer(id, delay);
    }

    public void DelayLead(NpcShip? npc, uint objectId, ShipAi.IContentCallback.LeadProgressType lead, float distance, in Vector position)
    {
        uint id = ContentModule.NextTimerId();
        NpcShipEvent @event = EventOf(npc);
        @event.Kind = EventLead;
        @event.Timer = id;
        @event.Object = objectId;
        @event.Lead = lead;
        @event.Distance = distance;
        @event.Position = position;

        StartTimer(id, ReportDelay);
        LastLead = lead;
    }

    public void DelayTether(NpcShip? npc, uint objectId, ShipAi.IContentCallback.TetherStatusType tether, in Vector position)
    {
        uint id = ContentModule.NextTimerId();
        NpcShipEvent @event = EventOf(npc);
        @event.Kind = EventTether;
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

        NpcShipEvent @event = new();
        @event.Npc = npc;
        @event.ReportLine = 0;
        Add(@event);
        return @event;
    }

    internal const float ReportDelay = 30.0f;
    internal const ShipAi.IContentCallback.LeadProgressType NoLead = (ShipAi.IContentCallback.LeadProgressType)0;
    internal const ShipAi.IContentCallback.TetherStatusType NoTether = (ShipAi.IContentCallback.TetherStatusType)0;
    internal const int EventQuiet = 0;
    internal const int EventLead = 1;
    internal const int EventTether = 3;

    internal static void StartTimer(uint id, float seconds)
    {
        Controllers.TimerExpired timer = new(id);

        GameApi.SetTimer(ContentModule.Current._spaceSupportId, timer, seconds);
    }
}
