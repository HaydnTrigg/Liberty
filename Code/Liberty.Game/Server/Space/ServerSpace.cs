using System.Collections.Generic;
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
                PhantomMessage message = new PhantomMessage();
                message.Object = id;
                message.Phantom = listener;
                message.System = listener.System;
                Controllers.SendToAll((int)ControllerMessage.PhantomEnter, message);
            }
            listener.Entered.Clear();

            foreach (var id in listener.Left)
            {
                PhantomMessage message = new PhantomMessage();
                message.Object = id;
                message.Phantom = listener;
                message.System = listener.System;
                Controllers.SendToAll((int)ControllerMessage.PhantomLeave, message);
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

    public const uint IdMask = 0x3FFFFFFF;

    public static ServerObject? FindGameObject(uint id)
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

    public static void RemoveClient(uint client)
    {
        StarSystem? system = FindStarSystem(ServerModule.Current.Players[client].System);
        if (system != null)
        {
            system.RemoveClient(client);
        }
    }

    public static void AddJumpedShip(ServerShip? ship)
    {
        ServerModule.Current._jumpedShips.Add(ship);
    }

    public static void RemoveJumpedShip(ServerShip? ship)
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
            message.System = ship.GetSystem().GetId();
            message.Ship = ship.GetId();
            message.Gate = ship.JumpGate;
            Controllers.SendToAll((int)ControllerMessage.ShipJumped, message);
        }
        ServerModule.Current._jumpedShips.Clear();
    }

    public static StarSystem? FindStarSystem(uint id)
    {
        if ((id & IdMask) == 0)
        {
            return null;
        }

        return ServerModule.Current._systemMap.GetValueOrDefault(id);
    }

    public static void TakeHomelessObject(ServerObject? @object, PhysicsSystem.CreateParameters parameters)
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

    public static void DestroyHomelessObject(ServerObject? @object)
    {
        for (int index = 0; index < ServerModule.Current._homelessObjects.Count; index++)
        {
            if (ServerModule.Current._homelessObjects[index].Object == @object)
            {
                ServerModule.Current._homelessObjects.RemoveAt(index);
                ForgetFound(@object);

                ObjectDestroyedMessage message = new ObjectDestroyedMessage();
                message.Object = @object.GetId();
                Controllers.SendToAll((int)ControllerMessage.ObjectDestroyed, message);

                @object.Delete();
                return;
            }
        }
    }

    public static void AddHomelessObject(ServerObject? @object, PhysicsSystem.CreateParameters parameters)
    {
        HomelessObject homeless = new HomelessObject();
        homeless.Object = @object;
        homeless.Parameters.CopyFrom(parameters);
        ServerModule.Current._homelessObjects.Add(homeless);
    }

    public static void ForgetObject(uint id)
    {
        ServerObject? @object = ServerModule.Current._lastFoundObject.Get();
        if (@object != null && ObjectCast.To<SimpleObject>(@object).GetId() == id)
        {
            ServerModule.Current._lastFoundObject.CopyFrom((ServerObject?)null);
        }
    }

    public static bool FindLiveObject(uint id, ref ServerObject? @object, ref StarSystem? system)
    {
        if (FindObject(id, ref @object, ref system) && !@object.IsDead())
        {
            return true;
        }
        @object = null;
        return false;
    }

    public static SpaceObject? GetLiveObject(uint id)
    {
        ServerObject? @object = FindGameObject(id);
        if (@object != null && @object.IsDead())
        {
            @object = null;
        }
        return @object;
    }

    public static bool FindObject(uint id, ref ServerObject? @object, ref StarSystem? system)
    {
        @object = null;
        system = null;

        if ((id & SystemDatabase.SolarIdBit) != 0)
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

    public static void GetLaunchPosition(uint client, ref uint dockObject, ref int dockIndex, ref Vector position, ref Quaternion orientation)
    {
        dockObject = 0;
        dockIndex = -1;

        PlayerData player = ServerModule.Current.Players[client];
        StarSystem? system = FindStarSystem(player.System);
        bool docked = false;

        if ((player.LaunchBase & IdMask) != 0)
        {
            List<SpaceObject?> docks = new();
            if (system != null)
            {
                system.FindDocking(docks, player.LaunchBase);
            }

            if (docks.Count != 0)
            {
                ServerObject? dock = (ServerObject?)docks[0];
                dockObject = dock.GetId();
                if ((dock.GetObjectType() & ObjectType.DockingRing) != 0)
                {
                    dockIndex = 1;
                }
                else
                {
                    ServerModule.Current._freeTerminal = -1;
                    FreeTerminalMessage message = new FreeTerminalMessage();
                    message.Client = client;
                    message.Object = dockObject;
                    Controllers.SendToAll((int)ControllerMessage.FreeTerminal, message);
                    dockIndex = ServerModule.Current._freeTerminal == -1 ? 0 : ServerModule.Current._freeTerminal;
                }

                Matrix3 matrix = default;
                ObjectCast.To<EquippedObject>(dock).GetLaunchPoint(ref position, ref matrix, dockIndex);
                orientation = new Quaternion(matrix);
                docked = true;
            }
            else
            {
                GameLog.Warning($"No docking rings for base {player.LaunchBase:X}");

                SimpleObject? @base = system != null ? ObjectCast.To<SimpleObject>(system.Find(player.LaunchBase)) : null;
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

            player.LaunchBase = 0;
        }
        else if (!player.StartingRing.IsEmpty() && system != null)
        {
            Solar? solar = ObjectCast.To<Solar>(system.FindSolar(player.StartingRing.Id));
            if (solar != null)
            {
                dockObject = solar.GetId();
                dockIndex = (solar.GetObjectType() & ObjectType.DockingRing) != 0 ? 1 : 0;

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

    public static StarSystem? FindObjectSystem(uint id)
    {
        ServerObject? @object = null;
        StarSystem? system = null;
        FindObject(id, ref @object, ref system);

        return system;
    }
}
