
using System.Collections.Generic;

namespace Liberty.Game.Server;
using static Liberty.Game.Server.ServerSpace_cpp;

public static partial class Pub
{
    public static void ReportFreeTerminal(int terminal)
    {
        ServerModule.Current.freeTerminal = terminal;
    }
}

public static partial class Phantom
{
    public partial class Listener
    {
        public virtual void enter(CObject? @object)
        {
            CSimple? simple = CObjectCast<CSimple>(@object);
            if (simple != null && (simple.get_type() & types) != 0)
            {
                entered.Add(simple.get_id());
            }
        }

        public virtual void leave(CObject? @object)
        {
            CSimple? simple = CObjectCast<CSimple>(@object);
            if (simple != null && (simple.get_type() & types) != 0)
            {
                left.Add(simple.get_id());
            }
        }
    }
}

public static partial class Globals
{
    public static void StartupSpace(bool allow_pvp)
    {
        ServerModule.Current.allowPvP = allow_pvp;
        SysDB.Startup();
        ServerFuseDB.Load();
    }

    public static void ShutdownSpace()
    {
        ServerFuseDB.Shutdown();
        SysDB.Shutdown();
    }

    public static void RemoveClientFromSpace(uint client)
    {
        StarSystem? system = FindStarSystem(ServerModule.Current.Players[client].system);
        if (system != null)
        {
            system.remove_client(client);
        }
    }

    public static void AddJumpedShip(Ship? ship)
    {
        ServerModule.Current.jumpedShips.Add(ship);
    }

    public static void RemoveJumpedShip(Ship? ship)
    {
        ServerModule.Current.jumpedShips.RemoveAll(jumped => jumped == ship);
    }

    public static void UpdateSpace(float delta)
    {
        SysDB.Update(delta);
        UpdatePhantoms();

        foreach (var ship in ServerModule.Current.jumpedShips)
        {
            ShipJumpedMessage message = new ShipJumpedMessage();
            message.system = ship.get_system().get_id();
            message.ship = ship.get_id();
            message.gate = ship.jumpGate;
            SendControllerMessage((int)CONTROLLER_MSG_SHIP_JUMPED, message);
        }
        ServerModule.Current.jumpedShips.Clear();
    }

    public static StarSystem? FindStarSystem(uint id)
    {
        if ((id & ID_MASK) == 0)
        {
            return null;
        }

        return ServerModule.Current.SysMap.GetValueOrDefault(id);
    }

    public static void TakeHomelessObject(GameObject? @object, PhySys.CreateParms parms)
    {
        for (int index = 0; index < ServerModule.Current.homelessObjects.Count; index++)
        {
            if (ServerModule.Current.homelessObjects[index].@object == @object)
            {
                parms.CopyFrom(ServerModule.Current.homelessObjects[index].parms);
                ServerModule.Current.homelessObjects.RemoveAt(index);
                ForgetFound(@object);
                return;
            }
        }
    }

    public static void DestroyHomelessObject(GameObject? @object)
    {
        for (int index = 0; index < ServerModule.Current.homelessObjects.Count; index++)
        {
            if (ServerModule.Current.homelessObjects[index].@object == @object)
            {
                ServerModule.Current.homelessObjects.RemoveAt(index);
                ForgetFound(@object);

                ObjectDestroyedMessage message = new ObjectDestroyedMessage();
                message.@object = @object.get_id();
                SendControllerMessage((int)CONTROLLER_MSG_OBJECT_DESTROYED, message);

                @object.Delete();
                return;
            }
        }
    }

    public static void AddHomelessObject(GameObject? @object, PhySys.CreateParms parms)
    {
        HomelessObject homeless = new HomelessObject();
        homeless.@object = @object;
        homeless.parms.CopyFrom(parms);
        ServerModule.Current.homelessObjects.Add(homeless);
    }

    public static void ForgetObject(uint id)
    {
        GameObject? @object = ServerModule.Current.lastFound.get();
        if (@object != null && CObjectCast<CSimple>(@object).get_id() == id)
        {
            ServerModule.Current.lastFound.CopyFrom((GameObject?)null);
        }
    }

    public static bool FindLiveObject(uint id, ref GameObject? @object, ref StarSystem? system)
    {
        if (FindObject(id, ref @object, ref system) && !@object.is_dead())
        {
            return true;
        }
        @object = null;
        return false;
    }

    public static IObjRW? GetObjRW(uint id)
    {
        GameObject? @object = FindGameObject(id);
        if (@object != null && @object.is_dead())
        {
            @object = null;
        }
        return @object;
    }

    public static bool FindObject(uint id, ref GameObject? @object, ref StarSystem? system)
    {
        @object = null;
        system = null;

        if ((id & SysDB.solarHashConst) != 0)
        {
            if (ServerModule.Current.globalSolarMap.TryGetValue(id, out GameObject? found))
            {
                @object = found;
                system = @object.starSystem;
                return true;
            }
        }
        else
        {
            if (ServerModule.Current.globalNonSolarMap.TryGetValue(id, out GameObject? found))
            {
                @object = found;
                system = @object.starSystem;
                return true;
            }
        }

        foreach (var homeless in ServerModule.Current.homelessObjects)
        {
            if (homeless.@object.get_id() == id)
            {
                @object = homeless.@object;
                system = null;
                return true;
            }
        }

        return false;
    }

    public static void GetLaunchPosition(uint client, ref uint dock_object, ref int dock_index, ref Vector position, ref Quaternion orientation)
    {
        dock_object = 0;
        dock_index = -1;

        PlayerData player = ServerModule.Current.Players[client];
        StarSystem? system = FindStarSystem(player.system);
        bool docked = false;

        if ((player.launchBase & ID_MASK) != 0)
        {
            List<IObjRW?> docks = new();
            if (system != null)
            {
                system.find_docking(docks, player.launchBase);
            }

            if (docks.Count != 0)
            {
                GameObject? dock = (GameObject?)docks[0];
                dock_object = dock.get_id();
                if ((dock.get_object_type() & OBJ_DOCKING_RING) != 0)
                {
                    dock_index = 1;
                }
                else
                {
                    ServerModule.Current.freeTerminal = -1;
                    FreeTerminalMessage message = new FreeTerminalMessage();
                    message.client = client;
                    message.@object = dock_object;
                    SendControllerMessage((int)CONTROLLER_MSG_FREE_TERMINAL, message);
                    dock_index = ServerModule.Current.freeTerminal == -1 ? 0 : ServerModule.Current.freeTerminal;
                }

                Matrix3 matrix = default;
                CObjectCast<CEqObj>(dock).launch_pos(ref position, ref matrix, dock_index);
                orientation = new Quaternion(matrix);
                docked = true;
            }
            else
            {
                SERVER_WARNING("Server/Space/ServerSpace.cpp", 333, $"No docking rings for base {player.launchBase:X}");

                CSimple? @base = system != null ? CObjectCast<CSimple>(system.find(player.launchBase)) : null;
                if (@base != null)
                {
                    Vector direction = -@base.get_position();
                    direction.Normalize();

                    Vector center = default;
                    position = @base.get_position() + direction * @base.get_physical_radius_r(ref center) * 2.2f;
                    orientation = new Quaternion(LookMatrix(direction));
                    docked = true;
                }
            }

            player.launchBase = 0;
        }
        else if (!player.startingRing.IsEmpty() && system != null)
        {
            CSolar? solar = CObjectCast<CSolar>(system.find_solar(player.startingRing.id));
            if (solar != null)
            {
                dock_object = solar.get_id();
                dock_index = (solar.get_type() & OBJ_DOCKING_RING) != 0 ? 1 : 0;

                Matrix3 matrix = default;
                solar.launch_pos(ref position, ref matrix, dock_index);
                orientation = new Quaternion(matrix);
                docked = true;
            }
        }

        if (!docked)
        {
            position = player.get_position();
            orientation = new Quaternion(player.get_orientation());
        }
    }
}

internal static partial class ServerSpace_cpp
{
    public partial class HomelessObject
    {
        public PhySys.CreateParms parms = new();
        public GameObject? @object;
    }

    internal static void UpdatePhantoms()
    {
        ServerModule.Current.phantomsUpdating = true;

        foreach (var listener in ServerModule.Current.phantoms)
        {
            foreach (var id in listener.entered)
            {
                PhantomMessage message = new PhantomMessage();
                message.@object = id;
                message.phantom = listener;
                message.system = listener.system;
                SendControllerMessage((int)CONTROLLER_MSG_PHANTOM_ENTER, message);
            }
            listener.entered.Clear();

            foreach (var id in listener.left)
            {
                PhantomMessage message = new PhantomMessage();
                message.@object = id;
                message.phantom = listener;
                message.system = listener.system;
                SendControllerMessage((int)CONTROLLER_MSG_PHANTOM_LEAVE, message);
            }
            listener.left.Clear();
        }

        ServerModule.Current.phantomsUpdating = false;
    }

    internal static void ForgetFound(GameObject? @object)
    {
        if (ServerModule.Current.lastFound.get() == @object)
        {
            ServerModule.Current.lastFound.CopyFrom((GameObject?)null);
        }
    }
}

public sealed partial class ServerModule
{
    internal int freeTerminal;

    internal readonly Watcher<GameObject> lastFound = new();

    internal readonly List<Ship?> jumpedShips = new();

    internal readonly List<ServerSpace_cpp.HomelessObject> homelessObjects = new();
}
