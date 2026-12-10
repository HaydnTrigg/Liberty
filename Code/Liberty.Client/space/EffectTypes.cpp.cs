
namespace Liberty.Client;
using static Liberty.Client.EffectTypes_cpp;

public partial class EffectList
{
    public void add(EffectInstance instance)
    {
        list.push_back(instance.Clone());
    }

    public bool remove(EffectInstance instance)
    {
        foreach (EffectInstance item in list)
        {
            if (item.effect == instance.effect && item.sound == instance.sound && item.light == instance.light)
            {
                item.release();
                instance.stop();
                return true;
            }
        }
        return false;
    }

    public void purge()
    {
        var it = list.begin();
        while (it != list.end())
        {
            if (!it.Value.alive())
            {
                it.Value.Delete();
                it = list.erase(it);
            }
            else
            {
                if (it.Value.effect != null)
                {
                    it.Value.effect.show();
                }
                ++it;
            }
        }
    }

    public void clear(uint type)
    {
        foreach (EffectInstance item in list)
        {
            if (type == 0 || (item.arch != null && (uint)item.arch.effect_type == type))
            {
                item.stop();
            }
        }
        foreach (EffectInstance item in list)
        {
            item.Delete();
        }
        list.clear();
    }

    public void transfer(int root, GameObject? target)
    {
        var it = list.begin();
        while (it != list.end())
        {
            var current = it++;
            EffectInstance instance = current.Value;

            int index = -1;
            if (instance.effect != null)
            {
                index = instance.effect.instance;
            }
            else if (instance.sound != null)
            {
                index = instance.sound.get_instance();
            }
            else if (instance.light != null)
            {
                index = instance.light.instance;
            }

            if (index != -1 && IsDescendant(root, index))
            {
                if (target == null)
                {
                    instance.stop();
                }
                else if (instance.alive())
                {
                    target.effects.add(instance);
                    if (instance.effect != null)
                    {
                        instance.effect.set_owner(target);
                    }
                }
                else
                {
                    instance.stop();
                }
                current.Value.Delete();
                list.erase(current);
            }
        }
    }
}

public static partial class Globals
{
    public static int EffectType_FromName(string? name)
    {
        int type;
        for (type = 0; type < EFT_NUMTYPES; type++)
        {
            if (string.CompareOrdinal(effectTypes[type].nickname, name) == 0)
            {
                break;
            }
        }
        return type;
    }

    public static EffectTypeInfo? EffectType_GetInfo(int type)
    {
        return effectTypes[type];
    }

    public static bool EffectType_IsEnabled(int type)
    {
        return EffectType_GetInfo(type).priority >= Effect_GetDetail();
    }

    public static bool EffectType_Read(INI_Reader ini)
    {
        EffectTypeInfo? info = null;
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                int type = EffectType_FromName(ini.get_value_string());
                if (type >= EFT_NUMTYPES)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/EffectTypes.cpp", 230,
                        "EffectTypes: unknown type");
                    ini.log_link("EffectTypes");
                }
                else
                {
                    info = EffectType_GetInfo(type);
                }
            }
            else if (info != null)
            {
                if (ini.is_value("priority"))
                {
                    info.priority = ini.get_value_float(0);
                }
                else if (ini.is_value("generic_priority"))
                {
                    info.generic_priority = ini.get_value_float(0);
                }
                else if (ini.is_value("lod_type"))
                {
                    for (int lod = EFT_LOD_TRAIL; lod < EFT_LOD_NUM_TYPES; lod++)
                    {
                        if (CRuntime.StrICmp(ini.get_value_string(), lodTypeNames[lod]) == 0)
                        {
                            info.lod_type = lod;
                            break;
                        }
                    }
                }
                else if (ini.is_value("radius"))
                {
                    float radius = ini.get_value_float(0);
                    if (radius < 0.0f)
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: effect type (%s) has negative radius",
                            "Lancer/space/EffectTypes.cpp", 264, info.nickname);
                        radius = 1.0f;
                    }
                    info.radius = radius;
                }
                else if (ini.is_value("visibility"))
                {
                    info.exist_offscreen = CRuntime.StrICmp(ini.get_value_string(), "EXIST_OFFSCREEN") == 0;
                }
                else if (ini.is_value("update"))
                {
                    info.update_offscreen = CRuntime.StrICmp(ini.get_value_string(), "UPDATE_OFFSCREEN") == 0;
                }
                else if (ini.is_value("run_time"))
                {
                    info.run_time = ini.get_value_float(0);
                }
                else if (ini.is_value("fps"))
                {
                    info.fps = ini.get_value_float(0);
                }
                else if (ini.is_value("pbubble"))
                {
                    info.pbubble[0] = ini.get_value_float(0);
                    info.pbubble[1] = ini.get_value_float(1);
                    if (info.pbubble[1] < info.pbubble[0])
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/EffectTypes.cpp", 292,
                            "pbubble ranges backwards");
                        ini.log_link("EffectTypes");
                    }
                }
                else
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: EffectType (%s) has unknown parameter (%s)",
                        "Lancer/space/EffectTypes.cpp", 298, info.nickname, ini.get_name());
                }
            }
        }
        return info != null;
    }

    public static void CensusEffectTypes(CensusWriter census)
    {
        census.section("client.effect_type");
        for (int type = 0; type < EFT_NUMTYPES; type++)
        {
            EffectTypeInfo info = effectTypes[type];
            using CensusScope scope = new(census, "effect_type[%d]", type);
            census.text("nickname", info.nickname);
            census.real("priority", info.priority);
            census.real("generic_priority", info.generic_priority);
            census.integer("lod_type", info.lod_type);
            census.real("radius", info.radius);
            census.flag("exist_offscreen", info.exist_offscreen);
            census.flag("update_offscreen", info.update_offscreen);
            census.real("run_time", info.run_time);
            census.real("fps", info.fps);
            census.real("pbubble[0]", info.pbubble[0]);
            census.real("pbubble[1]", info.pbubble[1]);
        }
        using CensusScope scope2 = new(census, "effect_type");
        census.integer("count", EFT_NUMTYPES);
    }
}

internal static partial class EffectTypes_cpp
{
    internal static EffectTypeInfo[] effectTypes = new EffectTypeInfo[]
    {
        new() { nickname = "EFT_NONE", priority = 0.0f, generic_priority = 0.0f, lod_type = EFT_LOD_NONE, radius = 10.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_EXPLOSION_SMALL", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_SMALL, radius = 10.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_EXPLOSION_MEDIUM", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_MEDIUM, radius = 50.0f, exist_offscreen = true, update_offscreen = true, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_EXPLOSION_LARGE", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_LARGE, radius = 100.0f, exist_offscreen = true, update_offscreen = true, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_EXPLOSION_DEBRIS", priority = 0.0f, generic_priority = 0.0f, lod_type = EFT_LOD_SMALL, radius = 10.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_EXPLOSION_SHIP", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_MEDIUM, radius = 50.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_EXPLOSION_MISSILE", priority = 0.0f, generic_priority = 0.0f, lod_type = EFT_LOD_SMALL_DISTANT, radius = 7.5f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_EXPLOSION_MINE", priority = 0.0f, generic_priority = 0.0f, lod_type = EFT_LOD_SMALL_DISTANT, radius = 7.5f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_MUZZLE_FLASH", priority = 0.0f, generic_priority = 0.0f, lod_type = EFT_LOD_SMALL_DISTANT, radius = 5.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_MUZZLE_LARGE_FLASH", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_SMALL_DISTANT, radius = 7.5f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_MISSILE_DRIVE", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_WEAPON, radius = 100.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_WEAPON_PROJ", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_WEAPON, radius = 15.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_WEAPON_LARGE_PROJ", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_LARGE, radius = 50.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_WEAPON_IMPACT", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_SMALL_DISTANT, radius = 7.5f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_WEAPON_LARGE_IMPACT", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_MEDIUM, radius = 20.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_WEAPON_COUNTER_MEASURE", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_SMALL_DISTANT, radius = 7.5f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_WEAPON_MINE", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_MEDIUM, radius = 20.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_DAMAGE_HULL", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_SMALL_DISTANT, radius = 7.5f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_DAMAGE_LARGE_SHIELD", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_LARGE, radius = 100.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_DAMAGE_SHIELD", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_SMALL, radius = 5.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_DAMAGE_CRUISE", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_SMALL_DISTANT, radius = 7.5f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_DAMAGE_SMOKE", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_MEDIUM, radius = 20.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_DAMAGE_LARGE_SMOKE", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_LARGE, radius = 20.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_DEBRIS_TRAIL", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_SMALL, radius = 5.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_ENGINE_CONTRAIL", priority = 0.0f, generic_priority = 0.0f, lod_type = EFT_LOD_SMALL, radius = 5.0f, exist_offscreen = true, update_offscreen = true, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_ENGINE_TRAIL", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_TRAIL, radius = 100.0f, exist_offscreen = true, update_offscreen = true, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_ENGINE_LARGE_TRAIL", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_TRAIL, radius = 100.0f, exist_offscreen = true, update_offscreen = true, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 500.0f, 2000.0f } },
        new() { nickname = "EFT_ENGINE_FIRE", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_SMALL_DISTANT, radius = 7.5f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_ENGINE_LARGE_FIRE", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_SMALL_DISTANT, radius = 25.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 250.0f, 1000.0f } },
        new() { nickname = "EFT_ENGINE_THRUSTER", priority = 0.0f, generic_priority = 0.0f, lod_type = EFT_LOD_SMALL_DISTANT, radius = 7.5f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_EQUIP_CLOAK", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_SMALL, radius = 5.0f, exist_offscreen = false, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_EQUIP_LARGE_CLOAK", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_MEDIUM, radius = 100.0f, exist_offscreen = false, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 500.0f, 1500.0f } },
        new() { nickname = "EFT_EQUIP_ATTACHED", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_LARGE, radius = 100.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_EQUIP_ATTACHED_LARGE", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_LARGE, radius = 500.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 1000.0f, 5000.0f } },
        new() { nickname = "EFT_EQUIP_ATTACHED_INSANELY_LARGE", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_LARGE, radius = 500.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 1000.0f, 5000.0f } },
        new() { nickname = "EFT_MISC_DUST", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_NONE, radius = 500.0f, exist_offscreen = true, update_offscreen = true, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_MOTION_DUST", priority = 1.0f, generic_priority = 1.0f, lod_type = EFT_LOD_NONE, radius = 500.0f, exist_offscreen = true, update_offscreen = true, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_JUMP_EFFECTS", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_NONE, radius = 0.0f, exist_offscreen = true, update_offscreen = true, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_JUMP_GATE_EFFECTS", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_NONE, radius = 0.0f, exist_offscreen = true, update_offscreen = true, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 1000.0f, 2500.0f } },
        new() { nickname = "EFT_LANE_ACTIVE", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_NONE, radius = 50.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_LANE_TUBE", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_NONE, radius = 50.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_LANE_SHIP", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_MEDIUM, radius = 50.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_LANE_SHIP_TRAVEL", priority = 0.5f, generic_priority = 0.5f, lod_type = EFT_LOD_MEDIUM, radius = 50.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_CUSTOM_EFFECTS", priority = 0.0f, generic_priority = 0.0f, lod_type = EFT_LOD_LARGE, radius = -1.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_CODE_PROJ_EFFECT", priority = 1.0f, generic_priority = 0.5f, lod_type = EFT_LOD_WEAPON, radius = 15.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_TRACTORBEAM", priority = 1.0f, generic_priority = 1.0f, lod_type = EFT_LOD_NONE, radius = -1.0f, exist_offscreen = true, update_offscreen = true, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_FLASHLIGHT", priority = 1.0f, generic_priority = 1.0f, lod_type = EFT_LOD_NONE, radius = -1.0f, exist_offscreen = true, update_offscreen = false, run_time = -1.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
        new() { nickname = "EFT_NUMTYPES", priority = 0.0f, generic_priority = 0.0f, lod_type = EFT_LOD_NONE, radius = 10.0f, exist_offscreen = false, update_offscreen = false, run_time = 15.0f, fps = 5.0f, pbubble = new float[] { 100.0f, 500.0f } },
    };
    internal static string?[] lodTypeNames = new string?[] { "EFT_LOD_NONE", "EFT_LOD_TRAIL", "EFT_LOD_WEAPON", "EFT_LOD_SMALL", "EFT_LOD_MEDIUM", "EFT_LOD_LARGE", "EFT_LOD_SMALL_DISTANT", "EFT_LOD_NUM_TYPES" };
}
