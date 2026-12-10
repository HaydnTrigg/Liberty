
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ActionsPlayer_cpp;

public partial class Act_AdjAcct
{
    public Act_AdjAcct(MissionBase? mission) : base(mission)
    {
        amount = 0;
    }

    public override void read(INI_Reader ini)
    {
        amount = ini.get_value_int(0);
    }

    public override bool execute()
    {
        if (FindPlayer(mission.owner_client) != null)
        {
            mission.owner_player.adjust_cash(amount);
        }
        return true;
    }
}

public partial class Act_RemoveCargo
{
    public Act_RemoveCargo(MissionBase? mission) : base(mission)
    {
        count = 1;
    }

    public override void read(INI_Reader ini)
    {
        cargo = ini.get_value_string(0);
        if (!ini.is_value_empty(1))
        {
            count = (uint)ini.get_value_int(1);
        }
    }

    public override bool execute()
    {
        MissionLoot? loot = mission.find_loot(mission.find_loot_id(cargo));
        if (loot == null)
        {
            return true;
        }

        uint good = 0;
        Pub.TranslateArchToGood(loot.loot.archID, ref good);

        CargoItemFinder finder = new(good);
        Pub.Player.EnumerateCargo(mission.owner_client, finder);
        if (!IsNullID(finder.id))
        {
            Pub.Player.RemoveCargo(mission.owner_client, finder.id, count);
        }
        return true;
    }
}

public partial class Act_SetShipAndLoadout
{
    public Act_SetShipAndLoadout(MissionBase? mission) : base(mission)
    {
        ship = 0;
    }

    public override void read(INI_Reader ini)
    {
        if (!ini.is_value_empty(0))
        {
            ship_name = ini.get_value_string(0);
            if (CRuntime.StrICmp(ini.get_value_string(0), "none") != 0)
            {
                Pub.GetShipID(ref ship, ini.get_value_string(0));
            }
        }

        if (!ini.is_value_empty(1))
        {
            loadout_name = ini.get_value_string(1);
            if (CRuntime.StrICmp(ini.get_value_string(1), "none") != 0)
            {
                uint id = 0;
                if (Pub.GetLoadoutID(ref id, ini.get_value_string(1)) == 0)
                {
                    Pub.GetLoadout(loadout, id);
                }
            }
        }
    }

    public override bool execute()
    {
        Pub.Player.SetShipAndLoadout(mission.owner_client, ship, loadout);
        return true;
    }
}

public partial class Act_MovePlayer
{
    public Act_MovePlayer(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        position.X = ini.get_value_float(0);
        position.Y = ini.get_value_float(1);
        position.Z = ini.get_value_float(2);
        range = ini.get_value_float(3) * ini.get_value_float(3);
    }

    public override bool execute()
    {
        mission.move_player(position, range);
        return true;
    }
}

public partial class Act_SetOrient
{
    public Act_SetOrient(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        @object = ini.get_value_string(0);
        orientation.W = ini.get_value_float(1);
        orientation.X = ini.get_value_float(2);
        orientation.Y = ini.get_value_float(3);
        orientation.Z = ini.get_value_float(4);
    }

    public override bool execute()
    {
        uint id = mission.find_object_id(@object);
        if (IsNullID(id))
        {
            return false;
        }

        Vector position = default;
        Matrix3 current = default;
        Pub.SpaceObj.GetLocation(id, ref position, ref current);

        if (FindPlayer(mission.owner_client) != null)
        {
            SystemInfo? system = mission.owner_player.get_system();
            if (system != null)
            {
                RelocateShip(id, system.get_id(), position, new Matrix3(orientation));
            }
        }
        return true;
    }
}

public partial class Act_SetInitialPlayerPos
{
    public Act_SetInitialPlayerPos(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        float z = ini.get_value_float(2);
        float y = ini.get_value_float(1);
        float x = ini.get_value_float(0);
        transform.Translation = new Vector(x, y, z);
        float qz = ini.get_value_float(6);
        float qy = ini.get_value_float(5);
        float qx = ini.get_value_float(4);
        float qw = ini.get_value_float(3);
        transform.Orientation = new Matrix3(new Quaternion(qw, qx, qy, qz));
    }

    public override bool execute()
    {
        if (Pub.Player.SetInitialPos(mission.owner_client, transform.Translation) == 0)
        {
            Pub.Player.SetInitialOrnt(mission.owner_client, transform.Orientation);
        }
        return true;
    }
}

public partial class Act_ForceLand
{
    public Act_ForceLand(MissionBase? mission) : base(mission)
    {
        @base = 0;
    }

    public override void read(INI_Reader ini)
    {
        string name = Text.Fit(ini.get_value_string(0), 31);
        Pub.GetBaseID(ref @base, name);
    }

    public override bool execute()
    {
        Pub.Player.ForceLand(mission.owner_client, @base);
        return true;
    }
}

public partial class Act_DockRequest
{
    public Act_DockRequest(MissionBase? mission) : base(mission)
    {
        target = 0;
    }

    public override void read(INI_Reader ini)
    {
        target = Pub.GetNicknameId(ini.get_value_string(0));
    }

    public override bool execute()
    {
        MPlayer? player = GetFirstPlayer();
        if (player == null)
        {
            return false;
        }

        uint ship = player.get_ship_id();
        if (ship != 0)
        {
            Pub.SpaceObj.DockRequest(ship, target);
        }
        return true;
    }
}

public partial class Act_LockDock
{
    public Act_LockDock(MissionBase? mission) : base(mission)
    {
        @object = "";
        gate = "";
        @lock = -1;
    }

    public override void read(INI_Reader ini)
    {
        @object = ini.get_value_string(0);
        gate = ini.get_value_string(1);

        if (CRuntime.StrICmp(ini.get_value_string(2), "lock") == 0)
        {
            @lock = 1;
        }
        else if (CRuntime.StrICmp(ini.get_value_string(2), "unlock") == 0)
        {
            @lock = 0;
        }
    }

    public override bool execute()
    {
        uint id = Pub.GetNicknameId(gate);
        uint client = mission.owner_client;

        if (CRuntime.StrCmp(@object, PLAYER_NICKNAME) == 0)
        {
            if (@lock == 1)
            {
                LockGate(client, id);
            }
            else if (@lock == 0)
            {
                UnlockGate(client, id);
                UnlockGate(ALL_OBJECTS, id);
            }
        }
        else if (CRuntime.StrCmp(@object, "Everyone") == 0)
        {
            if (@lock == 1)
            {
                LockGate(client, id);
                LockGateForNpcs(id);
            }
            else if (@lock == 0)
            {
                UnlockGateForNpcs(id);
                UnlockGate(client, id);
                UnlockGate(ALL_OBJECTS, id);
            }
        }
        return true;
    }
}

public partial class Act_PlayerCanDock
{
    public Act_PlayerCanDock(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        can_dock = ini.get_value_bool(0);

        for (uint i = 1; !ini.is_value_empty(i); i++)
        {
            exceptions.push_back(Pub.GetNicknameId(ini.get_value_string(i)));
        }
    }

    public override bool execute()
    {
        if (FindPlayer(mission.owner_client) != null)
        {
            mission.owner_player.set_dock(can_dock, exceptions);
        }
        return true;
    }
}

public partial class Act_PlayerCanTradelane
{
    public Act_PlayerCanTradelane(MissionBase? mission) : base(mission)
    {
        can_tl = true;
    }

    public override void read(INI_Reader ini)
    {
        can_tl = ini.get_value_bool(0);

        for (uint i = 1; !ini.is_value_empty(i); i += 2)
        {
            StdPair<uint, uint> lane = default;
            lane.first = Pub.GetNicknameId(ini.get_value_string(i));
            lane.second = Pub.GetNicknameId(ini.get_value_string(i + 1));
            exceptions.push_back(lane);
        }
    }

    public override bool execute()
    {
        if (FindPlayer(mission.owner_client) != null)
        {
            mission.owner_player.set_trade_lanes(can_tl, exceptions);
        }
        return true;
    }
}

public partial class Act_EnableManeuver
{
    public Act_EnableManeuver(MissionBase? mission) : base(mission)
    {
        maneuver = -1;
        enable = true;
    }

    public override void read(INI_Reader ini)
    {
        maneuver = BehaviorTypes.get_behavior_id(ini.get_value_string(0));
        enable = ini.get_value_bool(1);
    }

    public override bool execute()
    {
        return Pub.AI.enable_maneuver(mission.owner_player.get_ship_id(), maneuver, enable);
    }
}

public partial class Act_LockManeuvers
{
    public Act_LockManeuvers(MissionBase? mission) : base(mission)
    {
        @lock = false;
    }

    public override void read(INI_Reader ini)
    {
        @lock = ini.get_value_bool(0);
    }

    public override bool execute()
    {
        return Pub.AI.lock_maneuvers(mission.owner_player.get_ship_id(), @lock);
    }
}

public partial class Act_PobjIdle
{
    public Act_PobjIdle(MissionBase? mission) : base(mission)
    {
    }

    public override bool execute()
    {
        if (FindPlayer(mission.owner_client) != null && mission.owner_player.get_ship_id() != 0)
        {
            Pub.AI.DirectiveIdleOp idle = new();
            Pub.AI.SubmitDirective(mission.owner_player.get_ship_id(), idle);
        }
        return true;
    }
}

public partial class Act_PlayerForm
{
    public Act_PlayerForm(MissionBase? mission) : base(mission)
    {
        ship = "";
    }

    public override void read(INI_Reader ini)
    {
        formation = FindFormation(CreateID(ini.get_value_string(0)));
        ship = ini.get_value_string(1);
    }

    public override bool execute()
    {
        if (FindPlayer(mission.owner_client) != null)
        {
            StdList<NpcDirectives?> ships = new();
            ships.push_back(mission.owner_player.get_ship());
            ships.push_back(mission.find_ship(ship));
            FormShips(ships, formation, false);
        }
        return true;
    }
}

public partial class Act_PlayerEnemyClamp
{
    public Act_PlayerEnemyClamp(MissionBase? mission) : base(mission)
    {
        min_enemies = 2;
        max_enemies = 2;
    }

    public override void read(INI_Reader ini)
    {
        min_enemies = ini.get_value_int(0);
        max_enemies = ini.get_value_int(1);
    }

    public override bool execute()
    {
        if (FindPlayer(mission.owner_client) != null && !IsNullID(mission.owner_player.get_ship_id()))
        {
            Pub.AI.set_player_enemy_clamp(mission.owner_player.ship.get_id(), min_enemies, max_enemies);
        }
        return true;
    }
}

public partial class Act_StaticCam
{
    public Act_StaticCam(MissionBase? mission) : base(mission)
    {
        unknown3C = 0.0f;
        unknown40 = 0.0f;
    }

    public override void read(INI_Reader ini)
    {
        transform.Translation.X = ini.get_value_float(0);
        transform.Translation.Y = ini.get_value_float(1);
        transform.Translation.Z = ini.get_value_float(2);

        float z = ini.get_value_float(6);
        float y = ini.get_value_float(5);
        float x = ini.get_value_float(4);
        float w = ini.get_value_float(3);
        Quaternion q = new(w, x, y, z);
        q.Normalize();
        transform.Orientation = new Matrix3(q);

        if (!ini.is_value_empty(7))
        {
            unknown3C = ini.get_value_float(7);
        }
        if (!ini.is_value_empty(8))
        {
            unknown40 = ini.get_value_float(8);
        }
    }

    public override bool execute()
    {
        if (Pub.Player.SetCamera(mission.owner_client, transform, unknown3C, unknown40) == 0)
        {
            mission.hold_player();
        }
        return true;
    }
}

public partial class Act_RevertCam
{
    public Act_RevertCam(MissionBase? mission) : base(mission)
    {
    }

    public override bool execute()
    {
        if (Pub.Player.RevertCamera(mission.owner_client) == 0)
        {
            mission.release_player();
        }
        return true;
    }
}

internal static partial class ActionsPlayer_cpp
{
    public partial class CargoItemFinder : Pub.CargoEnumerator
    {
        public CargoItemFinder(uint good)
        {
            this.good = good;
            found = false;
            id = SUBOBJ_ID_NONE;
        }

        public override void cargo(uint item_good, int count, ushort item_id)
        {
            if (item_good == good && !found)
            {
                id = item_id;
                found = true;
            }
        }

        public uint good;
        public bool found;
        public ushort id;
    }
}
