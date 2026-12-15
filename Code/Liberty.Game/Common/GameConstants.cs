namespace Liberty.Game.Common;

public static class GameConstants
{
    public static void Read(string? fileName)
    {
        string path = "";
        GamePaths.GetFileSystemPath(ref path, fileName, global::Liberty.Files.FileSystems.DataFolder.Files);

        IniFileReader ini = new IniFileReader();
        if (!ini.Open(path))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Constants"))
            {
                ReadBlock(ini, s_constants);
            }
            else if (ini.IsHeader("EngineEquipConsts"))
            {
                ReadBlock(ini, s_engineEquipConsts);
            }
            else if (ini.IsHeader("ShieldEquipConsts"))
            {
                ReadBlock(ini, s_shieldEquipConsts);
            }
            else if (ini.IsHeader("ThrusterEquipConsts"))
            {
                ReadBlock(ini, s_thrusterEquipConsts);
            }
            else if (ini.IsHeader("PhySysConsts"))
            {
                ReadBlock(ini, s_physysConsts);
            }
            else if (ini.IsHeader("CommConsts"))
            {
                ReadBlock(ini, s_commConsts);
            }
        }
    }

    public static void WriteCensus(CensusWriter census)
    {
        WriteBlockCensus(census, "Constants", s_constants);
        WriteBlockCensus(census, "EngineEquipConsts", s_engineEquipConsts);
        WriteBlockCensus(census, "ShieldEquipConsts", s_shieldEquipConsts);
        WriteBlockCensus(census, "ThrusterEquipConsts", s_thrusterEquipConsts);
        WriteBlockCensus(census, "PhySysConsts", s_physysConsts);
        WriteBlockCensus(census, "CommConsts", s_commConsts);
    }

    internal delegate ref T ConstantVariable<T>();

    internal abstract class Constant(string name)
    {
        public readonly string Name = name;

        public abstract void Read(IniFileReader ini);

        public abstract void Census(CensusWriter census);
    }

    internal sealed class FloatConstant(string name, GameConstants.ConstantVariable<float> variable) : GameConstants.Constant(name)
    {
        public override void Read(IniFileReader ini) => variable() = (float)ini.GetValueNumber(0);
        public override void Census(CensusWriter census) => census.Real(Name, variable());
    }

    internal sealed class DoubleConstant(string name, GameConstants.ConstantVariable<double> variable) : GameConstants.Constant(name)
    {
        public override void Read(IniFileReader ini) => variable() = ini.GetValueNumber(0);
        public override void Census(CensusWriter census) => census.Double(Name, variable());
    }

    internal sealed class IntConstant(string name, GameConstants.ConstantVariable<int> variable) : GameConstants.Constant(name)
    {
        public override void Read(IniFileReader ini) => variable() = global::Liberty.Files.Ini.Numbers.TruncateToInt(ini.GetValueNumber(0));
        public override void Census(CensusWriter census) => census.Integer(Name, variable());
    }

    internal sealed class VectorConstant(string name, GameConstants.ConstantVariable<Vector> variable) : GameConstants.Constant(name)
    {
        public override void Read(IniFileReader ini)
        {
            ref Vector vector = ref variable();
            vector.X = (float)ini.GetValueNumber(0);
            vector.Y = (float)ini.GetValueNumber(1);
            vector.Z = (float)ini.GetValueNumber(2);
        }

        public override void Census(CensusWriter census) => census.Vector(Name, variable());
    }

    internal sealed class IdConstant(string name, GameConstants.ConstantVariable<IdString> variable) : GameConstants.Constant(name)
    {
        public override void Read(IniFileReader ini) => variable() = ini.GetValueText();
        public override void Census(CensusWriter census) => census.Hex(Name, variable().GetId());
    }

    internal static GameConstants.Constant[] s_constants =
    {
        new GameConstants.FloatConstant("COLLISION_DAMAGE_FACTOR", () => ref CollisionDamageFactor),
        new GameConstants.FloatConstant("LOOT_OWNER_SAFE_TIME", () => ref LootOwnerSafeTime),
        new GameConstants.FloatConstant("LOOT_UNSEEN_LIFE_TIME", () => ref LootUnseenLifeTime),
        new GameConstants.FloatConstant("LOOT_UNSEEN_RADIUS", () => ref LootUnseenRadius),
        new GameConstants.FloatConstant("MUSIC_CROSS_FADE_DELAY", () => ref MusicCrossFadeDelay),
        new GameConstants.FloatConstant("JETTISONED_CARGO_VELOCITY", () => ref JettisonedCargoVelocity),
        new GameConstants.IdConstant("SND_CARGO_JETTISONED", () => ref CargoJettisonedSound),
        new GameConstants.FloatConstant("MUZZLE_CONE_ANGLE", () => ref MuzzleConeAngle),
        new GameConstants.IdConstant("FIRE_FAILED_SOUND", () => ref FireFailedSound),
        new GameConstants.FloatConstant("FIRE_FAILED_DELAY", () => ref FireFailedDelay),
        new GameConstants.FloatConstant("PLAYER_COLLISION_GROUP_HIT_PTS_SCALE", () => ref PlayerCollisionGroupHitPointsScale),
        new GameConstants.FloatConstant("PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE", () => ref PlayerAttachedEquipmentHitPointsScale),
        new GameConstants.IntConstant("MAX_PLAYER_AMMO", () => ref MaxPlayerAmmo),
    };

    internal static GameConstants.Constant[] s_engineEquipConsts =
    {
        new GameConstants.FloatConstant("CRUISING_SPEED", () => ref EngineConstants.CruisingSpeed),
        new GameConstants.FloatConstant("CRUISE_ACCEL_TIME", () => ref EngineConstants.CruiseAccelerationTime),
        new GameConstants.FloatConstant("CRUISE_DRAG", () => ref EngineConstants.CruiseDrag),
        new GameConstants.FloatConstant("CRUISE_DISRUPT_TIME", () => ref EngineConstants.CruiseDisruptTime),
        new GameConstants.FloatConstant("MAX_DELTA_FX_THROTTLE", () => ref EngineConstants.MaxDeltaFxThrottle),
        new GameConstants.FloatConstant("MAX_ENGINE_FX_THROTTLE", () => ref EngineConstants.MaxEngineFxThrottle),
        new GameConstants.FloatConstant("THROTTLE_STEADY_TIME", () => ref EngineConstants.ThrottleSteadyTime),
        new GameConstants.FloatConstant("THROTTLE_ATTEN_MOD_RANGE", () => ref EngineConstants.ThrottleAttenuationRange),
        new GameConstants.FloatConstant("DELTA_THROTTLE_ATTEN_MOD_CHANGING", () => ref EngineConstants.DeltaThrottleAttenuationChanging),
        new GameConstants.FloatConstant("DELTA_THROTTLE_ATTEN_MOD_STEADY", () => ref EngineConstants.DeltaThrottleAttenuationSteady),
        new GameConstants.FloatConstant("CRUISE_STEADY_TIME", () => ref EngineConstants.CruiseSteadyTime),
        new GameConstants.FloatConstant("DELTA_CRUISE_ATTEN_MOD_STEADY", () => ref EngineConstants.DeltaCruiseAttenuationSteady),
        new GameConstants.FloatConstant("CRUISE_ATTEN_MOD_RANGE", () => ref EngineConstants.CruiseAttenuationRange),
    };

    internal static GameConstants.Constant[] s_shieldEquipConsts =
    {
        new GameConstants.FloatConstant("HULL_DAMAGE_FACTOR", () => ref ShieldConstants.HullDamageFactor),
    };

    internal static GameConstants.Constant[] s_thrusterEquipConsts =
    {
        new GameConstants.IdConstant("INTERIOR_SOUND_NAME", () => ref ThrusterConstants.InteriorSoundName),
        new GameConstants.IdConstant("EXTERIOR_SOUND_NAME", () => ref ThrusterConstants.ExteriorSoundName),
        new GameConstants.FloatConstant("MAX_VOLUME_FORCE", () => ref ThrusterConstants.MaxVolumeForce),
        new GameConstants.FloatConstant("MIN_VOLUME_FORCE", () => ref ThrusterConstants.MinVolumeForce),
        new GameConstants.FloatConstant("INSIDE_CONE_ANGLE", () => ref ThrusterConstants.InsideConeAngle),
        new GameConstants.FloatConstant("OUTSIDE_CONE_ANGLE", () => ref ThrusterConstants.OutsideConeAngle),
        new GameConstants.FloatConstant("OUTSIDE_CONE_ATTENUATION", () => ref ThrusterConstants.OutsideConeAttenuation),
    };

    internal static GameConstants.Constant[] s_physysConsts =
    {
        new GameConstants.FloatConstant("PHYSICAL_SIM_RATE", () => ref PhysicsSystem.PhysicalSimulationRate),
        new GameConstants.IntConstant("MAX_SPAWNED_MINDIST_COUNT", () => ref PhysicsSystem.MaxSpawnedMinDistanceCount),
        new GameConstants.FloatConstant("ANOM_LIMITS_MAX_VELOCITY", () => ref PhysicsSystem.AnomalyLimitsMaxVelocity),
        new GameConstants.FloatConstant("ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI", () => ref PhysicsSystem.AnomalyLimitsMaxAngularVelocityPerPsi),
        new GameConstants.DoubleConstant("MATERIAL_FRICTION", () => ref PhysicsSystem.MaterialFriction),
        new GameConstants.DoubleConstant("MATERIAL_ELASTICITY", () => ref PhysicsSystem.MaterialElasticity),
        new GameConstants.DoubleConstant("MIN_TIME_BETWEEN_COLLISIONS", () => ref PhysicsSystem.MinTimeBetweenCollisions),
        new GameConstants.FloatConstant("RMGR_LOOK_AHEAD_TIME_WORLD", () => ref PhysicsSystem.RangeManagerLookAheadTimeWorld),
        new GameConstants.FloatConstant("RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD", () => ref PhysicsSystem.RangeManagerLookAheadMaxRadiusWorld),
        new GameConstants.FloatConstant("RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD", () => ref PhysicsSystem.RangeManagerLookAheadMinDistanceWorld),
        new GameConstants.FloatConstant("RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD", () => ref PhysicsSystem.RangeManagerLookAheadMaxDistanceWorld),
        new GameConstants.FloatConstant("RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD", () => ref PhysicsSystem.RangeManagerLookAheadMinSecondsWorld),
        new GameConstants.FloatConstant("RMGR_LOOK_AHEAD_TIME_INTRA", () => ref PhysicsSystem.RangeManagerLookAheadTimeIntra),
        new GameConstants.FloatConstant("RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA", () => ref PhysicsSystem.RangeManagerLookAheadMaxRadiusIntra),
        new GameConstants.FloatConstant("RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA", () => ref PhysicsSystem.RangeManagerLookAheadMinDistanceIntra),
        new GameConstants.FloatConstant("RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA", () => ref PhysicsSystem.RangeManagerLookAheadMaxDistanceIntra),
        new GameConstants.FloatConstant("RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA", () => ref PhysicsSystem.RangeManagerLookAheadMinSecondsIntra),
        new GameConstants.FloatConstant("DEFAULT_LINEAR_DAMPING", () => ref PhysicsSystem.DefaultLinearDamping),
        new GameConstants.VectorConstant("DEFAULT_ANGULAR_DAMPING", () => ref PhysicsSystem.DefaultAngularDamping),
        new GameConstants.FloatConstant("GOLEM_CHILD_MASS", () => ref PhysicsSystem.GolemChildMass),
        new GameConstants.FloatConstant("GOLEM_CHILD_LINEAR_DAMP", () => ref PhysicsSystem.GolemChildLinearDamping),
        new GameConstants.VectorConstant("GOLEM_CHILD_ANGULAR_DAMP", () => ref PhysicsSystem.GolemChildAngularDamping),
        new GameConstants.FloatConstant("GOLEM_MAX_DELTA_POSITION", () => ref PhysicsSystem.GolemMaxDeltaPosition),
        new GameConstants.FloatConstant("GOLEM_DELTA_ORIENTATION", () => ref PhysicsSystem.GolemDeltaOrientation),
        new GameConstants.VectorConstant("GOLEM_MAX_TRANSLATION_FORCE", () => ref PhysicsSystem.GolemMaxTranslationForce),
        new GameConstants.FloatConstant("GOLEM_MAX_TORQUE", () => ref PhysicsSystem.GolemMaxTorque),
        new GameConstants.FloatConstant("GOLEM_FORCE_FACTOR", () => ref PhysicsSystem.GolemForceFactor),
        new GameConstants.FloatConstant("GOLEM_DAMP_FACTOR", () => ref PhysicsSystem.GolemDampFactor),
        new GameConstants.FloatConstant("GOLEM_TORQUE_FACTOR", () => ref PhysicsSystem.GolemTorqueFactor),
        new GameConstants.FloatConstant("GOLEM_ANGULAR_DAMP_FACTOR", () => ref PhysicsSystem.GolemAngularDampFactor),
        new GameConstants.FloatConstant("RC_MAX_DELTA_POSITION", () => ref PhysicsSystem.RemoteControlMaxDeltaPosition),
        new GameConstants.FloatConstant("RC_MAX_DELTA_ORIENTATION", () => ref PhysicsSystem.RemoteControlMaxDeltaOrientation),
    };

    internal static GameConstants.Constant[] s_commConsts =
    {
        new GameConstants.FloatConstant("COMM_PLAYER_FAR_DIST", () => ref CommConstants.PlayerFarDistance),
        new GameConstants.FloatConstant("COMM_PLAYER_FAR_DIST_ATTEN", () => ref CommConstants.PlayerFarDistanceAttenuation),
        new GameConstants.FloatConstant("CHATTER_MAX_DIST", () => ref CommConstants.ChatterMaxDistance),
        new GameConstants.FloatConstant("CHATTER_MAX_DIST_ATTEN", () => ref CommConstants.ChatterMaxDistanceAttenuation),
        new GameConstants.FloatConstant("CHATTER_START_ATTEN", () => ref CommConstants.ChatterStartAttenuation),
        new GameConstants.IntConstant("COMM_CONFLICT_PRIORITY_CUTOFF", () => ref CommConstants.ConflictPriorityCutoff),
        new GameConstants.FloatConstant("WALLA_MAX_DIST", () => ref CommConstants.WallaMaxDistance),
        new GameConstants.FloatConstant("WALLA_MAX_DIST_ATTEN", () => ref CommConstants.WallaMaxDistanceAttenuation),
        new GameConstants.FloatConstant("WALLA_START_ATTEN", () => ref CommConstants.WallaStartAttenuation),
        new GameConstants.IntConstant("WALLA_PRIORITY_CUTOFF", () => ref CommConstants.WallaPriorityCutoff),
    };

    internal static void ReadBlock(IniFileReader ini, GameConstants.Constant[] table)
    {
        while (ini.ReadValue())
        {
            GameConstants.Constant? constant = null;
            foreach (GameConstants.Constant entry in table)
            {
                if (ini.IsValue(entry.Name))
                {
                    constant = entry;
                    break;
                }
            }
            if (constant == null)
            {
                if (table == GameConstants.s_constants && (ini.IsValue("TestValue") || ini.IsValue("TestString")))
                {
                    continue;
                }

                GameLog.Warning($"Unknown Constant definition: {ini.GetLine()}");
                continue;
            }

            constant.Read(ini);
        }
    }

    internal static void WriteBlockCensus(CensusWriter census, string block, GameConstants.Constant[] table)
    {
        using CensusScope scope = new CensusScope(census, block);
        foreach (GameConstants.Constant entry in table)
        {
            entry.Census(census);
        }
    }

    public static float JettisonedCargoVelocity = 10.0f;

    public static float LootOwnerSafeTime = 1.0f;

    public static float LootUnseenLifeTime = 60.0f;

    public static float LootUnseenRadius = 2500.0f;

    public static float PlayerAttachedEquipmentHitPointsScale = 1.0f;

    public static float PlayerCollisionGroupHitPointsScale = 1.0f;

    public static float CollisionDamageFactor = 0.25f;

    public static int MaxPlayerAmmo = 50;

    public static float MuzzleConeAngle = 90.0f;

    public static float FireFailedDelay = 1.0f;

    public static IdString FireFailedSound = new("fire_dry");

    public static IdString CargoJettisonedSound = new("cargo_jettison");

    public static float MusicCrossFadeDelay = 30.0f;

    public static IdString DeathCommFuse = new("death_comm");

    public static RoomId SpaceflightLocationId = new(NicknameId.Create("Spaceflight"));
}
