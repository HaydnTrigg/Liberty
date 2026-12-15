using System.Collections.Generic;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Docking;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Space;

public static class ShipQueue
{
    public static LinkedListNode<DockReservation>? FindDockEntry(LinkedList<DockReservation> reservations, ObjectId ship)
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

    public static bool QueueNpcShip(NpcShipInfo info, ObjectId queueObject, out NpcShip? ship)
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
        ObjectId? queue = NpcShipQueue.NextQueue(null);

        while (queue is ObjectId objectId)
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

                if (type.IsGate)
                {
                    if (info.FormationPosition == 0 || info.Leader == -1)
                    {
                        AddFirstDirective<NpcDelayDirective>(info).SetDelay(2.0f);
                    }
                }
                else if (type.IsDockable)
                {
                    if (type == ObjectType.DockingRing)
                    {
                        index = 1;
                    }

                    int reputation = info.Reputation.Required.GetReputation();
                    DockHostResponse dock = DockPoints.CheckDock(info.Members, reputation, ObjectId.None, null, objectId, ref index);

                    if (dock == DockHostResponse.Hostile || dock == DockHostResponse.DockDenied)
                    {
                        info.Delete();
                        node = RemoveQueued(waiting, node);
                        continue;
                    }
                    if (dock == DockHostResponse.Dock || (dock == DockHostResponse.DockInUse && info.DespawnTime >= 0.0f))
                    {
                        foreach (NpcShipInfo dropped in waiting)
                        {
                            dropped.Delete();
                        }
                        waiting.Clear();
                        break;
                    }
                    if (dock == DockHostResponse.DockInUse)
                    {
                        node = node.Next;
                        continue;
                    }

                    if (dock == DockHostResponse.ProceedDock)
                    {
                        SpaceObjects.GetTerminalInfo(objectId, index, terminal);
                        SpaceObjects.GetHardpoint(objectId, terminal.Hardpoint, ref dockPosition, ref dockOrientation);
                    }
                    PlaceLaunchedShip(info, type, terminal.Type, dockPosition, dockOrientation);

                    bool moor = terminal.Type != TerminalType.Unnamed && terminal.Type != TerminalType.MoorSmall && terminal.Type != TerminalType.MoorMedium &&
                        terminal.Type != TerminalType.MoorLarge;

                    if (info.DespawnTime != -1.0f || moor)
                    {
                        AddFirstDirective<NpcLaunchDirective>(info).SetTarget(objectId, index, terminal.Type);
                    }
                }

                info.DockIndex = index;
                info.SpawnObject = objectId;

                NpcShip ship = new NpcShip(info);

                if (info.DespawnTime >= 0.0f)
                {
                    result = ship;
                }
                info.RequiredSystem.AddShip(ship);

                Controllers.SendMessage(ObjectIds.All, new NpcCreatedMessage { Ship = ship });
                if (type.IsGate)
                {
                    SpaceObjects.JumpIn(ship.GetId(), objectId);
                }
                else if (type.IsDockable)
                {
                    DockReservation reservation = new();

                    reservation.System = info.RequiredSystem.GetId();
                    reservation.Target = objectId;
                    reservation.DockPointIndex = index;
                    reservation.Ship = ship.Id;
                    reservation.AtPoint = true;
                    ContentModule.Current._dockRequests.AddLast(reservation.Clone());
                    if (type is ObjectType.Station or ObjectType.Capital)
                    {
                        ((GcsPhantomHandler)GcsHandlers.Require(GcsHandlerKind.Phantom)).AddPendingHail(ship.GetId(), SpaceSupport.AnyPhantom, SpaceSupport.LaunchHailDelay);
                    }

                    GcsLaunchEvent @event = new(info.System);

                    SpaceObjects.GetTerminalInfo(reservation.Target, reservation.DockPointIndex, terminal);
                    @event.DockType = terminal.Type;
                    @event.Sender = reservation.Target;
                    @event.Receiver = ship.Id;
                    ContentModule.Current._gcsManager.Handle(@event);

                    if (type != ObjectType.Station)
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

    internal static void PlaceLaunchedShip(NpcShipInfo info, ObjectType type, TerminalType dockType, in Vector position, in Matrix3 orientation)
    {
        if (type == ObjectType.DockingRing)
        {
            float height = GameRandom.NextSingle(0.0f, 10000.0f);

            info.Position = position + new Vector(0.0f, height + 10000.0f, 0.0f);
            return;
        }

        info.Orientation = orientation;
        if (dockType != TerminalType.MoorSmall && dockType != TerminalType.MoorMedium && dockType != TerminalType.MoorLarge)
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

    internal static TDirective AddFirstDirective<TDirective>(NpcShipInfo info) where TDirective : NpcDirective, new()
    {
        TDirective directive = new();
        info.Directives.Insert(0, directive);
        return directive;
    }
}
