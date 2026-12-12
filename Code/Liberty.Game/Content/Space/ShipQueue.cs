using System.Collections.Generic;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Docking;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Space;

public static class ShipQueue
{
    public static LinkedListNode<DockReservation>? FindDockEntry(LinkedList<DockReservation> reservations, uint ship)
    {
        for (LinkedListNode<DockReservation>? node = reservations.First; node != null; node = node.Next)
        {
            if (node.Value.Ship == ship)
            {
                return node;
            }
        }
        return null;
    }

    public static bool QueueNpcShip(NpcShipInfo info, uint queueObject, out NpcShip? ship)
    {
        if (!ContentModule.Current._queuedNpcShips.TryGetValue(queueObject, out LinkedList<NpcShipInfo>? waiting))
        {
            waiting = new LinkedList<NpcShipInfo>();
            ContentModule.Current._queuedNpcShips.Add(queueObject, waiting);
        }
        waiting.AddLast(info.Clone());

        ship = CreateQueuedShips();
        return ContentModule.Current._queuedNpcShips.TryGetValue(queueObject, out LinkedList<NpcShipInfo>? left) && left.Count != 0;
    }

    public static NpcShip? CreateQueuedShips()
    {
        NpcShip? result = null;
        uint? queue = NpcShipQueue.NextQueue(null);

        while (queue is uint objectId)
        {
            LinkedList<NpcShipInfo> waiting = ContentModule.Current._queuedNpcShips[objectId];
            LinkedListNode<NpcShipInfo>? node = waiting.First;

            while (node != null)
            {
                ObjectType type = ObjectType.None;

                if (!SpaceObjects.GetType(objectId, ref type))
                {
                    foreach (NpcShipInfo dropped in waiting)
                    {
                        dropped.Delete();
                    }
                    waiting.Clear();
                    break;
                }

                NpcShipInfo info = node.Value;
                int index = info.DockIndex;
                SpaceObjects.TerminalInfo terminal = new();
                Vector dockPosition = default;
                Matrix3 dockOrientation = default;

                if ((type & ObjectType.Gates) != 0)
                {
                    if (info.FormationPosition == 0 || info.Leader == -1)
                    {
                        AddFirstDirective<NpcDelayDirective>(info, 1).SetDelay(2.0f);
                    }
                }
                else if ((type & SpaceSupport.DockObjectTypes) != 0)
                {
                    if ((type & ObjectType.DockingRing) != 0)
                    {
                        index = 1;
                    }

                    int reputation = info.Reputation.Object.GetReputation();
                    int dock = DockPoints.CheckDock(info.Members, reputation, 0, null, objectId, ref index);

                    if (dock == 0 || dock == 2)
                    {
                        info.Delete();
                        node = RemoveQueued(waiting, node);
                        continue;
                    }
                    if (dock == 5 || (dock == 3 && info.DespawnTime >= 0.0f))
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
                        node = node.Next;
                        continue;
                    }

                    if (dock == 4)
                    {
                        SpaceObjects.GetTerminalInfo(objectId, index, terminal);
                        SpaceObjects.GetHardpoint(objectId, terminal.Hardpoint, ref dockPosition, ref dockOrientation);
                    }
                    PlaceLaunchedShip(info, type, terminal.Type, dockPosition, dockOrientation);

                    bool moor = terminal.Type != 2 && terminal.Type != 3 && terminal.Type != 4 && terminal.Type != 5;

                    if (info.DespawnTime != -1.0f || moor)
                    {
                        AddFirstDirective<NpcLaunchDirective>(info, 21).SetTarget(objectId, index, (uint)terminal.Type);
                    }
                }

                info.DockIndex = index;
                info.SpawnObject = objectId;

                NpcShip ship = new NpcShip(info);

                if (info.DespawnTime >= 0.0f)
                {
                    result = ship;
                }
                info.System.AddShip(ship);

                ControlledObject created = ship;

                ContentMessage.Send(ObjectIds.All, ContentMessage.NpcCreated, created);
                if ((type & ObjectType.Gates) != 0)
                {
                    SpaceObjects.JumpIn(ship.GetId(), objectId);
                }
                else if ((type & SpaceSupport.DockObjectTypes) != 0)
                {
                    DockReservation reservation = new();

                    reservation.System = info.System.GetId();
                    reservation.Target = objectId;
                    reservation.DockPointIndex = index;
                    reservation.Ship = ship.Id;
                    reservation.AtPoint = true;
                    ContentModule.Current._dockRequests.AddLast(reservation.Clone());
                    if ((type & SpaceSupport.LaunchHailTypes) != 0)
                    {
                        ((GcsPhantomHandler)GcsHandlers.GetHandler(0)).AddPendingHail(ship.GetId(), SpaceSupport.AnyPhantom, SpaceSupport.LaunchHailDelay);
                    }

                    GcsLaunchEvent @event = new(info.System);

                    SpaceObjects.GetTerminalInfo(reservation.Target, reservation.DockPointIndex, terminal);
                    @event.DockType = terminal.Type;
                    @event.Sender = reservation.Target;
                    @event.Receiver = ship.Id;
                    ContentModule.Current._gcsManager.Handle(@event);

                    if ((type & ObjectType.Station) == 0)
                    {
                        SpaceObjects.Launch(ship.GetId(), objectId, 0);
                    }
                }

                info.Delete();
                node = RemoveQueued(waiting, node);
                node = node != null ? node.Next : waiting.First;
            }

            if (waiting.Count == 0)
            {
                ContentModule.Current._queuedNpcShips.Remove(objectId);
            }
            queue = NpcShipQueue.NextQueue(objectId);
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
        ContentModule.Current._behaviorShips.AddLast(ship);
    }

    public static void RemoveGuidedShip(NpcShip? ship)
    {
        for (LinkedListNode<NpcShip?>? node = ContentModule.Current._behaviorShips.First; node != null; node = node.Next)
        {
            if (node.Value == ship)
            {
                node.Value = null;
                return;
            }
        }
    }

    internal static void PlaceLaunchedShip(NpcShipInfo? info, ObjectType type, int dockType, in Vector position, in Matrix3 orientation)
    {
        if ((type & ObjectType.DockingRing) != 0)
        {
            float height = GameRandom.NextSingle(0.0f, 10000.0f);

            info.Position = position + new Vector(0.0f, height + 10000.0f, 0.0f);
            return;
        }

        info.Orientation = orientation;
        if (dockType != 3 && dockType != 4 && dockType != 5)
        {
            Matrix3 turn = new(new Quaternion(info.Orientation.GetJ(), MathConstants.Pi));

            info.Orientation = turn * info.Orientation;
        }

        Vector mount = default;
        Matrix3 mountOrientation = default;

        GameApi.FindHardpoint("HpMount", info.ShipArchetype, ref mount, ref mountOrientation);
        mount = info.Orientation * mount + position;

        Vector delta = position - mount;

        delta = info.Orientation.Transpose() * delta;
        info.Position = info.Orientation * delta + position;
    }

    internal static TDirective AddFirstDirective<TDirective>(NpcShipInfo info, int directiveType) where TDirective : NpcDirective
    {
        TDirective directive = (TDirective)NpcDirective.Create(directiveType)!;
        info.Directives.Insert(0, directive);
        return directive;
    }
}
