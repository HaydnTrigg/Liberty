
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.ShipQueue_cpp;

public static partial class Globals
{
    public static LinkedListNode<DockReservation>? FindDockEntry(LinkedList<DockReservation> list, uint ship)
    {
        for (LinkedListNode<DockReservation>? node = list.First; node != null; node = node.Next)
        {
            if (node.Value.ship == ship)
            {
                return node;
            }
        }
        return null;
    }

    public static bool QueueNpcShip(NpcShipInfo info, uint queue, out NpcShip? ship)
    {
        if (!ContentModule.Current.queued_npc_ships.TryGetValue(queue, out LinkedList<NpcShipInfo>? waiting))
        {
            waiting = new LinkedList<NpcShipInfo>();
            ContentModule.Current.queued_npc_ships.Add(queue, waiting);
        }
        waiting.AddLast(info.Clone());

        ship = CreateQueuedShips();
        return ContentModule.Current.queued_npc_ships.TryGetValue(queue, out LinkedList<NpcShipInfo>? left) && left.Count != 0;
    }

    public static NpcShip? CreateQueuedShips()
    {
        NpcShip? result = null;
        uint? queue = NpcShipQueue.NextQueue(null);

        while (queue is uint @object)
        {
            LinkedList<NpcShipInfo> waiting = ContentModule.Current.queued_npc_ships[@object];
            LinkedListNode<NpcShipInfo>? it = waiting.First;

            while (it != null)
            {
                ObjectType type = OBJ_NONE;

                if (!Pub.SpaceObj.GetType(@object, ref type))
                {
                    foreach (NpcShipInfo dropped in waiting)
                    {
                        dropped.Delete();
                    }
                    waiting.Clear();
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
                        AddFirstDirective<NpcDelayDirective>(info, 1).set_delay(2.0f);
                    }
                }
                else if ((type & DOCK_OBJECT_TYPES) != 0)
                {
                    if ((type & OBJ_DOCKING_RING) != 0)
                    {
                        index = 1;
                    }

                    int rep = info.rep.@object.get_rep();
                    int dock = CheckDock(info.members, rep, 0, null, @object, ref index);

                    if (dock == 0 || dock == 2)
                    {
                        info.Delete();
                        it = RemoveQueued(waiting, it);
                        continue;
                    }
                    if (dock == 5 || (dock == 3 && info.despawn_time >= 0.0f))
                    {
                        foreach (NpcShipInfo dropped in waiting)
                        {
                            dropped.Delete();
                        }
                        waiting.Clear();
                        break;
                    }
                    if (dock == 3)
                    {
                        it = it.Next;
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
                        AddFirstDirective<NpcLaunchDirective>(info, 21).set_target(@object, index, (uint)terminal.type);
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
                    ContentModule.Current.dock_requests.AddLast(reservation.Clone());
                    if ((type & LAUNCH_HAIL_TYPES) != 0)
                    {
                        ((GcsPhantomHandler)GetGcsHandler(0)).add(ship.get_id(), ANY_PHANTOM, LAUNCH_HAIL_DELAY);
                    }

                    GcsLaunchEvent @event = new(info.system);

                    Pub.SpaceObj.GetTerminalInfo(reservation.target, reservation.index, terminal);
                    @event.dock_type = terminal.type;
                    @event.sender = reservation.target;
                    @event.receiver = ship.id;
                    ContentModule.Current.gcs_manager.handle(@event);

                    if ((type & OBJ_STATION) == 0)
                    {
                        Pub.SpaceObj.Launch(ship.get_id(), @object, 0);
                    }
                }

                info.Delete();
                it = RemoveQueued(waiting, it);
                it = it != null ? it.Next : waiting.First;
            }

            if (waiting.Count == 0)
            {
                ContentModule.Current.queued_npc_ships.Remove(@object);
            }
            queue = NpcShipQueue.NextQueue(@object);
        }
        return result;
    }

    private static LinkedListNode<NpcShipInfo>? RemoveQueued(LinkedList<NpcShipInfo> waiting, LinkedListNode<NpcShipInfo> queued)
    {
        LinkedListNode<NpcShipInfo>? next = queued.Next;
        waiting.Remove(queued);
        return next;
    }

    public static void AddGuidedShip(NpcShip? ship)
    {
        ContentModule.Current.behavior_ships.AddLast(ship);
    }

    public static void RemoveGuidedShip(NpcShip? ship)
    {
        for (LinkedListNode<NpcShip?>? node = ContentModule.Current.behavior_ships.First; node != null; node = node.Next)
        {
            if (node.Value == ship)
            {
                node.Value = null;
                return;
            }
        }
    }
}

internal static partial class ShipQueue_cpp
{
    internal static void PlaceLaunchedShip(NpcShipInfo? info, ObjectType type, int dock_type, in Vector position, in Matrix3 orientation)
    {
        if ((type & OBJ_DOCKING_RING) != 0)
        {
            float height = GameRandom.NextSingle(0.0f, 10000.0f);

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

    internal static T AddFirstDirective<T>(NpcShipInfo info, int type) where T : NpcDirective
    {
        T directive = (T)CreateDirective(type)!;
        info.directives.Insert(0, directive);
        return directive;
    }
}
