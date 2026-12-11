
using System.Collections.Generic;
namespace Liberty.Client;
using static System.FormattableString;
using static Liberty.Client.EffectArch_cpp;

public partial class EffectArch
{
    public EffectArch()
    {
        effect_type = 0;
        vis_effect = null;
        vis_generic = null;
        vis_beam = null;
        snd_effect = null;
        lgt_effect.range_scale = 1.0f;
        lgt_effect.time_scale = 1.0f;
        lgt_radius = 0.0f;
        looping = false;
        refs = 0;
        lgt_color_value = 0xFFFFFFFF;
    }

    protected virtual void Destruct()
    {
        int count = refs;
        if (count > 0)
        {
            GameLog.Warning($"Lancer/cmn/EffectArch.cpp(38) : *** WARNING: Destroying effect archetype ({nickname.get_string()}) with {count} dangling references. See SSTEVENS");
            for (int i = 0; i < count; i++)
            {
                Release();
            }
        }
    }

    public void Delete() => Destruct();

    public void read(INI_Reader ini)
    {
        if (ini.is_value("nickname"))
        {
            nickname = new ID_String(ini.get_value_string());
        }
        else if (ini.is_value("effect_type"))
        {
            effect_type = EffectType_FromName(ini.get_value_string());
            if (effect_type == EFT_NUMTYPES)
            {
                GameLog.Error("Lancer/cmn/EffectArch.cpp(58) : ERROR:General:unknown effect type");
            }
            else
            {
                EffectTypeInfo? info = EffectType_GetInfo(effect_type);
                if (info != null)
                {
                    looping = info.run_time < 0.0f;
                }
                else
                {
                    GameLog.Error($"Lancer/cmn/EffectArch.cpp(69) : *** ERROR: EffectTypeInfo missing for EffectType ({effect_type})");
                }
            }
        }
        else if (ini.is_value("vis_effect"))
        {
            CacheString name = new(ini.get_value_string());
            vis_effect = VisEffectArch_Find(name);
        }
        else if (ini.is_value("vis_generic"))
        {
            CacheString name = new(ini.get_value_string());
            vis_generic = VisEffectArch_Find(name);
        }
        else if (ini.is_value("vis_beam"))
        {
            CacheString name = new(ini.get_value_string());
            vis_beam = VisBeamArch_Find(name);
        }
        else if (ini.is_value("snd_effect"))
        {
            ID_String name = new(ini.get_value_string());
            snd_effect = SoundArch_Find(name);
        }
        else if (ini.is_value("lgt_effect"))
        {
            lgt_effect.name = ini.get_value_string();
        }
        else if (ini.is_value("lgt_range_scale"))
        {
            lgt_effect.range_scale = ini.get_value_float(0);
        }
        else if (ini.is_value("lgt_time_scale"))
        {
            lgt_effect.time_scale = ini.get_value_float(0);
        }
        else if (ini.is_value("lgt_radius"))
        {
            lgt_radius = ini.get_value_float(0);
        }
        else if (ini.is_value("lgt_color"))
        {
            lgt_color.r = (byte)FloatToInt(ini.get_value_float(0));
            lgt_color.g = (byte)FloatToInt(ini.get_value_float(1));
            lgt_color.b = (byte)FloatToInt(ini.get_value_float(2));
        }
    }

    public void redefine(EffectArch other)
    {
        if (other.vis_effect != vis_effect)
        {
            GameLog.Warning($"Lancer/cmn/EffectArch.cpp(146) : *** WARNING: {nickname.get_string()}: 'vis_effect' changed to {(other.vis_effect != null ? other.vis_effect.alchemy.value : "NULL")}");
            vis_effect = other.vis_effect;
        }

        if (other.snd_effect != snd_effect)
        {
            GameLog.Warning($"Lancer/cmn/EffectArch.cpp(154) : *** WARNING: {nickname.get_string()}: 'snd_effect' changed to {(other.snd_effect != null ? other.snd_effect.get_file() : "NULL")}");
            snd_effect = other.snd_effect;
        }

        if (!(other.lgt_effect.name == lgt_effect.name))
        {
            GameLog.Warning($"Lancer/cmn/EffectArch.cpp(163) : *** WARNING: {lgt_effect.name}: 'lgt_effect.name' changed to {other.lgt_effect.name}.");
            lgt_effect.name = other.lgt_effect.name;
        }
        if (other.lgt_effect.range_scale != lgt_effect.range_scale)
        {
            GameLog.Warning(Invariant($"Lancer/cmn/EffectArch.cpp(169) : *** WARNING: {lgt_effect.range_scale:F2}: 'lgt_effect.range_scale' changed to {other.lgt_effect.range_scale:F2}."));
            lgt_effect.range_scale = other.lgt_effect.range_scale;
        }
        if (other.lgt_effect.time_scale != lgt_effect.time_scale)
        {
            GameLog.Warning(Invariant($"Lancer/cmn/EffectArch.cpp(175) : *** WARNING: {lgt_effect.time_scale:F2}: 'lgt_effect.time_scale' changed to {other.lgt_effect.time_scale:F2}."));
            lgt_effect.time_scale = other.lgt_effect.time_scale;
        }
        if (other.lgt_color_value != lgt_color_value)
        {
            GameLog.Warning($"Lancer/cmn/EffectArch.cpp(181) : *** WARNING: {lgt_color_value:x}: 'lgt_color_value' changed to {other.lgt_color_value:x}.");
            lgt_color_value = other.lgt_color_value;
        }
        if (other.lgt_radius != lgt_radius)
        {
            GameLog.Warning(Invariant($"Lancer/cmn/EffectArch.cpp(187) : *** WARNING: {lgt_radius,2:F0}: 'lgt_radius' changed to {other.lgt_radius,2:F0}."));
            lgt_radius = other.lgt_radius;
        }
        if (other.looping != looping)
        {
            GameLog.Warning($"Lancer/cmn/EffectArch.cpp(193) : *** WARNING: {(looping ? 1 : 0):x}: 'flags' changed to {(other.looping ? 1 : 0):x}.");
            looping = other.looping;
        }
    }

    public void AddRef()
    {
        if (vis_effect != null)
        {
            vis_effect.AddRef();
        }
        if (snd_effect != null)
        {
            snd_effect.AddRef();
        }
        ++refs;
    }

    public void Release()
    {
        if (vis_effect != null)
        {
            vis_effect.Release();
        }
        if (snd_effect != null)
        {
            snd_effect.Release();
        }
        --refs;
    }
}

public static partial class Globals
{
    public static void EffectArch_Load(string? file, bool redefine)
    {
        INI_Reader ini = new();
        if (ini.open(file))
        {
            while (ini.read_header())
            {
                if (ini.is_header("Effect"))
                {
                    EffectArch arch = new();
                    while (ini.read_value())
                    {
                        arch.read(ini);
                    }

                    if (!effects.TryAdd(arch.nickname.id, arch))
                    {
                        if (redefine)
                        {
                            effects[arch.nickname.id]!.redefine(arch);
                        }
                        else
                        {
                            GameLog.Warning($"Lancer/cmn/EffectArch.cpp(251) : *** WARNING: [Effect] nickname = {arch.nickname.get_string()} value is not unique. Aborted second version.");
                        }
                        arch.Delete();
                    }
                }
                else if (ini.is_header("EffectLOD"))
                {
                    VisEffectArch_ReadLod(ini);
                }
                else if (ini.is_header("EffectType"))
                {
                    EffectType_Read(ini);
                }
                else if (ini.is_header("VisEffect"))
                {
                    VisEffectArch_Read(ini);
                }
                else if (ini.is_header("BeamSpear") || ini.is_header("BeamBolt"))
                {
                    VisBeamArch_Read(ini);
                }
            }
        }

    }

    public static void EffectArch_Shutdown()
    {
        foreach (EffectArch? arch in effects.Values)
        {
            arch.Delete();
        }
        effects.Clear();

        VisEffectArch_Shutdown();
    }

    public static EffectArch? EffectArch_Find(uint id)
    {
        return effects.GetValueOrDefault(id);
    }

    public static void CensusEffects(CensusWriter census)
    {
        census.section("client.effect");
        foreach ((uint id, EffectArch? arch) in effects)
        {
            using CensusScope scope = new(census, $"effect 0x{id:x8}");
            census.text("nickname", arch.nickname.get_string());
            census.integer("effect_type", arch.effect_type);
            census.text("vis_effect", arch.vis_effect != null ? arch.vis_effect.nickname.value : null);
            census.text("vis_generic", arch.vis_generic != null ? arch.vis_generic.nickname.value : null);
            census.text("vis_beam", arch.vis_beam != null ? arch.vis_beam.nickname.value : null);
            census.hex("snd_effect", arch.snd_effect != null ? arch.snd_effect.nickname.id : 0);
            census.text("lgt_effect", arch.lgt_effect.name);
            census.real("lgt_range_scale", arch.lgt_effect.range_scale);
            census.real("lgt_time_scale", arch.lgt_effect.time_scale);
            census.real("lgt_radius", arch.lgt_radius);
            census.hex("lgt_color", arch.lgt_color_value);
            census.hex("flags", arch.looping ? 1u : 0u);
        }
        using CensusScope scope2 = new(census, "effect");
        census.integer("count", effects.Count);
    }
}

internal static partial class EffectArch_cpp
{
    internal static SortedDictionary<uint, EffectArch?> effects = [];
}
