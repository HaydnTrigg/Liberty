using static Liberty.Game.Common.Constants_cpp;

namespace Liberty.Game.Common;

public static partial class Globals
{
    public static bool ReadConstants(string? file_name)
    {
        string path = "";
        GetFileSysPath(ref path, file_name, DALib.Data);

        using INI_Reader ini = new INI_Reader();
        if (!ini.open(path, false))
        {
            return false;
        }

        while (ini.read_header())
        {
            if (ini.is_header("Constants"))
            {
                read_block(ini, CONSTANTS);
            }
            else if (ini.is_header("EngineEquipConsts"))
            {
                read_block(ini, ENGINE_EQUIP_CONSTS);
            }
            else if (ini.is_header("ShieldEquipConsts"))
            {
                read_block(ini, SHIELD_EQUIP_CONSTS);
            }
            else if (ini.is_header("ThrusterEquipConsts"))
            {
                read_block(ini, THRUSTER_EQUIP_CONSTS);
            }
            else if (ini.is_header("PhySysConsts"))
            {
                read_block(ini, PHYSYS_CONSTS);
            }
            else if (ini.is_header("CommConsts"))
            {
                read_block(ini, COMM_CONSTS);
            }
            else if (ini.is_header("CollisionConsts"))
            {
                Collision.Load(ini);
            }
        }
        return true;
    }

    public static void CensusConstants(CensusWriter census)
    {
        census_block(census, "Constants", CONSTANTS);
        census_block(census, "EngineEquipConsts", ENGINE_EQUIP_CONSTS);
        census_block(census, "ShieldEquipConsts", SHIELD_EQUIP_CONSTS);
        census_block(census, "ThrusterEquipConsts", THRUSTER_EQUIP_CONSTS);
        census_block(census, "PhySysConsts", PHYSYS_CONSTS);
        census_block(census, "CommConsts", COMM_CONSTS);
    }
}

internal static partial class Constants_cpp
{
    internal static float test_value = 3.1415f;
    internal static string test_string = "sample";

    public enum ConstantType
    {
        FLOAT = 0,
        DOUBLE = 1,
        INT = 2,
        VECTOR = 3,
        ID = 4,
        TEXT = 5,
    }

    public partial class Constant
    {
        public string? name;
        public ConstantType type;
        public object? value;
    }

    internal delegate ref T Pointer<T>();

    internal static Constant[] CONSTANTS =
    {
        new Constant { name = "TestValue", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref test_value) },
        new Constant { name = "TestString", type = ConstantType.TEXT, value = new Pointer<string>(() => ref test_string) },
        new Constant { name = "COLLISION_DAMAGE_FACTOR", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref COLLISION_DAMAGE_FACTOR) },
        new Constant { name = "LOOT_OWNER_SAFE_TIME", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref LOOT_OWNER_SAFE_TIME) },
        new Constant { name = "LOOT_UNSEEN_LIFE_TIME", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref LOOT_UNSEEN_LIFE_TIME) },
        new Constant { name = "LOOT_UNSEEN_RADIUS", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref LOOT_UNSEEN_RADIUS) },
        new Constant { name = "MUSIC_CROSS_FADE_DELAY", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref MUSIC_CROSS_FADE_DELAY) },
        new Constant { name = "JETTISONED_CARGO_VELOCITY", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref JETTISONED_CARGO_VELOCITY) },
        new Constant { name = "SND_CARGO_JETTISONED", type = ConstantType.ID, value = new Pointer<ID_String>(() => ref SND_CARGO_JETTISONED) },
        new Constant { name = "MUZZLE_CONE_ANGLE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref MUZZLE_CONE_ANGLE) },
        new Constant { name = "FIRE_FAILED_SOUND", type = ConstantType.ID, value = new Pointer<ID_String>(() => ref FIRE_FAILED_SOUND) },
        new Constant { name = "FIRE_FAILED_DELAY", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref FIRE_FAILED_DELAY) },
        new Constant { name = "PLAYER_COLLISION_GROUP_HIT_PTS_SCALE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PLAYER_COLLISION_GROUP_HIT_PTS_SCALE) },
        new Constant { name = "PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE) },
        new Constant { name = "MAX_PLAYER_AMMO", type = ConstantType.INT, value = new Pointer<int>(() => ref MAX_PLAYER_AMMO) },
    };

    internal static Constant[] ENGINE_EQUIP_CONSTS =
    {
        new Constant { name = "CRUISING_SPEED", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.CRUISING_SPEED) },
        new Constant { name = "CRUISE_ACCEL_TIME", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.CRUISE_ACCEL_TIME) },
        new Constant { name = "CRUISE_DRAG", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.CRUISE_DRAG) },
        new Constant { name = "CRUISE_DISRUPT_TIME", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.CRUISE_DISRUPT_TIME) },
        new Constant { name = "MAX_DELTA_FX_THROTTLE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.MAX_DELTA_FX_THROTTLE) },
        new Constant { name = "MAX_ENGINE_FX_THROTTLE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.MAX_ENGINE_FX_THROTTLE) },
        new Constant { name = "THROTTLE_STEADY_TIME", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.THROTTLE_STEADY_TIME) },
        new Constant { name = "THROTTLE_ATTEN_MOD_RANGE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.THROTTLE_ATTEN_MOD_RANGE) },
        new Constant { name = "DELTA_THROTTLE_ATTEN_MOD_CHANGING", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.DELTA_THROTTLE_ATTEN_MOD_CHANGING) },
        new Constant { name = "DELTA_THROTTLE_ATTEN_MOD_STEADY", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.DELTA_THROTTLE_ATTEN_MOD_STEADY) },
        new Constant { name = "CRUISE_STEADY_TIME", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.CRUISE_STEADY_TIME) },
        new Constant { name = "DELTA_CRUISE_ATTEN_MOD_STEADY", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.DELTA_CRUISE_ATTEN_MOD_STEADY) },
        new Constant { name = "CRUISE_ATTEN_MOD_RANGE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref EngineEquipConsts.CRUISE_ATTEN_MOD_RANGE) },
    };

    internal static Constant[] SHIELD_EQUIP_CONSTS =
    {
        new Constant { name = "HULL_DAMAGE_FACTOR", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref ShieldEquipConsts.HULL_DAMAGE_FACTOR) },
    };

    internal static Constant[] THRUSTER_EQUIP_CONSTS =
    {
        new Constant { name = "INTERIOR_SOUND_NAME", type = ConstantType.ID, value = new Pointer<ID_String>(() => ref ThrusterEquipConsts.INTERIOR_SOUND_NAME) },
        new Constant { name = "EXTERIOR_SOUND_NAME", type = ConstantType.ID, value = new Pointer<ID_String>(() => ref ThrusterEquipConsts.EXTERIOR_SOUND_NAME) },
        new Constant { name = "MAX_VOLUME_FORCE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref ThrusterEquipConsts.MAX_VOLUME_FORCE) },
        new Constant { name = "MIN_VOLUME_FORCE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref ThrusterEquipConsts.MIN_VOLUME_FORCE) },
        new Constant { name = "INSIDE_CONE_ANGLE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref ThrusterEquipConsts.INSIDE_CONE_ANGLE) },
        new Constant { name = "OUTSIDE_CONE_ANGLE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref ThrusterEquipConsts.OUTSIDE_CONE_ANGLE) },
        new Constant { name = "OUTSIDE_CONE_ATTENUATION", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref ThrusterEquipConsts.OUTSIDE_CONE_ATTENUATION) },
    };

    internal static Constant[] PHYSYS_CONSTS =
    {
        new Constant { name = "PHYSICAL_SIM_RATE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.PHYSICAL_SIM_RATE) },
        new Constant { name = "MAX_SPAWNED_MINDIST_COUNT", type = ConstantType.INT, value = new Pointer<int>(() => ref PhySys.MAX_SPAWNED_MINDIST_COUNT) },
        new Constant { name = "ANOM_LIMITS_MAX_VELOCITY", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.ANOM_LIMITS_MAX_VELOCITY) },
        new Constant { name = "ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI) },
        new Constant { name = "MATERIAL_FRICTION", type = ConstantType.DOUBLE, value = new Pointer<double>(() => ref PhySys.MATERIAL_FRICTION) },
        new Constant { name = "MATERIAL_ELASTICITY", type = ConstantType.DOUBLE, value = new Pointer<double>(() => ref PhySys.MATERIAL_ELASTICITY) },
        new Constant { name = "MIN_TIME_BETWEEN_COLLISIONS", type = ConstantType.DOUBLE, value = new Pointer<double>(() => ref PhySys.MIN_TIME_BETWEEN_COLLISIONS) },
        new Constant { name = "RMGR_LOOK_AHEAD_TIME_WORLD", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RMGR_LOOK_AHEAD_TIME_WORLD) },
        new Constant { name = "RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD) },
        new Constant { name = "RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD) },
        new Constant { name = "RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD) },
        new Constant { name = "RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD) },
        new Constant { name = "RMGR_LOOK_AHEAD_TIME_INTRA", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RMGR_LOOK_AHEAD_TIME_INTRA) },
        new Constant { name = "RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA) },
        new Constant { name = "RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA) },
        new Constant { name = "RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA) },
        new Constant { name = "RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA) },
        new Constant { name = "DEFAULT_LINEAR_DAMPING", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.DEFAULT_LINEAR_DAMPING) },
        new Constant { name = "DEFAULT_ANGULAR_DAMPING", type = ConstantType.VECTOR, value = new Pointer<Vector>(() => ref PhySys.DEFAULT_ANGULAR_DAMPING) },
        new Constant { name = "GOLEM_CHILD_MASS", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.GOLEM_CHILD_MASS) },
        new Constant { name = "GOLEM_CHILD_LINEAR_DAMP", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.GOLEM_CHILD_LINEAR_DAMP) },
        new Constant { name = "GOLEM_CHILD_ANGULAR_DAMP", type = ConstantType.VECTOR, value = new Pointer<Vector>(() => ref PhySys.GOLEM_CHILD_ANGULAR_DAMP) },
        new Constant { name = "GOLEM_MAX_DELTA_POSITION", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.GOLEM_MAX_DELTA_POSITION) },
        new Constant { name = "GOLEM_DELTA_ORIENTATION", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.GOLEM_DELTA_ORIENTATION) },
        new Constant { name = "GOLEM_MAX_TRANSLATION_FORCE", type = ConstantType.VECTOR, value = new Pointer<Vector>(() => ref PhySys.GOLEM_MAX_TRANSLATION_FORCE) },
        new Constant { name = "GOLEM_MAX_TORQUE", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.GOLEM_MAX_TORQUE) },
        new Constant { name = "GOLEM_FORCE_FACTOR", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.GOLEM_FORCE_FACTOR) },
        new Constant { name = "GOLEM_DAMP_FACTOR", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.GOLEM_DAMP_FACTOR) },
        new Constant { name = "GOLEM_TORQUE_FACTOR", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.GOLEM_TORQUE_FACTOR) },
        new Constant { name = "GOLEM_ANGULAR_DAMP_FACTOR", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.GOLEM_ANGULAR_DAMP_FACTOR) },
        new Constant { name = "RC_MAX_DELTA_POSITION", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RC_MAX_DELTA_POSITION) },
        new Constant { name = "RC_MAX_DELTA_ORIENTATION", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref PhySys.RC_MAX_DELTA_ORIENTATION) },
    };

    internal static Constant[] COMM_CONSTS =
    {
        new Constant { name = "COMM_PLAYER_FAR_DIST", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref COMM_PLAYER_FAR_DIST) },
        new Constant { name = "COMM_PLAYER_FAR_DIST_ATTEN", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref COMM_PLAYER_FAR_DIST_ATTEN) },
        new Constant { name = "CHATTER_MAX_DIST", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref CHATTER_MAX_DIST) },
        new Constant { name = "CHATTER_MAX_DIST_ATTEN", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref CHATTER_MAX_DIST_ATTEN) },
        new Constant { name = "CHATTER_START_ATTEN", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref CHATTER_START_ATTEN) },
        new Constant { name = "COMM_CONFLICT_PRIORITY_CUTOFF", type = ConstantType.INT, value = new Pointer<int>(() => ref COMM_CONFLICT_PRIORITY_CUTOFF) },
        new Constant { name = "WALLA_MAX_DIST", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref WALLA_MAX_DIST) },
        new Constant { name = "WALLA_MAX_DIST_ATTEN", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref WALLA_MAX_DIST_ATTEN) },
        new Constant { name = "WALLA_START_ATTEN", type = ConstantType.FLOAT, value = new Pointer<float>(() => ref WALLA_START_ATTEN) },
        new Constant { name = "WALLA_PRIORITY_CUTOFF", type = ConstantType.INT, value = new Pointer<int>(() => ref WALLA_PRIORITY_CUTOFF) },
    };

    internal static void read_block(INI_Reader ini, Constant[] table)
    {
        while (ini.read_value())
        {
            Constant? constant = null;
            foreach (Constant entry in table)
            {
                if (ini.is_value(entry.name))
                {
                    constant = entry;
                    break;
                }
            }
            if (constant == null)
            {
                COMMON_WARNING("Common/Constants.cpp", 197, "Unknown Constant definition: %s", ini.get_line_ptr());
                continue;
            }

            switch (constant.type)
            {
                case ConstantType.FLOAT:
                    ((Pointer<float>)constant.value!)() = (float)ini.value_num(0);
                    break;
                case ConstantType.DOUBLE:
                    ((Pointer<double>)constant.value!)() = ini.value_num(0);
                    break;
                case ConstantType.INT:
                    ((Pointer<int>)constant.value!)() = CRuntime.LegacyFtol(ini.value_num(0));
                    break;
                case ConstantType.VECTOR:
                    {
                        ref Vector vector = ref ((Pointer<Vector>)constant.value!)();
                        vector.X = (float)ini.value_num(0);
                        vector.Y = (float)ini.value_num(1);
                        vector.Z = (float)ini.value_num(2);
                    }
                    break;
                case ConstantType.ID:
                    ((Pointer<ID_String>)constant.value!)() = ini.get_value_ptr();
                    break;
                case ConstantType.TEXT:
                    ((Pointer<string>)constant.value!)() = Text.Fit(ini.get_value_ptr(), 128 - 1);
                    break;
            }
        }
    }

    internal static void census_block(CensusWriter census, string? block, Constant[] table)
    {
        using CensusScope scope = new CensusScope(census, "%s", block);
        foreach (Constant entry in table)
        {
            switch (entry.type)
            {
                case ConstantType.FLOAT:
                    census.real(entry.name, ((Pointer<float>)entry.value!)());
                    break;
                case ConstantType.DOUBLE:
                    census.real64(entry.name, ((Pointer<double>)entry.value!)());
                    break;
                case ConstantType.INT:
                    census.integer(entry.name, ((Pointer<int>)entry.value!)());
                    break;
                case ConstantType.VECTOR:
                    census.vector(entry.name, ((Pointer<Vector>)entry.value!)());
                    break;
                case ConstantType.ID:
                    census.hex(entry.name, ((Pointer<ID_String>)entry.value!)().get_id());
                    break;
                case ConstantType.TEXT:
                    census.text(entry.name, ((Pointer<string>)entry.value!)());
                    break;
            }
        }
    }
}
