
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class DockReservation
{
    public DockReservation()
    {
        system = 0;
        ship = 0;
        target = 0;
        index = -1;
        at_point = false;
        time = Globals.GetGameTime();
        scripted = false;
    }
}

public partial class SpaceSupport
{
    public void request_dock(DockRequestMessage? request)
    {
        ObjectType type = OBJ_NONE;
        Pub.SpaceObj.GetType(request.target, ref type);

        int index = (type & OBJ_DOCKING_RING) != 0 ? 0 : -1;
        int result = RequestDock(request.system, request.ship, request.target, ref index, request.noTimeout);
        SystemInfo? system = GetSystemInfo(request.system);

        if (result != (int)DOCK)
        {
            GcsDockEvent @event = new(system);
            if (index != -1)
            {
                Pub.SpaceObj.TerminalInfo terminal = new();
                Pub.SpaceObj.GetTerminalInfo(request.target, index, terminal);
                @event.dock_type = terminal.type;
            }
            else
            {
                VectorSet<uint> classes = GetClassSet(system.find_ship(request.ship));
                @event.dock_type = GetDockType(request.target, classes);
            }
            @event.sender = request.target;
            @event.receiver = request.ship;
            @event.number = index;
            @event.response = result;
            ContentModule.Current.gcs_manager.handle(@event);
        }

        switch (result)
        {
            case (int)PROCEED_DOCK:
            {
                ObjectType target_type = OBJ_NONE;
                Pub.SpaceObj.GetType(request.target, ref target_type);
                Pub.SpaceObj.Dock(request.ship, request.target, index, PROCEED_DOCK);
                if ((target_type & OBJ_GATES) == 0)
                {
                    bool players = (target_type & (OBJ_DOCKING_RING | OBJ_STATION)) != 0;
                    DockFollowers(request.system, request.ship, false, players);
                }
                else
                {
                    DockFollowersAtOnce(request.system, request.ship, request.target, index);
                }
                break;
            }

            case (int)DOCK_IN_USE:
            {
                DockReservation waiting = new();
                waiting.system = request.system;
                waiting.target = request.target;
                waiting.scripted = false;
                waiting.index = index;
                waiting.ship = request.ship;
                waiting.at_point = false;

                bool behind_players = true;
                if (FindPlayerByShip(waiting.ship) == null && !HasPlayerInGroup(system, waiting.ship))
                {
                    NpcShip? npc = system.find_npc_ship(waiting.ship);
                    behind_players = npc != null && (npc.creation_type == 0 || npc.creation_type == 1);
                }

                LinkedListNode<DockReservation>? before = null;
                if (behind_players)
                {
                    before = ContentModule.Current.dock_queue.First;
                    while (before != null && FindPlayerByShip(before.Value.ship) != null)
                    {
                        before = before.Next;
                    }
                }
                if (before != null)
                {
                    ContentModule.Current.dock_queue.AddBefore(before, waiting);
                }
                else
                {
                    ContentModule.Current.dock_queue.AddLast(waiting);
                }

                index = -1;
                Pub.SpaceObj.Dock(request.ship, request.target, -1, DOCK_IN_USE);
                break;
            }

            case (int)DOCK_DENIED:
            case (int)ACCESS_DENIED:
            case (int)DOCK_HOSTILE:
            case (int)DOCK:
                Pub.SpaceObj.Dock(request.ship, request.target, index, (DOCK_HOST_RESPONSE)result);
                break;
        }
    }
}

public static partial class Globals
{
    public static void UpdateDockActivations()
    {
        List<uint> opened = new();
        foreach (DockActivation pending in ContentModule.Current.pending_dock_activations)
        {
            DockActivation? current = ContentModule.Current.dock_activations.Find(activation =>
                activation.@object == pending.@object && activation.index == pending.index);

            if (current != null)
            {
                if (current.active != pending.active &&
                    Pub.SpaceObj.Activate(pending.@object, pending.active, pending.index))
                {
                    current.active = pending.active;
                    if (pending.active)
                    {
                        opened.Add(pending.@object);
                    }
                }
            }
            else if (Pub.SpaceObj.Activate(pending.@object, pending.active, pending.index))
            {
                ContentModule.Current.dock_activations.Add(pending.Clone());
                if (pending.active)
                {
                    opened.Add(pending.@object);
                }
            }
        }
        ContentModule.Current.pending_dock_activations.Clear();

        foreach (uint @object in opened)
        {
            SendContentMessage(ALL_OBJECTS, CONTENT_MSG_JUMPGATE_ACTIVATED, @object);
        }
    }

    public static void SetDockActivation(uint @object, int index, bool active)
    {
        foreach (DockActivation pending in ContentModule.Current.pending_dock_activations)
        {
            if (pending.@object == @object && pending.index == index)
            {
                if (!pending.active)
                {
                    pending.active = active;
                }
                return;
            }
        }

        DockActivation activation = new();
        activation.@object = @object;
        activation.index = index;
        activation.active = active;
        ContentModule.Current.pending_dock_activations.Add(activation);
    }

    public partial class UpdateDockReservations_NpcDockOrder
    {
        public NpcDirectives? npc;
        public uint ship;
        public uint target;
        public bool dock;
    }

    public static void UpdateDockReservations()
    {
        List<UpdateDockReservations_NpcDockOrder> orders = new();
        LinkedListNode<DockReservation>? node = ContentModule.Current.dock_requests.First;
        while (node != null)
        {
            DockReservation reservation = node.Value;
            if (!reservation.scripted && !reservation.at_point && GetTimeDifference(Globals.GetGameTime(), reservation.time) > 90.0)
            {
                NpcDirectives? npc = GetSystemInfo(reservation.system).find_ship(reservation.ship);
                if (npc == null)
                {
                    orders.Add(new UpdateDockReservations_NpcDockOrder { npc = null, ship = reservation.ship, target = reservation.target, dock = false });
                }
                else if (!IsFollower(npc))
                {
                    orders.Add(new UpdateDockReservations_NpcDockOrder { npc = npc, ship = reservation.ship, target = reservation.target, dock = true });
                }
                node = node.Next;
            }
            else if (IsInDockRange(reservation.system, reservation.ship, reservation.target, reservation.index))
            {
                SetDockActivation(reservation.target, reservation.index, true);
                node = node.Next;
            }
            else if (reservation.at_point)
            {
                node = ReleaseDockReservation(node);
            }
            else
            {
                SetDockActivation(reservation.target, reservation.index, false);
                node = node.Next;
            }
        }

        foreach (UpdateDockReservations_NpcDockOrder order in orders)
        {
            if (order.npc != null)
            {
                Pub.AI.DirectiveCancelOp cancel = new();
                Pub.AI.SubmitDirective(order.npc.get_id(), cancel);
                if (order.dock)
                {
                    Pub.AI.DirectiveDockOp dock = new();
                    dock.target = order.target;
                    Pub.AI.SubmitDirective(order.npc.get_id(), dock);
                }
            }
            else
            {
                CancelDock(order.ship, false);
            }
        }
    }

    public static int RequestDock(uint system, uint ship, uint target, ref int index, bool scripted)
    {
        SystemInfo? info = GetSystemInfo(system);
        NpcDirectives? npc = info != null ? info.find_ship(ship) : null;
        if (npc == null)
        {
            return (int)DOCK;
        }

        Vector position = npc.get_position();
        int rep = npc.rep.get_rep();
        VectorSet<uint> classes = GetClassSet(npc);
        int result = CheckDock(classes, rep, ship, position, target, ref index);
        if (result == (int)PROCEED_DOCK)
        {
            ContentModule.Current.dock_requests.AddLast(new DockReservation(system, npc.id, target, index, scripted));
        }
        return result;
    }

    public static void CancelDock(uint ship, bool group)
    {
        SystemInfo? system = null;

        LinkedListNode<DockReservation>? waiting = FindDockEntry(ContentModule.Current.dock_queue, ship);
        while (waiting != null)
        {
            LinkedListNode<DockReservation>? next = waiting.Next;
            if (waiting.Value.ship == ship)
            {
                if (system == null)
                {
                    system = GetSystemInfo(waiting.Value.system);
                }
                SetShipLights(waiting.Value.ship, false, true, system);
                ContentModule.Current.dock_queue.Remove(waiting);
            }
            waiting = next;
        }

        LinkedListNode<DockReservation>? reservation = FindDockEntry(ContentModule.Current.dock_requests, ship);
        if (reservation != null)
        {
            Pub.SpaceObj.Dock(ship, reservation.Value.target, -1, DOCK);
            while (reservation != null)
            {
                if (reservation.Value.ship == ship)
                {
                    if (system == null)
                    {
                        system = GetSystemInfo(reservation.Value.system);
                    }
                    reservation = ReleaseDockReservation(reservation);
                }
                else
                {
                    reservation = reservation.Next;
                }
            }
        }

        NpcDirectives? npc = system != null && group ? system.find_ship(ship) : null;
        if (npc != null)
        {
            List<NpcDirectives?> wing = CollectFollowers(npc.leader);
            foreach (NpcDirectives? member in wing)
            {
                uint id = member.get_id();
                if (id != ship)
                {
                    CancelDock(id, false);
                }
            }
        }
    }

    public static LinkedListNode<DockReservation>? ReleaseDockReservation(LinkedListNode<DockReservation> released)
    {
        if (!ContentModule.Current.queued_npc_ships.TryGetValue(released.Value.target, out LinkedList<NpcShipInfo>? queued) || queued.Count == 0)
        {
            SetDockActivation(released.Value.target, released.Value.index, false);
        }
        LinkedListNode<DockReservation>? next = released.Next;
        ContentModule.Current.dock_requests.Remove(released);

        LinkedListNode<DockReservation>? waiting = ContentModule.Current.dock_queue.First;
        while (waiting != null)
        {
            int index = -1;
            int result = (int)DOCK;
            ObjectType type = OBJ_NONE;
            if (Pub.SpaceObj.GetType(waiting.Value.target, ref type))
            {
                if ((type & OBJ_DOCKING_RING) != 0)
                {
                    index = waiting.Value.at_point ? 1 : 0;
                }
                result = RequestDock(waiting.Value.system, waiting.Value.ship, waiting.Value.target, ref index, waiting.Value.scripted);
            }

            switch (result)
            {
                case (int)PROCEED_DOCK:
                {
                    SystemInfo? system = GetSystemInfo(waiting.Value.system);
                    GcsDockEvent @event = new(system);
                    if (index != -1)
                    {
                        Pub.SpaceObj.TerminalInfo terminal = new();
                        Pub.SpaceObj.GetTerminalInfo(waiting.Value.target, index, terminal);
                        @event.dock_type = terminal.type;
                    }
                    else
                    {
                        VectorSet<uint> classes = GetClassSet(system.find_ship(waiting.Value.ship));
                        @event.dock_type = GetDockType(waiting.Value.target, classes);
                    }
                    @event.sender = waiting.Value.target;
                    @event.receiver = waiting.Value.ship;
                    @event.number = index;
                    @event.response = (int)PROCEED_DOCK;
                    @event.cleared = true;
                    ContentModule.Current.gcs_manager.handle(@event);

                    ObjectType target_type = OBJ_NONE;
                    Pub.SpaceObj.GetType(waiting.Value.target, ref target_type);
                    Pub.SpaceObj.Dock(waiting.Value.ship, waiting.Value.target, index, PROCEED_DOCK);
                    if ((target_type & OBJ_GATES) == 0)
                    {
                        DockFollowers(waiting.Value.system, waiting.Value.ship, false, true);
                    }
                    else
                    {
                        DockFollowersAtOnce(waiting.Value.system, waiting.Value.ship, waiting.Value.target, index);
                    }
                    waiting = RemoveWaiting(waiting);
                    break;
                }

                case (int)DOCK_HOSTILE:
                case (int)ACCESS_DENIED:
                case (int)DOCK_DENIED:
                case (int)DOCK:
                    Pub.SpaceObj.Dock(waiting.Value.ship, waiting.Value.target, -1, (DOCK_HOST_RESPONSE)result);
                    waiting = RemoveWaiting(waiting);
                    break;

                case (int)DOCK_IN_USE:
                    waiting = waiting.Next;
                    break;
            }
        }
        return next;
    }

    private static LinkedListNode<DockReservation>? RemoveWaiting(LinkedListNode<DockReservation> waiting)
    {
        LinkedListNode<DockReservation>? next = waiting.Next;
        ContentModule.Current.dock_queue.Remove(waiting);
        return next;
    }

    public static bool FindDockReservation(uint ship, ref uint target, ref uint index)
    {
        foreach (DockReservation reservation in ContentModule.Current.dock_requests)
        {
            if (reservation.ship == ship)
            {
                index = (uint)reservation.index;
                target = reservation.target;
                return true;
            }
        }
        return false;
    }

    public static bool FindDockReservation(uint ship, ref uint target, ref uint index, ref uint terminal)
    {
        if (!FindDockReservation(ship, ref target, ref index))
        {
            return false;
        }

        Pub.SpaceObj.TerminalInfo info = new();
        Pub.SpaceObj.GetTerminalInfo(target, (int)index, info);
        terminal = (uint)info.type;
        return true;
    }
}
