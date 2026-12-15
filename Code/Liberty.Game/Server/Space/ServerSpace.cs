using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Server.Space;

public static class ServerSpace
{
    internal static void UpdatePhantoms()
    {
        ServerModule.Current._phantomsUpdating = true;

        foreach (var listener in ServerModule.Current._phantoms)
        {
            foreach (var id in listener.Entered)
            {
                PhantomEnterMessage message = new PhantomEnterMessage { Object = id, Phantom = listener, System = listener.System };
                Controllers.SendToAll(message);
            }
            listener.Entered.Clear();

            foreach (var id in listener.Left)
            {
                PhantomLeaveMessage message = new PhantomLeaveMessage { Object = id, Phantom = listener, System = listener.System };
                Controllers.SendToAll(message);
            }
            listener.Left.Clear();
        }

        ServerModule.Current._phantomsUpdating = false;
    }

    internal static void ForgetFound(ServerObject? @object)
    {
        if (ServerModule.Current._lastFoundObject.Get() == @object)
        {
            ServerModule.Current._lastFoundObject.CopyFrom((ServerObject?)null);
        }
    }

    public static ServerObject? FindGameObject(ObjectId id)
    {
        ServerObject? @object = null;
        StarSystem? system = null;
        if (!FindObject(id, ref @object, ref system))
        {
            @object = null;
        }
        return @object;
    }

    public static void Startup(bool allowPvp)
    {
        ServerModule.Current._allowPvp = allowPvp;
        SystemDatabase.Startup();
        ServerFuseDatabase.Load();
    }

    public static void Shutdown()
    {
        ServerFuseDatabase.Shutdown();
        SystemDatabase.Shutdown();
    }

    public static void RemoveClient(ClientId client)
    {
        StarSystem? system = FindStarSystem(ServerModule.Current.Players[client].System);
        if (system != null)
        {
            system.RemoveClient(client);
        }
    }

    public static void AddJumpedShip(ServerShip ship)
    {
        ServerModule.Current._jumpedShips.Add(ship);
    }

    public static void RemoveJumpedShip(ServerShip ship)
    {
        ServerModule.Current._jumpedShips.RemoveAll(jumped => jumped == ship);
    }

    public static void Update(float delta)
    {
        SystemDatabase.Update(delta);
        UpdatePhantoms();

        foreach (var ship in ServerModule.Current._jumpedShips)
        {
            ShipJumpedMessage message = new ShipJumpedMessage();
            message.System = ship.RequiredSystem.GetId();
            message.Ship = ship.GetId();
            message.Gate = ship.JumpGate;
            Controllers.SendToAll(message);
        }
        ServerModule.Current._jumpedShips.Clear();
    }

    public static StarSystem? FindStarSystem(SystemId id)
    {
        if (!id.IsValid)
        {
            return null;
        }

        return ServerModule.Current._systemMap.GetValueOrDefault(id);
    }

    public static void TakeHomelessObject(ServerObject @object, PhysicsSystem.CreateParameters parameters)
    {
        for (int index = 0; index < ServerModule.Current._homelessObjects.Count; index++)
        {
            if (ServerModule.Current._homelessObjects[index].Object == @object)
            {
                parameters.CopyFrom(ServerModule.Current._homelessObjects[index].Parameters);
                ServerModule.Current._homelessObjects.RemoveAt(index);
                ForgetFound(@object);
                return;
            }
        }
    }

    public static void DestroyHomelessObject(ServerObject @object)
    {
        for (int index = 0; index < ServerModule.Current._homelessObjects.Count; index++)
        {
            if (ServerModule.Current._homelessObjects[index].Object == @object)
            {
                ServerModule.Current._homelessObjects.RemoveAt(index);
                ForgetFound(@object);

                ObjectDestroyedMessage message = new ObjectDestroyedMessage();
                message.Object = @object.GetId();
                Controllers.SendToAll(message);

                @object.Delete();
                return;
            }
        }
    }

    public static void AddHomelessObject(ServerObject @object, PhysicsSystem.CreateParameters parameters)
    {
        HomelessObject homeless = new HomelessObject { Object = @object };
        homeless.Parameters.CopyFrom(parameters);
        ServerModule.Current._homelessObjects.Add(homeless);
    }

    public static void ForgetObject(ObjectId id)
    {
        ServerObject? @object = ServerModule.Current._lastFoundObject.Get();
        if (@object != null && @object.CommonSimpleObject().GetId() == id)
        {
            ServerModule.Current._lastFoundObject.CopyFrom((ServerObject?)null);
        }
    }

    public static bool FindLiveObject(ObjectId id, [NotNullWhen(true)] ref ServerObject? @object, ref StarSystem? system)
    {
        if (FindObject(id, ref @object, ref system) && !@object.IsDead())
        {
            return true;
        }
        @object = null;
        return false;
    }

    public static SpaceObject? GetLiveObject(ObjectId id)
    {
        ServerObject? @object = FindGameObject(id);
        if (@object != null && @object.IsDead())
        {
            @object = null;
        }
        return @object;
    }

    public static bool FindObject(ObjectId id, [NotNullWhen(true)] ref ServerObject? @object, ref StarSystem? system)
    {
        @object = null;
        system = null;

        if (id.IsStatic)
        {
            if (ServerModule.Current._globalSolarMap.TryGetValue(id, out ServerObject? found))
            {
                @object = found;
                system = @object.StarSystem;
                return true;
            }
        }
        else
        {
            if (ServerModule.Current._globalNonSolarMap.TryGetValue(id, out ServerObject? found))
            {
                @object = found;
                system = @object.StarSystem;
                return true;
            }
        }

        foreach (var homeless in ServerModule.Current._homelessObjects)
        {
            if (homeless.Object.GetId() == id)
            {
                @object = homeless.Object;
                system = null;
                return true;
            }
        }

        return false;
    }

    public static void GetLaunchPosition(ClientId client, ref ObjectId dockObject, ref int dockIndex, ref Vector position, ref Quaternion orientation)
    {
        dockObject = ObjectId.None;
        dockIndex = -1;

        PlayerData player = ServerModule.Current.Players[client];
        StarSystem? system = FindStarSystem(player.System);
        bool docked = false;

        if (player.LaunchBase.IsValid)
        {
            List<SpaceObject> docks = new();
            if (system != null)
            {
                system.FindDocking(docks, player.LaunchBase);
            }

            if (docks.Count != 0)
            {
                ServerObject dock = (ServerObject)docks[0];
                dockObject = dock.GetId();
                if (dock.GetObjectType() == ObjectType.DockingRing)
                {
                    dockIndex = 1;
                }
                else
                {
                    ServerModule.Current._freeTerminal = -1;
                    FreeTerminalMessage message = new FreeTerminalMessage();
                    message.Client = client;
                    message.Object = dockObject;
                    Controllers.SendToAll(message);
                    dockIndex = ServerModule.Current._freeTerminal == -1 ? 0 : ServerModule.Current._freeTerminal;
                }

                Matrix3 matrix = default;
                ((EquippedObject)dock.CommonSimpleObject()).GetLaunchPoint(ref position, ref matrix, dockIndex);
                orientation = new Quaternion(matrix);
                docked = true;
            }
            else
            {
                GameLog.Warning($"No docking rings for base {player.LaunchBase:X}");

                SimpleObject? @base = system?.Find(new ObjectId(player.LaunchBase.Value))?.GetCommonObject() as SimpleObject;
                if (@base != null)
                {
                    Vector direction = -@base.GetPosition();
                    direction.Normalize();

                    Vector center = default;
                    position = @base.GetPosition() + direction * @base.GetPhysicalRadius(ref center) * 2.2f;
                    orientation = new Quaternion(OrientationMatrices.Look(direction));
                    docked = true;
                }
            }

            player.LaunchBase = BaseId.None;
        }
        else if (!player.StartingRing.IsEmpty() && system != null)
        {
            Solar? solar = system.FindSolar(player.StartingRing.Id)?.GetCommonObject() as Solar;
            if (solar != null)
            {
                dockObject = solar.GetId();
                dockIndex = solar.GetObjectType() == ObjectType.DockingRing ? 1 : 0;

                Matrix3 matrix = default;
                solar.GetLaunchPoint(ref position, ref matrix, dockIndex);
                orientation = new Quaternion(matrix);
                docked = true;
            }
        }

        if (!docked)
        {
            position = player.GetPosition();
            orientation = new Quaternion(player.GetOrientation());
        }
    }

    public static StarSystem? FindObjectSystem(ObjectId id)
    {
        ServerObject? @object = null;
        StarSystem? system = null;
        FindObject(id, ref @object, ref system);

        return system;
    }
}
