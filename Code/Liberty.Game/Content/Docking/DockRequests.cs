using System.Collections.Generic;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Docking;

public static class DockRequests
{
    public static void UpdateDockActivations()
    {
        List<ObjectId> opened = new();
        foreach (DockActivation pending in ContentModule.Current._pendingDockActivations)
        {
            DockActivation? current = ContentModule.Current._dockActivations.Find(activation =>
                activation.Object == pending.Object && activation.DockPointIndex == pending.DockPointIndex);

            if (current != null)
            {
                if (current.Active != pending.Active &&
                    SpaceObjects.ActivateDockPoint(pending.Object, pending.Active, pending.DockPointIndex))
                {
                    current.Active = pending.Active;
                    if (pending.Active)
                    {
                        opened.Add(pending.Object);
                    }
                }
            }
            else if (SpaceObjects.ActivateDockPoint(pending.Object, pending.Active, pending.DockPointIndex))
            {
                ContentModule.Current._dockActivations.Add(pending.Clone());
                if (pending.Active)
                {
                    opened.Add(pending.Object);
                }
            }
        }
        ContentModule.Current._pendingDockActivations.Clear();

        foreach (ObjectId objectId in opened)
        {
            Controllers.SendMessage(ObjectIds.All, new JumpgateActivatedMessage { Gate = objectId });
        }
    }

    public static void SetDockActivation(ObjectId objectId, int index, bool active)
    {
        foreach (DockActivation pending in ContentModule.Current._pendingDockActivations)
        {
            if (pending.Object == objectId && pending.DockPointIndex == index)
            {
                if (!pending.Active)
                {
                    pending.Active = active;
                }
                return;
            }
        }

        DockActivation activation = new();
        activation.Object = objectId;
        activation.DockPointIndex = index;
        activation.Active = active;
        ContentModule.Current._pendingDockActivations.Add(activation);
    }

    public class ExpiredReservationOrder
    {
        public NpcDirectives? Npc;
        public ObjectId Ship;
        public ObjectId Target;
        public bool DockAgain;
    }

    public static void UpdateDockReservations()
    {
        List<ExpiredReservationOrder> orders = new();
        LinkedListNode<DockReservation>? node = ContentModule.Current._dockRequests.First;
        while (node != null)
        {
            DockReservation reservation = node.Value;
            if (!reservation.Scripted && !reservation.AtPoint && GameSupport.GetTimeDifference(GameSupport.GetGameTime(), reservation.CreationTime) > 90.0)
            {
                NpcDirectives? npc = SystemInfo.Require(reservation.System).FindShip(reservation.Ship);
                if (npc == null)
                {
                    orders.Add(new ExpiredReservationOrder { Npc = null, Ship = reservation.Ship, Target = reservation.Target, DockAgain = false });
                }
                else if (!NpcDirectives.IsFollower(npc))
                {
                    orders.Add(new ExpiredReservationOrder { Npc = npc, Ship = reservation.Ship, Target = reservation.Target, DockAgain = true });
                }
                node = node.Next;
            }
            else if (DockPoints.IsInDockRange(reservation.System, reservation.Ship, reservation.Target, reservation.DockPointIndex))
            {
                SetDockActivation(reservation.Target, reservation.DockPointIndex, true);
                node = node.Next;
            }
            else if (reservation.AtPoint)
            {
                node = ReleaseDockReservation(node);
            }
            else
            {
                SetDockActivation(reservation.Target, reservation.DockPointIndex, false);
                node = node.Next;
            }
        }

        foreach (ExpiredReservationOrder order in orders)
        {
            if (order.Npc != null)
            {
                ShipAi.CancelDirective cancel = new();
                ShipAi.SubmitDirective(order.Npc.GetId(), cancel);
                if (order.DockAgain)
                {
                    ShipAi.DockDirective dock = new();
                    dock.Target = order.Target;
                    ShipAi.SubmitDirective(order.Npc.GetId(), dock);
                }
            }
            else
            {
                CancelDock(order.Ship, false);
            }
        }
    }

    public static DockHostResponse RequestDock(SystemId system, ObjectId ship, ObjectId target, ref int index, bool scripted)
    {
        SystemInfo? info = SystemInfo.Get(system);
        NpcDirectives? npc = info != null ? info.FindShip(ship) : null;
        if (npc == null)
        {
            return DockHostResponse.Dock;
        }

        Vector position = npc.GetPosition();
        int reputation = npc.RequiredReputation.GetReputation();
        VectorSet<uint> classes = DockPoints.GetClassSet(npc);
        DockHostResponse result = DockPoints.CheckDock(classes, reputation, ship, position, target, ref index);
        if (result == DockHostResponse.ProceedDock)
        {
            ContentModule.Current._dockRequests.AddLast(new DockReservation(system, npc.Id, target, index, scripted));
        }
        return result;
    }

    public static void CancelDock(ObjectId ship, bool wholeWing)
    {
        SystemInfo? system = null;

        LinkedListNode<DockReservation>? waiting = ShipQueue.FindDockEntry(ContentModule.Current._dockQueue, ship);
        while (waiting != null)
        {
            LinkedListNode<DockReservation>? next = waiting.Next;
            if (waiting.Value.Ship == ship)
            {
                if (system == null)
                {
                    system = SystemInfo.Require(waiting.Value.System);
                }
                WingDocking.SetWingLights(waiting.Value.Ship, false, system);
                ContentModule.Current._dockQueue.Remove(waiting);
            }
            waiting = next;
        }

        LinkedListNode<DockReservation>? reservation = ShipQueue.FindDockEntry(ContentModule.Current._dockRequests, ship);
        if (reservation != null)
        {
            SpaceObjects.Dock(ship, reservation.Value.Target, -1, DockHostResponse.Dock);
            while (reservation != null)
            {
                if (reservation.Value.Ship == ship)
                {
                    if (system == null)
                    {
                        system = SystemInfo.Get(reservation.Value.System);
                    }
                    reservation = ReleaseDockReservation(reservation);
                }
                else
                {
                    reservation = reservation.Next;
                }
            }
        }

        NpcDirectives? npc = system != null && wholeWing ? system.FindShip(ship) : null;
        if (npc != null)
        {
            List<NpcDirectives> wing = NpcGroups.CollectFollowers(npc.Leader);
            foreach (NpcDirectives member in wing)
            {
                ObjectId id = member.GetId();
                if (id != ship)
                {
                    CancelDock(id, false);
                }
            }
        }
    }

    public static LinkedListNode<DockReservation>? ReleaseDockReservation(LinkedListNode<DockReservation> released)
    {
        if (!ContentModule.Current._queuedNpcShips.TryGetValue(released.Value.Target, out LinkedList<NpcShipInfo>? queued) || queued.Count == 0)
        {
            SetDockActivation(released.Value.Target, released.Value.DockPointIndex, false);
        }
        LinkedListNode<DockReservation>? next = released.Next;
        ContentModule.Current._dockRequests.Remove(released);

        LinkedListNode<DockReservation>? waiting = ContentModule.Current._dockQueue.First;
        while (waiting != null)
        {
            int index = -1;
            DockHostResponse result = DockHostResponse.Dock;
            ObjectType type = ObjectType.None;
            if (SpaceObjects.GetType(waiting.Value.Target, ref type))
            {
                if (type == ObjectType.DockingRing)
                {
                    index = waiting.Value.AtPoint ? 1 : 0;
                }
                result = RequestDock(waiting.Value.System, waiting.Value.Ship, waiting.Value.Target, ref index, waiting.Value.Scripted);
            }

            switch (result)
            {
                case DockHostResponse.ProceedDock:
                {
                    SystemInfo? system = SystemInfo.Get(waiting.Value.System);
                    GcsDockEvent @event = new(system);
                    if (index != -1)
                    {
                        SpaceObjects.TerminalInfo terminal = new();
                        SpaceObjects.GetTerminalInfo(waiting.Value.Target, index, terminal);
                        @event.DockType = terminal.Type;
                    }
                    else
                    {
                        VectorSet<uint> classes = DockPoints.GetClassSet(SystemInfo.Require(waiting.Value.System).RequireShip(waiting.Value.Ship));
                        @event.DockType = DockPoints.GetDockType(waiting.Value.Target, classes);
                    }
                    @event.Sender = waiting.Value.Target;
                    @event.Receiver = waiting.Value.Ship;
                    @event.DockIndex = index;
                    @event.Response = DockHostResponse.ProceedDock;
                    @event.Cleared = true;
                    ContentModule.Current._gcsManager.Handle(@event);

                    ObjectType targetType = ObjectType.None;
                    SpaceObjects.GetType(waiting.Value.Target, ref targetType);
                    SpaceObjects.Dock(waiting.Value.Ship, waiting.Value.Target, index, DockHostResponse.ProceedDock);
                    if (!targetType.IsGate)
                    {
                        WingDocking.DockFollowers(waiting.Value.System, waiting.Value.Ship, false, true);
                    }
                    else
                    {
                        WingDocking.DockFollowersAtOnce(waiting.Value.System, waiting.Value.Ship, waiting.Value.Target, index);
                    }
                    waiting = RemoveWaiting(waiting);
                    break;
                }

                case DockHostResponse.Hostile:
                case DockHostResponse.AccessDenied:
                case DockHostResponse.DockDenied:
                case DockHostResponse.Dock:
                    SpaceObjects.Dock(waiting.Value.Ship, waiting.Value.Target, -1, result);
                    waiting = RemoveWaiting(waiting);
                    break;

                case DockHostResponse.DockInUse:
                    waiting = waiting.Next;
                    break;
            }
        }
        return next;
    }

    private static LinkedListNode<DockReservation>? RemoveWaiting(LinkedListNode<DockReservation> waiting)
    {
        LinkedListNode<DockReservation>? next = waiting.Next;
        ContentModule.Current._dockQueue.Remove(waiting);
        return next;
    }

    public static bool FindDockReservation(ObjectId ship, ref ObjectId target, ref uint index)
    {
        foreach (DockReservation reservation in ContentModule.Current._dockRequests)
        {
            if (reservation.Ship == ship)
            {
                index = (uint)reservation.DockPointIndex;
                target = reservation.Target;
                return true;
            }
        }
        return false;
    }

    public static bool FindDockReservation(ObjectId ship, ref ObjectId target, ref uint index, ref TerminalType terminalType)
    {
        if (!FindDockReservation(ship, ref target, ref index))
        {
            return false;
        }

        SpaceObjects.TerminalInfo info = new();
        SpaceObjects.GetTerminalInfo(target, (int)index, info);
        terminalType = info.Type;
        return true;
    }
}
