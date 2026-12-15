using System;

namespace Liberty.Client.Flight;

public static class EffectTypes
{
    public static EffectType FromName(string? name)
    {
        EffectType type;
        for (type = EffectType.None; type < EffectType.Unknown; type++)
        {
            if (string.CompareOrdinal(s_types[(int)type].Nickname, name) == 0)
            {
                break;
            }
        }
        return type;
    }

    public static EffectTypeInfo? Get(EffectType type)
    {
        return s_types[(int)type];
    }

    public static EffectTypeInfo Require(EffectType type) =>
        Get(type) ?? throw new InvalidOperationException("The effect type has no settings.");

    public static bool IsEnabled(EffectType type)
    {
        return Require(type).Priority >= EffectSystem.GetMinimumPriority();
    }

    public static void Read(IniFileReader ini)
    {
        EffectTypeInfo? effectType = null;
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                EffectType type = FromName(ini.GetValueString());
                if (type == EffectType.Unknown)
                {
                    GameLog.Warning("EffectTypes: unknown type");
                }
                else
                {
                    effectType = Get(type);
                }
            }
            else if (effectType != null)
            {
                if (ini.IsValue("priority"))
                {
                    effectType.Priority = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("generic_priority"))
                {
                    effectType.GenericPriority = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("lod_type"))
                {
                    for (EffectLodType lod = EffectLodType.Trail; lod <= EffectLodType.SmallDistant; lod++)
                    {
                        if (string.Equals(ini.GetValueString(), s_lodTypeNames[(int)lod], StringComparison.OrdinalIgnoreCase))
                        {
                            effectType.LodType = lod;
                            break;
                        }
                    }
                }
                else if (ini.IsValue("radius"))
                {
                    float radius = ini.GetValueFloat(0);
                    if (radius < 0.0f)
                    {
                        GameLog.Error($"effect type ({effectType.Nickname}) has negative radius");
                        radius = 1.0f;
                    }
                    effectType.Radius = radius;
                }
                else if (ini.IsValue("visibility"))
                {
                    effectType.ExistOffscreen = string.Equals(ini.GetValueString(), "EXIST_OFFSCREEN", StringComparison.OrdinalIgnoreCase);
                }
                else if (ini.IsValue("update"))
                {
                    effectType.UpdateOffscreen = string.Equals(ini.GetValueString(), "UPDATE_OFFSCREEN", StringComparison.OrdinalIgnoreCase);
                }
                else if (ini.IsValue("run_time"))
                {
                    effectType.RunTime = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("fps"))
                {
                }
                else if (ini.IsValue("pbubble"))
                {
                    effectType.DrawDistanceRange[0] = ini.GetValueFloat(0);
                    effectType.DrawDistanceRange[1] = ini.GetValueFloat(1);
                    if (effectType.DrawDistanceRange[1] < effectType.DrawDistanceRange[0])
                    {
                        GameLog.Warning("pbubble ranges backwards");
                    }
                }
                else
                {
                    GameLog.Error($"EffectType ({effectType.Nickname}) has unknown parameter ({ini.GetName()})");
                }
            }
        }
    }

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.effect_type");
        for (int type = 0; type < (int)EffectType.Unknown; type++)
        {
            EffectTypeInfo effectType = s_types[type];
            using CensusScope scope = new(census, $"effect_type[{type}]");
            census.Text("nickname", effectType.Nickname);
            census.Real("priority", effectType.Priority);
            census.Real("generic_priority", effectType.GenericPriority);
            census.Integer("lod_type", (int)effectType.LodType);
            census.Real("radius", effectType.Radius);
            census.Flag("exist_offscreen", effectType.ExistOffscreen);
            census.Flag("update_offscreen", effectType.UpdateOffscreen);
            census.Real("run_time", effectType.RunTime);
            census.Real("pbubble[0]", effectType.DrawDistanceRange[0]);
            census.Real("pbubble[1]", effectType.DrawDistanceRange[1]);
        }
        using CensusScope countScope = new(census, "effect_type");
        census.Integer("count", (int)EffectType.Unknown);
    }

    internal static EffectTypeInfo[] s_types = new EffectTypeInfo[]
    {
        new() { Nickname = "EFT_NONE", Priority = 0.0f, GenericPriority = 0.0f, LodType = EffectLodType.None, Radius = 10.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_EXPLOSION_SMALL", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Small, Radius = 10.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_EXPLOSION_MEDIUM", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Medium, Radius = 50.0f, ExistOffscreen = true, UpdateOffscreen = true, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_EXPLOSION_LARGE", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Large, Radius = 100.0f, ExistOffscreen = true, UpdateOffscreen = true, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_EXPLOSION_DEBRIS", Priority = 0.0f, GenericPriority = 0.0f, LodType = EffectLodType.Small, Radius = 10.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_EXPLOSION_SHIP", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Medium, Radius = 50.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_EXPLOSION_MISSILE", Priority = 0.0f, GenericPriority = 0.0f, LodType = EffectLodType.SmallDistant, Radius = 7.5f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_EXPLOSION_MINE", Priority = 0.0f, GenericPriority = 0.0f, LodType = EffectLodType.SmallDistant, Radius = 7.5f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_MUZZLE_FLASH", Priority = 0.0f, GenericPriority = 0.0f, LodType = EffectLodType.SmallDistant, Radius = 5.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_MUZZLE_LARGE_FLASH", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.SmallDistant, Radius = 7.5f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_MISSILE_DRIVE", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.Weapon, Radius = 100.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_WEAPON_PROJ", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Weapon, Radius = 15.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_WEAPON_LARGE_PROJ", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Large, Radius = 50.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_WEAPON_IMPACT", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.SmallDistant, Radius = 7.5f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_WEAPON_LARGE_IMPACT", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Medium, Radius = 20.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_WEAPON_COUNTER_MEASURE", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.SmallDistant, Radius = 7.5f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_WEAPON_MINE", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Medium, Radius = 20.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_DAMAGE_HULL", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.SmallDistant, Radius = 7.5f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_DAMAGE_LARGE_SHIELD", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Large, Radius = 100.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_DAMAGE_SHIELD", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.Small, Radius = 5.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_DAMAGE_CRUISE", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.SmallDistant, Radius = 7.5f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_DAMAGE_SMOKE", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.Medium, Radius = 20.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_DAMAGE_LARGE_SMOKE", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.Large, Radius = 20.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_DEBRIS_TRAIL", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.Small, Radius = 5.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_ENGINE_CONTRAIL", Priority = 0.0f, GenericPriority = 0.0f, LodType = EffectLodType.Small, Radius = 5.0f, ExistOffscreen = true, UpdateOffscreen = true, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_ENGINE_TRAIL", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Trail, Radius = 100.0f, ExistOffscreen = true, UpdateOffscreen = true, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_ENGINE_LARGE_TRAIL", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Trail, Radius = 100.0f, ExistOffscreen = true, UpdateOffscreen = true, RunTime = -1.0f, DrawDistanceRange = new float[] { 500.0f, 2000.0f } },
        new() { Nickname = "EFT_ENGINE_FIRE", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.SmallDistant, Radius = 7.5f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_ENGINE_LARGE_FIRE", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.SmallDistant, Radius = 25.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 250.0f, 1000.0f } },
        new() { Nickname = "EFT_ENGINE_THRUSTER", Priority = 0.0f, GenericPriority = 0.0f, LodType = EffectLodType.SmallDistant, Radius = 7.5f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_EQUIP_CLOAK", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Small, Radius = 5.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_EQUIP_LARGE_CLOAK", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Medium, Radius = 100.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 500.0f, 1500.0f } },
        new() { Nickname = "EFT_EQUIP_ATTACHED", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Large, Radius = 100.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_EQUIP_ATTACHED_LARGE", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Large, Radius = 500.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 1000.0f, 5000.0f } },
        new() { Nickname = "EFT_EQUIP_ATTACHED_INSANELY_LARGE", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Large, Radius = 500.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 1000.0f, 5000.0f } },
        new() { Nickname = "EFT_MISC_DUST", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.None, Radius = 500.0f, ExistOffscreen = true, UpdateOffscreen = true, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_MOTION_DUST", Priority = 1.0f, GenericPriority = 1.0f, LodType = EffectLodType.None, Radius = 500.0f, ExistOffscreen = true, UpdateOffscreen = true, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_JUMP_EFFECTS", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.None, Radius = 0.0f, ExistOffscreen = true, UpdateOffscreen = true, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_JUMP_GATE_EFFECTS", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.None, Radius = 0.0f, ExistOffscreen = true, UpdateOffscreen = true, RunTime = -1.0f, DrawDistanceRange = new float[] { 1000.0f, 2500.0f } },
        new() { Nickname = "EFT_LANE_ACTIVE", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.None, Radius = 50.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_LANE_TUBE", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.None, Radius = 50.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_LANE_SHIP", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.Medium, Radius = 50.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_LANE_SHIP_TRAVEL", Priority = 0.5f, GenericPriority = 0.5f, LodType = EffectLodType.Medium, Radius = 50.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_CUSTOM_EFFECTS", Priority = 0.0f, GenericPriority = 0.0f, LodType = EffectLodType.Large, Radius = -1.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_CODE_PROJ_EFFECT", Priority = 1.0f, GenericPriority = 0.5f, LodType = EffectLodType.Weapon, Radius = 15.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_TRACTORBEAM", Priority = 1.0f, GenericPriority = 1.0f, LodType = EffectLodType.None, Radius = -1.0f, ExistOffscreen = true, UpdateOffscreen = true, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_FLASHLIGHT", Priority = 1.0f, GenericPriority = 1.0f, LodType = EffectLodType.None, Radius = -1.0f, ExistOffscreen = true, UpdateOffscreen = false, RunTime = -1.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
        new() { Nickname = "EFT_NUMTYPES", Priority = 0.0f, GenericPriority = 0.0f, LodType = EffectLodType.None, Radius = 10.0f, ExistOffscreen = false, UpdateOffscreen = false, RunTime = 15.0f, DrawDistanceRange = new float[] { 100.0f, 500.0f } },
    };
    internal static string?[] s_lodTypeNames = new string?[] { "EFT_LOD_NONE", "EFT_LOD_TRAIL", "EFT_LOD_WEAPON", "EFT_LOD_SMALL", "EFT_LOD_MEDIUM", "EFT_LOD_LARGE", "EFT_LOD_SMALL_DISTANT", "EFT_LOD_NUM_TYPES" };
}
