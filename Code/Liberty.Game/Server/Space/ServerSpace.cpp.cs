
namespace Liberty.Game.Server;
using static Liberty.Game.Server.ServerSpace_cpp;

public static partial class Pub
{
    public static int ReportFreeTerminal(uint arg0, int terminal)
    {
        freeTerminal = terminal;
        return 0;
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
                entered.push_back(simple.get_id());
            }
        }

        public virtual void leave(CObject? @object)
        {
            CSimple? simple = CObjectCast<CSimple>(@object);
            if (simple != null && (simple.get_type() & types) != 0)
            {
                left.push_back(simple.get_id());
            }
        }
    }
}

public static partial class Globals
{
    public static void StartupSpace(uint max_players, bool allow_pvp)
    {
        allowPvP = allow_pvp;
        SysDB.Startup(max_players);
        ServerFuseDB.Load();
    }

    public static void ShutdownSpace()
    {
        ServerFuseDB.Shutdown();
        SysDB.Shutdown();
        foundSystem = null;
    }

    public static void RemoveClientFromSpace(uint client)
    {
        StarSystem? system = FindStarSystem(Players[client].system);
        if (system != null)
        {
            system.remove_client(client);
        }
    }

    public static void AddJumpedShip(Ship? ship)
    {
        jumpedShips.push_back(ship);
    }

    public static void RemoveJumpedShip(Ship? ship)
    {
        jumpedShips.remove(ship);
    }

    public static void UpdateSpace(float delta)
    {
        SysDB.Update(delta);
        UpdatePhantoms();

        foreach (var ship in jumpedShips)
        {
            ShipJumpedMessage message = new ShipJumpedMessage();
            message.system = ship.get_system().get_id();
            message.ship = ship.get_id();
            message.gate = ship.jumpGate;
            SendControllerMessage((int)CONTROLLER_MSG_SHIP_JUMPED, message);
        }
        jumpedShips.clear();
    }

    public static StarSystem? FindStarSystem(uint id)
    {
        if ((id & ID_MASK) == 0)
        {
            return null;
        }

        StdMap<uint, StarSystem>.Iterator it = SysDB.SysMap.find(id);
        return it != SysDB.SysMap.end() ? it.Value.second : null;
    }

    public static bool TakeHomelessObject(GameObject? @object, PhySys.CreateParms parms)
    {
        for (StdList<HomelessObject>.Iterator it = homelessObjects.begin(); it != homelessObjects.end(); ++it)
        {
            if (it.Value.@object == @object)
            {
                parms.CopyFrom(it.Value.parms);
                homelessObjects.erase(it);
                ForgetFound(@object);
                return true;
            }
        }
        return false;
    }

    public static bool DestroyHomelessObject(GameObject? @object)
    {
        for (StdList<HomelessObject>.Iterator it = homelessObjects.begin(); it != homelessObjects.end(); ++it)
        {
            if (it.Value.@object == @object)
            {
                homelessObjects.erase(it);
                ForgetFound(@object);

                ObjectDestroyedMessage message = new ObjectDestroyedMessage();
                message.@object = @object.get_id();
                SendControllerMessage((int)CONTROLLER_MSG_OBJECT_DESTROYED, message);

                @object.Delete();
                return true;
            }
        }
        return false;
    }

    public static void AddHomelessObject(GameObject? @object, PhySys.CreateParms parms)
    {
        HomelessObject homeless = new HomelessObject();
        homeless.@object = @object;
        homeless.parms.CopyFrom(parms);
        homelessObjects.push_back(homeless);
    }

    public static void ForgetObject(uint id)
    {
        GameObject? @object = lastFound.get();
        if (@object != null && CObjectCast<CSimple>(@object).get_id() == id)
        {
            lastFound.CopyFrom((GameObject?)null);
            foundSystem = null;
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
            if (SysDB.globalSolarMap.TryGetValue(id, out GameObject? found))
            {
                @object = found;
                system = @object.starSystem;
                return true;
            }
        }
        else
        {
            if (SysDB.globalNonSolarMap.TryGetValue(id, out GameObject? found))
            {
                @object = found;
                system = @object.starSystem;
                return true;
            }
        }

        foreach (var homeless in homelessObjects)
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

        PlayerData player = Players[client];
        StarSystem? system = FindStarSystem(player.system);
        bool docked = false;

        if ((player.unknown410 & ID_MASK) != 0)
        {
            StdList<IObjRW?> docks = new();
            if (system != null)
            {
                system.find_docking(docks, player.unknown410);
            }

            if (!docks.empty())
            {
                GameObject? dock = (GameObject?)docks.front();
                dock_object = dock.get_id();
                if ((dock.get_object_type() & OBJ_DOCKING_RING) != 0)
                {
                    dock_index = 1;
                }
                else
                {
                    freeTerminal = -1;
                    FreeTerminalMessage message = new FreeTerminalMessage();
                    message.client = client;
                    message.@object = dock_object;
                    SendControllerMessage((int)CONTROLLER_MSG_FREE_TERMINAL, message);
                    dock_index = freeTerminal == -1 ? 0 : freeTerminal;
                }

                Matrix3 matrix = default;
                CObjectCast<CEqObj>(dock).launch_pos(ref position, ref matrix, dock_index);
                orientation = new Quaternion(matrix);
                docked = true;
            }
            else
            {
                SERVER_WARNING("Server/Space/ServerSpace.cpp", 333, "No docking rings for base %X", player.unknown410);

                CSimple? @base = system != null ? CObjectCast<CSimple>(system.find(player.unknown410)) : null;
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

            player.unknown410 = 0;
        }
        else if (!player.unknown414.IsEmpty() && system != null)
        {
            CSolar? solar = CObjectCast<CSolar>(system.find_solar(player.unknown414.id));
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
    internal static int freeTerminal;

    internal static Watcher<GameObject> lastFound = new();
    internal static StarSystem? foundSystem;

    internal static StdList<Ship?> jumpedShips = new();

    public partial class HomelessObject : IClone<HomelessObject>
    {
        public PhySys.CreateParms parms = new();
        public GameObject? @object;

        public HomelessObject Clone()
        {
            HomelessObject copy = new HomelessObject();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(HomelessObject other)
        {
            parms.CopyFrom(other.parms);
            @object = other.@object;
        }
    }

    internal static StdList<HomelessObject> homelessObjects = new(() => new HomelessObject());

    internal static void UpdatePhantoms()
    {
        phantomsUpdating = true;

        foreach (var listener in phantoms)
        {
            foreach (var id in listener.entered)
            {
                PhantomMessage message = new PhantomMessage();
                message.@object = id;
                message.phantom = listener;
                message.system = listener.system;
                SendControllerMessage((int)CONTROLLER_MSG_PHANTOM_ENTER, message);
            }
            listener.entered.clear();

            foreach (var id in listener.left)
            {
                PhantomMessage message = new PhantomMessage();
                message.@object = id;
                message.phantom = listener;
                message.system = listener.system;
                SendControllerMessage((int)CONTROLLER_MSG_PHANTOM_LEAVE, message);
            }
            listener.left.clear();
        }

        phantomsUpdating = false;
    }

    internal static void ForgetFound(GameObject? @object)
    {
        if (lastFound.get() == @object)
        {
            lastFound.CopyFrom((GameObject?)null);
        }
    }
}
