
namespace Liberty.Client;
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
        flags = 0;
        refs = 0;
        lgt_color_value = 0xFFFFFFFF;
    }

    protected virtual void Destruct()
    {
        int count = refs;
        if (count > 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Destroying effect archetype (%s) with %d dangling references. See SSTEVENS",
                "Lancer/cmn/EffectArch.cpp", 38, nickname.get_string(), count);
            for (int i = 0; i < count; i++)
            {
                Release();
            }
        }
    }

    public void Delete() => Destruct();

    public bool read(INI_Reader ini)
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
                ini.log_link("");
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/cmn/EffectArch.cpp", 58, "unknown effect type");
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
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: EffectTypeInfo missing for EffectType (%d)", "Lancer/cmn/EffectArch.cpp", 69, effect_type);
                }
            }
        }
        else if (ini.is_value("vis_effect"))
        {
            CacheString name = new(ini.get_value_string());
            vis_effect = VisEffectArch_Find(name);
            if (vis_effect != null)
            {
                vis_effect_name = vis_effect.nickname;
            }
            else
            {
                ini.log_link(CFormat.Sprintf("[Effect] %s couldn't find [VisEffect] %s.", nickname.get_string(), name.value));
            }
        }
        else if (ini.is_value("vis_generic"))
        {
            CacheString name = new(ini.get_value_string());
            vis_generic = VisEffectArch_Find(name);
            if (vis_generic == null)
            {
                ini.log_link(CFormat.Sprintf("[Effect] %s couldn't find [VisEffect] %s.", nickname.get_string(), name.value));
            }
        }
        else if (ini.is_value("vis_beam"))
        {
            CacheString name = new(ini.get_value_string());
            vis_beam = VisBeamArch_Find(name);
            if (vis_beam == null)
            {
                ini.log_link(CFormat.Sprintf("[Effect] %s couldn't find [VisBeam] %s.", nickname.get_string(), name.value));
            }
        }
        else if (ini.is_value("snd_effect"))
        {
            ID_String name = new(ini.get_value_string());
            snd_effect = SoundArch_Find(name);
            if (snd_effect == null)
            {
                ini.log_link(CFormat.Sprintf("[Effect] %s couldn't find [Sound] %s.", nickname.get_string(), name.get_string()));
            }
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
        else
        {
            return false;
        }
        return true;
    }

    public void redefine(EffectArch other)
    {
        if (other.vis_effect != vis_effect)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s: 'vis_effect' changed to %s", "Lancer/cmn/EffectArch.cpp", 146, nickname.get_string(),
                other.vis_effect != null ? other.vis_effect.alchemy.value : "NULL");
            vis_effect = other.vis_effect;
            vis_effect_name = other.vis_effect_name;
        }

        if (other.snd_effect != snd_effect)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s: 'snd_effect' changed to %s", "Lancer/cmn/EffectArch.cpp", 154, nickname.get_string(),
                other.snd_effect != null ? other.snd_effect.get_file() : "NULL");
            snd_effect = other.snd_effect;
        }

        if (!(other.lgt_effect.name == lgt_effect.name))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s: 'lgt_effect.name' changed to %s.", "Lancer/cmn/EffectArch.cpp", 163,
                lgt_effect.name, other.lgt_effect.name);
            lgt_effect.name = other.lgt_effect.name;
        }
        if (other.lgt_effect.range_scale != lgt_effect.range_scale)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %.2f: 'lgt_effect.range_scale' changed to %.2f.", "Lancer/cmn/EffectArch.cpp", 169,
                lgt_effect.range_scale, other.lgt_effect.range_scale);
            lgt_effect.range_scale = other.lgt_effect.range_scale;
        }
        if (other.lgt_effect.time_scale != lgt_effect.time_scale)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %.2f: 'lgt_effect.time_scale' changed to %.2f.", "Lancer/cmn/EffectArch.cpp", 175,
                lgt_effect.time_scale, other.lgt_effect.time_scale);
            lgt_effect.time_scale = other.lgt_effect.time_scale;
        }
        if (other.lgt_color_value != lgt_color_value)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %x: 'lgt_color_value' changed to %x.", "Lancer/cmn/EffectArch.cpp", 181,
                lgt_color_value, other.lgt_color_value);
            lgt_color_value = other.lgt_color_value;
        }
        if (other.lgt_radius != lgt_radius)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %2.f: 'lgt_radius' changed to %2.f.", "Lancer/cmn/EffectArch.cpp", 187,
                lgt_radius, other.lgt_radius);
            lgt_radius = other.lgt_radius;
        }
        if (other.flags != flags)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %x: 'flags' changed to %x.", "Lancer/cmn/EffectArch.cpp", 193, flags, other.flags);
            flags = other.flags;
        }
    }

    public int AddRef(bool arg0)
    {
        if (vis_effect != null)
        {
            vis_effect.AddRef();
        }
        if (snd_effect != null)
        {
            snd_effect.AddRef();
        }
        return ++refs;
    }

    public int Release()
    {
        if (vis_effect != null)
        {
            vis_effect.Release();
        }
        if (snd_effect != null)
        {
            snd_effect.Release();
        }
        return --refs;
    }
}

public static partial class Globals
{
    public static int EffectArch_Load(string? file, bool redefine)
    {
        int count = effects.size();

        using INI_Reader ini = new();
        if (ini.open(file, false))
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

                    StdPair<StdMap<uint, EffectArch?>.Iterator, bool> result = effects.emplace(arch.nickname.id, arch);
                    StdMap<uint, EffectArch?>.Iterator it = result.first;
                    bool inserted = result.second;
                    if (!inserted)
                    {
                        if (redefine)
                        {
                            it.Value.second.redefine(arch);
                        }
                        else
                        {
                            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: [Effect] nickname = %s value is not unique. Aborted second version.",
                                "Lancer/cmn/EffectArch.cpp", 251, arch.nickname.get_string());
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

        return effects.size() - count;
    }

    public static void EffectArch_Shutdown()
    {
        foreach (ref StdPair<uint, EffectArch?> e in effects)
        {
            EffectArch? arch = e.second;
            arch.Delete();
        }
        effects.clear();

        VisEffectArch_Shutdown();
    }

    public static EffectArch? EffectArch_Find(uint id)
    {
        StdMap<uint, EffectArch?>.Iterator it = effects.find(id);
        return it != effects.end() ? it.Value.second : null;
    }

    public static void CensusEffects(CensusWriter census)
    {
        census.section("client.effect");
        foreach (ref StdPair<uint, EffectArch?> e in effects)
        {
            uint id = e.first;
            EffectArch? arch = e.second;
            using CensusScope scope = new(census, "effect 0x%08x", id);
            census.text("nickname", arch.nickname.get_string());
            census.integer("effect_type", arch.effect_type);
            census.text("vis_effect", arch.vis_effect != null ? arch.vis_effect.nickname.value : null);
            census.text("vis_effect_name", arch.vis_effect_name.value);
            census.text("vis_generic", arch.vis_generic != null ? arch.vis_generic.nickname.value : null);
            census.text("vis_beam", arch.vis_beam != null ? arch.vis_beam.nickname.value : null);
            census.hex("snd_effect", arch.snd_effect != null ? arch.snd_effect.nickname.id : 0);
            census.text("lgt_effect", arch.lgt_effect.name);
            census.real("lgt_range_scale", arch.lgt_effect.range_scale);
            census.real("lgt_time_scale", arch.lgt_effect.time_scale);
            census.real("lgt_radius", arch.lgt_radius);
            census.hex("lgt_color", arch.lgt_color_value);
            census.hex("flags", arch.flags);
        }
        using CensusScope scope2 = new(census, "effect");
        census.integer("count", effects.size());
    }
}

internal static partial class EffectArch_cpp
{
    internal static StdMap<uint, EffectArch?> effects = new();
}
