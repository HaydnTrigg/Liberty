
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ShipQueue_cpp;

public static partial class Globals
{
    public static StdList<DockReservation>.Iterator FindDockEntry(StdList<DockReservation> list, uint ship)
    {
        for (StdList<DockReservation>.Iterator it = list.begin(); it != list.end(); ++it)
        {
            if (it.Value.ship == ship)
            {
                return it;
            }
        }
        return list.end();
    }

    public static int QueueNpcShip(NpcShipInfo info, uint queue, ref NpcShip? ship)
    {
        NpcShipQueue.ships[queue].push_back(info.Clone());

        NpcShip? created = CreateQueuedShips();

        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref ship))
        {
            ship = created;
        }
        return !NpcShipQueue.ships[queue].empty() ? 1 : 0;
    }

    public static NpcShip? CreateQueuedShips()
    {
        NpcShip? result = null;
        StdMap<uint, StdList<NpcShipInfo>>.Iterator queue = NpcShipQueue.ships.begin();

        while (queue != NpcShipQueue.ships.end())
        {
            uint @object = queue.Value.first;
            StdList<NpcShipInfo> waiting = queue.Value.second;
            StdList<NpcShipInfo>.Iterator it = waiting.begin();

            while (it != waiting.end())
            {
                uint type = 0;

                if (Pub.SpaceObj.GetType(@object, ref type) != 0)
                {
                    foreach (NpcShipInfo dropped in waiting)
                    {
                        dropped.Delete();
                    }
                    waiting.clear();
                    break;
                }

                NpcShipInfo info = it.Value;
                int index = info.dock_index;
                Pub.SpaceObj.TerminalInfo terminal = new();
                Vector dock_position = default;
                Matrix3 dock_orientation = default;

                if ((type & OBJ_GATES) != 0)
                {
                    if (info.formation_position == 0 || info.leader == -1)
                    {
                        global::Liberty.Game.Runtime.ComPtr<NpcDelayDirective> delay = AddFirstDirective<NpcDelayDirective>(info, 1);
                        delay.ptr.set_delay(2.0f);
                        delay.Dispose();
                    }
                }
                else if ((type & DOCK_OBJECT_TYPES) != 0)
                {
                    if ((type & OBJ_DOCKING_RING) != 0)
                    {
                        index = 1;
                    }

                    int rep = info.rep.ptr.get_rep();
                    int dock = CheckDock(info.members, rep, 0, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), @object, ref index);

                    if (dock == 0 || dock == 2)
                    {
                        info.Delete();
                        it = waiting.erase(it);
                        continue;
                    }
                    if (dock == 5 || (dock == 3 && info.despawn_time >= 0.0f))
                    {
                        foreach (NpcShipInfo dropped in waiting)
                        {
                            dropped.Delete();
                        }
                        waiting.clear();
                        break;
                    }
                    if (dock == 3)
                    {
                        ++it;
                        continue;
                    }

                    if (dock == 4)
                    {
                        Pub.SpaceObj.GetTerminalInfo(@object, index, terminal);
                        Pub.SpaceObj.GetHardpoint(@object, terminal.hardpoint, ref dock_position, ref dock_orientation);
                    }
                    PlaceLaunchedShip(info, type, terminal.type, dock_position, dock_orientation);

                    bool moor = terminal.type != 2 && terminal.type != 3 && terminal.type != 4 && terminal.type != 5;

                    if (info.despawn_time != -1.0f || moor)
                    {
                        global::Liberty.Game.Runtime.ComPtr<NpcLaunchDirective> launch = AddFirstDirective<NpcLaunchDirective>(info, 21);
                        launch.ptr.set_target(@object, index, (uint)terminal.type);
                        launch.Dispose();
                    }
                }

                info.dock_index = index;
                info.spawn_object = @object;

                NpcShip ship = new NpcShip(info);

                if (info.despawn_time >= 0.0f)
                {
                    result = ship;
                }
                info.system.add_ship(ship);

                ObjDistance created = ship;

                SendContentMessage(ALL_OBJECTS, CONTENT_MSG_NPC_CREATED, created);
                if ((type & OBJ_GATES) != 0)
                {
                    Pub.SpaceObj.JumpIn(ship.get_id(), @object);
                }
                else if ((type & DOCK_OBJECT_TYPES) != 0)
                {
                    DockReservation reservation = new();

                    reservation.system = info.system.get_id();
                    reservation.target = @object;
                    reservation.index = index;
                    reservation.ship = ship.id;
                    reservation.at_point = true;
                    SpaceSupport.dock_requests.push_back(reservation.Clone());
                    if ((type & LAUNCH_HAIL_TYPES) != 0)
                    {
                        ((GcsPhantomHandler)GetGcsHandler(0)).add(ship.get_id(), ANY_PHANTOM, LAUNCH_HAIL_DELAY);
                    }

                    GcsLaunchEvent @event = new(info.system);

                    Pub.SpaceObj.GetTerminalInfo(reservation.target, reservation.index, terminal);
                    @event.dock_type = terminal.type;
                    @event.sender = reservation.target;
                    @event.receiver = ship.id;
                    @event.number = reservation.index;
                    GcsManager.instance.handle(@event);

                    if ((type & OBJ_STATION) == 0)
                    {
                        Pub.SpaceObj.Launch(ship.get_id(), @object, 0);
                    }
                }

                info.Delete();
                it = waiting.erase(it);
                it = it != waiting.end() ? Std.next(it) : waiting.begin();
            }

            if (waiting.empty())
            {
                queue = NpcShipQueue.ships.erase(queue);
            }
            else
            {
                ++queue;
            }
        }
        return result;
    }

    public static void AddGuidedShip(NpcShip? ship)
    {
        SpaceSupport.behavior_ships.push_back(ship);
    }

    public static void RemoveGuidedShip(NpcShip? ship)
    {
        for (StdList<NpcShip?>.Iterator it = SpaceSupport.behavior_ships.begin();
            it != SpaceSupport.behavior_ships.end(); ++it)
        {
            if (it.Value == ship)
            {
                it.Value = null;
                return;
            }
        }
    }
}

internal static partial class ShipQueue_cpp
{
    internal static void PlaceLaunchedShip(NpcShipInfo? info, uint type, int dock_type, in Vector position, in Matrix3 orientation)
    {
        if ((type & OBJ_DOCKING_RING) != 0)
        {
            float height = (float)(CRuntime.rand() * (1.0f / 32768.0f) * 10000.0);

            info.position = position + new Vector(0.0f, height + 10000.0f, 0.0f);
            return;
        }

        info.orientation = orientation;
        if (dock_type != 3 && dock_type != 4 && dock_type != 5)
        {
            Matrix3 turn = new(new Quaternion(info.orientation.GetJ(), MathConstants.Pi));

            info.orientation = turn * info.orientation;
        }

        Vector mount = default;
        Matrix3 mount_orientation = default;

        Pub.FindHardpoint("HpMount", info.ship_arch, ref mount, ref mount_orientation);
        mount = info.orientation * mount + position;

        Vector delta = position - mount;

        delta = info.orientation.Transpose() * delta;
        info.position = info.orientation * delta + position;
    }

    internal static global::Liberty.Game.Runtime.ComPtr<T> AddFirstDirective<T>(NpcShipInfo info, int type) where T : class
    {
        global::Liberty.Game.Runtime.ComPtr<T> directive = new();

        ref T? slot = ref directive.Out();
        object? created = slot;
        CreateDirective(type, ref created);
        slot = (T?)created;
        info.directives.add_front((NpcDirective?)(object?)directive.ptr);
        return directive;
    }
}
