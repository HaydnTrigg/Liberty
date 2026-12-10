
namespace Liberty.Game.Content;
using static Liberty.Game.Content.DockRequests_cpp;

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
        unknown20 = false;
    }
}

public partial class SpaceSupport
{
    public int request_dock(DockRequestMessage? request)
    {
        uint type = 0;
        Pub.SpaceObj.GetType(request.target, ref type);

        int index = (type & OBJ_DOCKING_RING) != 0 ? 0 : -1;
        int result = RequestDock(request.system, request.ship, request.target, ref index, request.unknown0C);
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
            GcsManager.instance.handle(@event);
        }

        switch (result)
        {
            case (int)PROCEED_DOCK:
            {
                uint target_type = 0;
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
                waiting.unknown20 = false;
                waiting.index = index;
                waiting.ship = request.ship;
                waiting.at_point = false;

                bool behind_players = true;
                if (FindPlayerByShip(waiting.ship) == null && !HasPlayerInGroup(system, waiting.ship))
                {
                    NpcShip? npc = system.find_npc_ship(waiting.ship);
                    behind_players = npc != null && (npc.creation_type == 0 || npc.creation_type == 1);
                }

                StdList<DockReservation>.Iterator it = SpaceSupport.dock_queue.end();
                if (behind_players)
                {
                    it = SpaceSupport.dock_queue.begin();
                    while (it != SpaceSupport.dock_queue.end() && FindPlayerByShip(it.Value.ship) != null)
                    {
                        ++it;
                    }
                }
                SpaceSupport.dock_queue.insert(it, waiting);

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

        return result;
    }
}

public static partial class Globals
{
    public static void UpdateDockActivations()
    {
        StdVector<uint> opened = new();
        foreach (DockActivation pending in DockState.pending_activations)
        {
            StdVector<DockActivation>.Iterator current = DockState.activations.begin();
            while (current != DockState.activations.end() &&
                (current.Value.@object != pending.@object || current.Value.index != pending.index))
            {
                ++current;
            }

            if (current != DockState.activations.end())
            {
                if (current.Value.active != pending.active &&
                    Pub.SpaceObj.Activate(pending.@object, pending.active, pending.index) == 0)
                {
                    current.Value.active = pending.active;
                    if (pending.active)
                    {
                        opened.push_back(pending.@object);
                    }
                }
            }
            else if (Pub.SpaceObj.Activate(pending.@object, pending.active, pending.index) == 0)
            {
                DockState.activations.push_back(pending.Clone());
                if (pending.active)
                {
                    opened.push_back(pending.@object);
                }
            }
        }
        DockState.pending_activations.clear();

        foreach (uint @object in opened)
        {
            SendContentMessage(ALL_OBJECTS, CONTENT_MSG_JUMPGATE_ACTIVATED, @object);
        }
    }

    public static void SetDockActivation(uint @object, int index, bool active)
    {
        foreach (DockActivation pending in DockState.pending_activations)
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
        DockState.pending_activations.push_back(activation);
    }

    public partial class UpdateDockReservations_NpcDockOrder
    {
        public NpcDirectives? npc;
        public uint ship;
        public uint target;
        public int index;
        public bool dock;
    }

    public static void UpdateDockReservations()
    {
        StdVector<UpdateDockReservations_NpcDockOrder> orders = new();
        StdList<DockReservation>.Iterator it = SpaceSupport.dock_requests.begin();
        while (it != SpaceSupport.dock_requests.end())
        {
            if (!it.Value.unknown20 && !it.Value.at_point && GetTimeDifference(Globals.GetGameTime(), it.Value.time) > 90.0)
            {
                NpcDirectives? npc = GetSystemInfo(it.Value.system).find_ship(it.Value.ship);
                if (npc == null)
                {
                    orders.push_back(new UpdateDockReservations_NpcDockOrder { npc = null, ship = it.Value.ship, target = it.Value.target, index = it.Value.index, dock = false });
                }
                else if (!IsFollower(npc))
                {
                    orders.push_back(new UpdateDockReservations_NpcDockOrder { npc = npc, ship = it.Value.ship, target = it.Value.target, index = it.Value.index, dock = true });
                }
                ++it;
            }
            else if (IsInDockRange(it.Value.system, it.Value.ship, it.Value.target, it.Value.index))
            {
                SetDockActivation(it.Value.target, it.Value.index, true);
                ++it;
            }
            else if (it.Value.at_point)
            {
                ReleaseDockReservation(ref it);
            }
            else
            {
                SetDockActivation(it.Value.target, it.Value.index, false);
                ++it;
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
                CancelDock(order.ship, order.target, false);
            }
        }
    }

    public static int RequestDock(uint system, uint ship, uint target, ref int index, bool flag)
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
        int result = CheckDock(classes, rep, ship, in position, target, ref index);
        if (result == (int)PROCEED_DOCK)
        {
            SpaceSupport.dock_requests.push_back(new DockReservation(system, npc.id, target, index, flag));
        }
        return result;
    }

    public static void CancelDock(uint ship, uint target, bool group)
    {
        SystemInfo? system = null;

        StdList<DockReservation>.Iterator it = FindDockEntry(SpaceSupport.dock_queue, ship);
        while (it != SpaceSupport.dock_queue.end())
        {
            if (it.Value.ship == ship)
            {
                if (system == null)
                {
                    system = GetSystemInfo(it.Value.system);
                }
                SetShipLights(it.Value.ship, false, true, system);
                it = SpaceSupport.dock_queue.erase(it);
            }
            else
            {
                ++it;
            }
        }

        StdList<DockReservation>.Iterator reservation = FindDockEntry(SpaceSupport.dock_requests, ship);
        if (reservation != SpaceSupport.dock_requests.end())
        {
            Pub.SpaceObj.Dock(ship, reservation.Value.target, -1, DOCK);
            while (reservation != SpaceSupport.dock_requests.end())
            {
                if (reservation.Value.ship == ship)
                {
                    if (system == null)
                    {
                        system = GetSystemInfo(reservation.Value.system);
                    }
                    ReleaseDockReservation(ref reservation);
                }
                else
                {
                    ++reservation;
                }
            }
        }

        NpcDirectives? npc = system != null && group ? system.find_ship(ship) : null;
        if (npc != null)
        {
            StdVector<NpcDirectives?> wing = new();
            CollectFollowers(wing, npc.leader);
            foreach (NpcDirectives? member in wing)
            {
                uint id = member.get_id();
                if (id != ship)
                {
                    CancelDock(id, target, false);
                }
            }
        }
    }

    public static void ReleaseDockReservation(ref StdList<DockReservation>.Iterator it)
    {
        if (NpcShipQueue.ships[it.Value.target].empty())
        {
            SetDockActivation(it.Value.target, it.Value.index, false);
        }
        it = SpaceSupport.dock_requests.erase(it);

        StdList<DockReservation>.Iterator waiting = SpaceSupport.dock_queue.begin();
        while (waiting != SpaceSupport.dock_queue.end())
        {
            int index = -1;
            int result = (int)DOCK;
            uint type = 0;
            if (Pub.SpaceObj.GetType(waiting.Value.target, ref type) == 0)
            {
                if ((type & OBJ_DOCKING_RING) != 0)
                {
                    index = waiting.Value.at_point ? 1 : 0;
                }
                result = RequestDock(waiting.Value.system, waiting.Value.ship, waiting.Value.target, ref index, waiting.Value.unknown20);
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
                    GcsManager.instance.handle(@event);

                    uint target_type = 0;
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
                    waiting = SpaceSupport.dock_queue.erase(waiting);
                    break;
                }

                case (int)DOCK_HOSTILE:
                case (int)ACCESS_DENIED:
                case (int)DOCK_DENIED:
                case (int)DOCK:
                    Pub.SpaceObj.Dock(waiting.Value.ship, waiting.Value.target, -1, (DOCK_HOST_RESPONSE)result);
                    waiting = SpaceSupport.dock_queue.erase(waiting);
                    break;

                case (int)DOCK_IN_USE:
                    ++waiting;
                    break;
            }
        }
    }

    public static bool FindDockReservation(uint ship, ref uint target, ref uint index, ref uint terminal)
    {
        foreach (DockReservation reservation in SpaceSupport.dock_requests)
        {
            if (reservation.ship == ship)
            {
                index = (uint)reservation.index;
                target = reservation.target;
                if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref terminal))
                {
                    Pub.SpaceObj.TerminalInfo info = new();
                    Pub.SpaceObj.GetTerminalInfo(reservation.target, (int)index, info);
                    terminal = (uint)info.type;
                }
                return true;
            }
        }
        return false;
    }
}

internal static partial class DockRequests_cpp
{
}
