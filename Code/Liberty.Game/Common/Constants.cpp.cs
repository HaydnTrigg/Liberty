using static Liberty.Game.Common.Constants_cpp;

namespace Liberty.Game.Common;

public static partial class Globals
{
    public static void ReadConstants(string? file_name)
    {
        string path = "";
        GetFileSysPath(ref path, file_name, global::Liberty.Files.FileSystems.DataFolder.Files);

        INI_Reader ini = new INI_Reader();
        if (!ini.open(path))
        {
            return;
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
        }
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
    internal delegate ref T ConstantVariable<T>();

    internal abstract class Constant(string name)
    {
        public readonly string name = name;

        public abstract void read(INI_Reader ini);

        public abstract void census(CensusWriter census);
    }

    internal sealed class FloatConstant(string name, ConstantVariable<float> variable) : Constant(name)
    {
        public override void read(INI_Reader ini) => variable() = (float)ini.value_num(0);
        public override void census(CensusWriter census) => census.real(name, variable());
    }

    internal sealed class DoubleConstant(string name, ConstantVariable<double> variable) : Constant(name)
    {
        public override void read(INI_Reader ini) => variable() = ini.value_num(0);
        public override void census(CensusWriter census) => census.real64(name, variable());
    }

    internal sealed class IntConstant(string name, ConstantVariable<int> variable) : Constant(name)
    {
        public override void read(INI_Reader ini) => variable() = global::Liberty.Files.Ini.CNumbers.LegacyFtol(ini.value_num(0));
        public override void census(CensusWriter census) => census.integer(name, variable());
    }

    internal sealed class VectorConstant(string name, ConstantVariable<Vector> variable) : Constant(name)
    {
        public override void read(INI_Reader ini)
        {
            ref Vector vector = ref variable();
            vector.X = (float)ini.value_num(0);
            vector.Y = (float)ini.value_num(1);
            vector.Z = (float)ini.value_num(2);
        }

        public override void census(CensusWriter census) => census.vector(name, variable());
    }

    internal sealed class IdConstant(string name, ConstantVariable<ID_String> variable) : Constant(name)
    {
        public override void read(INI_Reader ini) => variable() = ini.get_value_ptr();
        public override void census(CensusWriter census) => census.hex(name, variable().get_id());
    }

    internal static Constant[] CONSTANTS =
    {
        new FloatConstant("COLLISION_DAMAGE_FACTOR", () => ref COLLISION_DAMAGE_FACTOR),
        new FloatConstant("LOOT_OWNER_SAFE_TIME", () => ref LOOT_OWNER_SAFE_TIME),
        new FloatConstant("LOOT_UNSEEN_LIFE_TIME", () => ref LOOT_UNSEEN_LIFE_TIME),
        new FloatConstant("LOOT_UNSEEN_RADIUS", () => ref LOOT_UNSEEN_RADIUS),
        new FloatConstant("MUSIC_CROSS_FADE_DELAY", () => ref MUSIC_CROSS_FADE_DELAY),
        new FloatConstant("JETTISONED_CARGO_VELOCITY", () => ref JETTISONED_CARGO_VELOCITY),
        new IdConstant("SND_CARGO_JETTISONED", () => ref SND_CARGO_JETTISONED),
        new FloatConstant("MUZZLE_CONE_ANGLE", () => ref MUZZLE_CONE_ANGLE),
        new IdConstant("FIRE_FAILED_SOUND", () => ref FIRE_FAILED_SOUND),
        new FloatConstant("FIRE_FAILED_DELAY", () => ref FIRE_FAILED_DELAY),
        new FloatConstant("PLAYER_COLLISION_GROUP_HIT_PTS_SCALE", () => ref PLAYER_COLLISION_GROUP_HIT_PTS_SCALE),
        new FloatConstant("PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE", () => ref PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE),
        new IntConstant("MAX_PLAYER_AMMO", () => ref MAX_PLAYER_AMMO),
    };

    internal static Constant[] ENGINE_EQUIP_CONSTS =
    {
        new FloatConstant("CRUISING_SPEED", () => ref EngineEquipConsts.CRUISING_SPEED),
        new FloatConstant("CRUISE_ACCEL_TIME", () => ref EngineEquipConsts.CRUISE_ACCEL_TIME),
        new FloatConstant("CRUISE_DRAG", () => ref EngineEquipConsts.CRUISE_DRAG),
        new FloatConstant("CRUISE_DISRUPT_TIME", () => ref EngineEquipConsts.CRUISE_DISRUPT_TIME),
        new FloatConstant("MAX_DELTA_FX_THROTTLE", () => ref EngineEquipConsts.MAX_DELTA_FX_THROTTLE),
        new FloatConstant("MAX_ENGINE_FX_THROTTLE", () => ref EngineEquipConsts.MAX_ENGINE_FX_THROTTLE),
        new FloatConstant("THROTTLE_STEADY_TIME", () => ref EngineEquipConsts.THROTTLE_STEADY_TIME),
        new FloatConstant("THROTTLE_ATTEN_MOD_RANGE", () => ref EngineEquipConsts.THROTTLE_ATTEN_MOD_RANGE),
        new FloatConstant("DELTA_THROTTLE_ATTEN_MOD_CHANGING", () => ref EngineEquipConsts.DELTA_THROTTLE_ATTEN_MOD_CHANGING),
        new FloatConstant("DELTA_THROTTLE_ATTEN_MOD_STEADY", () => ref EngineEquipConsts.DELTA_THROTTLE_ATTEN_MOD_STEADY),
        new FloatConstant("CRUISE_STEADY_TIME", () => ref EngineEquipConsts.CRUISE_STEADY_TIME),
        new FloatConstant("DELTA_CRUISE_ATTEN_MOD_STEADY", () => ref EngineEquipConsts.DELTA_CRUISE_ATTEN_MOD_STEADY),
        new FloatConstant("CRUISE_ATTEN_MOD_RANGE", () => ref EngineEquipConsts.CRUISE_ATTEN_MOD_RANGE),
    };

    internal static Constant[] SHIELD_EQUIP_CONSTS =
    {
        new FloatConstant("HULL_DAMAGE_FACTOR", () => ref ShieldEquipConsts.HULL_DAMAGE_FACTOR),
    };

    internal static Constant[] THRUSTER_EQUIP_CONSTS =
    {
        new IdConstant("INTERIOR_SOUND_NAME", () => ref ThrusterEquipConsts.INTERIOR_SOUND_NAME),
        new IdConstant("EXTERIOR_SOUND_NAME", () => ref ThrusterEquipConsts.EXTERIOR_SOUND_NAME),
        new FloatConstant("MAX_VOLUME_FORCE", () => ref ThrusterEquipConsts.MAX_VOLUME_FORCE),
        new FloatConstant("MIN_VOLUME_FORCE", () => ref ThrusterEquipConsts.MIN_VOLUME_FORCE),
        new FloatConstant("INSIDE_CONE_ANGLE", () => ref ThrusterEquipConsts.INSIDE_CONE_ANGLE),
        new FloatConstant("OUTSIDE_CONE_ANGLE", () => ref ThrusterEquipConsts.OUTSIDE_CONE_ANGLE),
        new FloatConstant("OUTSIDE_CONE_ATTENUATION", () => ref ThrusterEquipConsts.OUTSIDE_CONE_ATTENUATION),
    };

    internal static Constant[] PHYSYS_CONSTS =
    {
        new FloatConstant("PHYSICAL_SIM_RATE", () => ref PhySys.PHYSICAL_SIM_RATE),
        new IntConstant("MAX_SPAWNED_MINDIST_COUNT", () => ref PhySys.MAX_SPAWNED_MINDIST_COUNT),
        new FloatConstant("ANOM_LIMITS_MAX_VELOCITY", () => ref PhySys.ANOM_LIMITS_MAX_VELOCITY),
        new FloatConstant("ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI", () => ref PhySys.ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI),
        new DoubleConstant("MATERIAL_FRICTION", () => ref PhySys.MATERIAL_FRICTION),
        new DoubleConstant("MATERIAL_ELASTICITY", () => ref PhySys.MATERIAL_ELASTICITY),
        new DoubleConstant("MIN_TIME_BETWEEN_COLLISIONS", () => ref PhySys.MIN_TIME_BETWEEN_COLLISIONS),
        new FloatConstant("RMGR_LOOK_AHEAD_TIME_WORLD", () => ref PhySys.RMGR_LOOK_AHEAD_TIME_WORLD),
        new FloatConstant("RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD", () => ref PhySys.RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD),
        new FloatConstant("RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD", () => ref PhySys.RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD),
        new FloatConstant("RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD", () => ref PhySys.RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD),
        new FloatConstant("RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD", () => ref PhySys.RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD),
        new FloatConstant("RMGR_LOOK_AHEAD_TIME_INTRA", () => ref PhySys.RMGR_LOOK_AHEAD_TIME_INTRA),
        new FloatConstant("RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA", () => ref PhySys.RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA),
        new FloatConstant("RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA", () => ref PhySys.RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA),
        new FloatConstant("RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA", () => ref PhySys.RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA),
        new FloatConstant("RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA", () => ref PhySys.RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA),
        new FloatConstant("DEFAULT_LINEAR_DAMPING", () => ref PhySys.DEFAULT_LINEAR_DAMPING),
        new VectorConstant("DEFAULT_ANGULAR_DAMPING", () => ref PhySys.DEFAULT_ANGULAR_DAMPING),
        new FloatConstant("GOLEM_CHILD_MASS", () => ref PhySys.GOLEM_CHILD_MASS),
        new FloatConstant("GOLEM_CHILD_LINEAR_DAMP", () => ref PhySys.GOLEM_CHILD_LINEAR_DAMP),
        new VectorConstant("GOLEM_CHILD_ANGULAR_DAMP", () => ref PhySys.GOLEM_CHILD_ANGULAR_DAMP),
        new FloatConstant("GOLEM_MAX_DELTA_POSITION", () => ref PhySys.GOLEM_MAX_DELTA_POSITION),
        new FloatConstant("GOLEM_DELTA_ORIENTATION", () => ref PhySys.GOLEM_DELTA_ORIENTATION),
        new VectorConstant("GOLEM_MAX_TRANSLATION_FORCE", () => ref PhySys.GOLEM_MAX_TRANSLATION_FORCE),
        new FloatConstant("GOLEM_MAX_TORQUE", () => ref PhySys.GOLEM_MAX_TORQUE),
        new FloatConstant("GOLEM_FORCE_FACTOR", () => ref PhySys.GOLEM_FORCE_FACTOR),
        new FloatConstant("GOLEM_DAMP_FACTOR", () => ref PhySys.GOLEM_DAMP_FACTOR),
        new FloatConstant("GOLEM_TORQUE_FACTOR", () => ref PhySys.GOLEM_TORQUE_FACTOR),
        new FloatConstant("GOLEM_ANGULAR_DAMP_FACTOR", () => ref PhySys.GOLEM_ANGULAR_DAMP_FACTOR),
        new FloatConstant("RC_MAX_DELTA_POSITION", () => ref PhySys.RC_MAX_DELTA_POSITION),
        new FloatConstant("RC_MAX_DELTA_ORIENTATION", () => ref PhySys.RC_MAX_DELTA_ORIENTATION),
    };

    internal static Constant[] COMM_CONSTS =
    {
        new FloatConstant("COMM_PLAYER_FAR_DIST", () => ref COMM_PLAYER_FAR_DIST),
        new FloatConstant("COMM_PLAYER_FAR_DIST_ATTEN", () => ref COMM_PLAYER_FAR_DIST_ATTEN),
        new FloatConstant("CHATTER_MAX_DIST", () => ref CHATTER_MAX_DIST),
        new FloatConstant("CHATTER_MAX_DIST_ATTEN", () => ref CHATTER_MAX_DIST_ATTEN),
        new FloatConstant("CHATTER_START_ATTEN", () => ref CHATTER_START_ATTEN),
        new IntConstant("COMM_CONFLICT_PRIORITY_CUTOFF", () => ref COMM_CONFLICT_PRIORITY_CUTOFF),
        new FloatConstant("WALLA_MAX_DIST", () => ref WALLA_MAX_DIST),
        new FloatConstant("WALLA_MAX_DIST_ATTEN", () => ref WALLA_MAX_DIST_ATTEN),
        new FloatConstant("WALLA_START_ATTEN", () => ref WALLA_START_ATTEN),
        new IntConstant("WALLA_PRIORITY_CUTOFF", () => ref WALLA_PRIORITY_CUTOFF),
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
                if (table == CONSTANTS && (ini.is_value("TestValue") || ini.is_value("TestString")))
                {
                    continue;
                }

                COMMON_WARNING("Common/Constants.cpp", 197, $"Unknown Constant definition: {ini.get_line_ptr()}");
                continue;
            }

            constant.read(ini);
        }
    }

    internal static void census_block(CensusWriter census, string? block, Constant[] table)
    {
        using CensusScope scope = new CensusScope(census, block!);
        foreach (Constant entry in table)
        {
            entry.census(census);
        }
    }
}
