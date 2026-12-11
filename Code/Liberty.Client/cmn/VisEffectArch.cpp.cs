
using System.Collections.Generic;
using System;
namespace Liberty.Client;
using static Liberty.Client.VisEffectArch_cpp;

public partial class VisEffectArch
{
    public void read(INI_Reader ini)
    {
        if (ini.is_value("effect_crc"))
        {
            effect_crc = ini.get_value_int(0);
        }
        else if (ini.is_value("alchemy"))
        {
            alchemy = new UniqueCacheString(ini.get_value_string());
        }
        else if (ini.is_value("textures"))
        {
            textures.Add(new UniqueCacheString(ini.get_value_string()));
        }
    }

    public void AddRef()
    {

        if (references <= 0)
        {
            if (materials.Count != textures.Count)
            {
                release_textures();
                load_textures();
            }

            if (alchemy.value.Length != 0)
            {
                library = ALELib.Load(alchemy);
            }
            else
            {
                GameLog.Error("Lancer/cmn/VisEffectArch.cpp(214) : *** ERROR: [VisEffect]: Missing ale file name!");
            }
        }

        references++;
    }

    public void Release()
    {
        if (--references == 0)
        {
            unload();
        }
    }

    public void load_textures()
    {
        for (int i = 0; i < textures.Count;)
        {
            MaterialLibEntry? lib = MaterialLib_Load(textures[i], true, -1);
            if (lib != null)
            {
                materials.Add(lib);
                i++;
            }
            else
            {
                GameLog.Error($"Lancer/cmn/VisEffectArch.cpp(250) : *** ERROR: [VisEffect] temp: Failed to load texture library: {textures[i].value}.  Removing from txm list.");
                textures.RemoveAt(i);
            }
        }
    }
}

public partial class VisBeamArch
{
    public VisBeamArch()
    {
        head_texture = 0;
        trail_texture = 0;
        tip_color = new Vector(1.0f, 1.0f, 1.0f);
        tail_color = new Vector(1.0f, 1.0f, 1.0f);
        core_color = new Vector(1.0f, 1.0f, 1.0f);
        sec_core_color = new Vector(1.0f, 1.0f, 1.0f);
        outter_color = new Vector(1.0f, 1.0f, 1.0f);
        sec_outter_color = new Vector(1.0f, 1.0f, 1.0f);
        head_brightness = 1.0f;
        trail_brightness = 1.0f;
        tip_length = 1.0f;
        tail_length = 1.0f;
        core_length = 1.0f;
        core_width = 1.0f;
        sec_core_width = 1.0f;
        head_width = 1.0f;
        flash_size = 1.0f;
    }

    public void read(INI_Reader ini)
    {
        if (ini.is_value("tip_color"))
        {
            tip_color = ini.get_vector() / 255.0f;
        }
        else if (ini.is_value("tail_color"))
        {
            tail_color = ini.get_vector() / 255.0f;
        }
        else if (ini.is_value("core_color"))
        {
            core_color = ini.get_vector() / 255.0f;
        }
        else if (ini.is_value("sec_core_color"))
        {
            sec_core_color = ini.get_vector() / 255.0f;
        }
        else if (ini.is_value("outter_color"))
        {
            outter_color = ini.get_vector() / 255.0f;
        }
        else if (ini.is_value("sec_outter_color"))
        {
            sec_outter_color = ini.get_vector() / 255.0f;
        }
        else if (ini.is_value("tip_length"))
        {
            tip_length = ini.get_value_float(0);
        }
        else if (ini.is_value("tail_length"))
        {
            tail_length = ini.get_value_float(0);
        }
        else if (ini.is_value("core_length"))
        {
            core_length = ini.get_value_float(0);
        }
        else if (ini.is_value("core_width"))
        {
            core_width = ini.get_value_float(0);
        }
        else if (ini.is_value("sec_core_width"))
        {
            sec_core_width = ini.get_value_float(0);
        }
        else if (ini.is_value("head_brightness"))
        {
            head_brightness = ini.get_value_float(0);
        }
        else if (ini.is_value("trail_brightness"))
        {
            trail_brightness = ini.get_value_float(0);
        }
        else if (ini.is_value("flash_size"))
        {
            flash_size = ini.get_value_float(0);
        }
        else if (ini.is_value("head_width"))
        {
            head_width = ini.get_value_float(0);
        }
        else if (ini.is_value("head_texture"))
        {
            head_texture = string.CompareOrdinal(ini.get_value_string(), "ball") == 0 ? 1 : 0;
        }
        else if (ini.is_value("trail_texture"))
        {
            trail_texture = string.CompareOrdinal(ini.get_value_string(), "thin") == 0 ? 1 : 0;
        }
    }

    public void validate()
    {
        if (tip_length < core_width)
        {
            tip_length = core_width;
        }

        if (type == 0)
        {
            if (tail_length < core_width)
            {
                tail_length = core_width;
            }
        }
        else if (type == 1)
        {
            if (tail_length < sec_core_width)
            {
                tail_length = sec_core_width;
            }
        }

        if (head_width < core_width)
        {
            head_width = core_width;
        }

        if (head_brightness < 0.01f)
        {
            head_brightness = 0.01f;
        }
        else if (head_brightness > 1.0f)
        {
            head_brightness = 1.0f;
        }

        if (trail_brightness < 0.01f)
        {
            trail_brightness = 0.01f;
        }
        else if (trail_brightness > 1.0f)
        {
            trail_brightness = 1.0f;
        }
    }
}

public static partial class Globals
{
    internal static readonly string?[] VisEffectArch_ReadLod_names = { "none", "lod_type_trail", "lod_type_weapon", "lod_type_small", "lod_type_medium", "lod_type_large", "lod_type_small_distant" };

    public static void VisEffectArch_ReadLod(INI_Reader ini)
    {
        if (!ini.read_value() || !ini.is_value("type"))
        {
            return;
        }

        string? type = ini.get_value_string();
        EffectLOD? lod = null;
        for (int i = EFT_LOD_TRAIL; i < EFT_LOD_NUM_TYPES; i++)
        {
            if (string.Equals(type, VisEffectArch_ReadLod_names[i], StringComparison.OrdinalIgnoreCase))
            {
                lod = lods[i];
                break;
            }
        }

        if (lod == null)
        {
            GameLog.Error($"Lancer/cmn/VisEffectArch.cpp(100) : *** ERROR: invalid LOD type ({type})");
            return;
        }

        while (ini.read_value())
        {
            if (ini.is_value("max_lod_screen_size"))
            {
                lod.max_lod_screen_size = ini.get_value_float(0);
            }
            else if (ini.is_value("min_lod_screen_size"))
            {
                lod.min_lod_screen_size = ini.get_value_float(0);
            }
            else if (ini.is_value("min_screen_size"))
            {
                lod.min_screen_size = ini.get_value_float(0);
            }
        }
    }

    public static void VisEffectArch_Read(INI_Reader ini)
    {
        VisEffectArch? arch = null;

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                CacheString nickname = new(ini.get_value_string());
                if (!effects.TryGetValue(nickname.value, out arch))
                {
                    arch = new VisEffectArch();
                    effects.Add(nickname.value, arch);
                }
                arch.nickname = nickname;
            }
            else if (arch != null)
            {
                arch.read(ini);
            }
        }
    }

    public static bool VisEffectArch_GetLodScale(int effect_type, global::Liberty.Engine.Cameras.IRenderCamera? camera, float distance, ref float scale)
    {
        EffectTypeInfo? info = EffectType_GetInfo(effect_type);
        if (info != null && info.lod_type > EFT_LOD_NONE && info.lod_type < EFT_LOD_NUM_TYPES)
        {
            return lods[info.lod_type].get_scale(camera, distance, info.radius, ref scale);
        }

        scale = 1.0f;
        return true;
    }

    public static VisEffectArch? VisEffectArch_Find(in CacheString nickname)
    {
        return effects.GetValueOrDefault(nickname.value);
    }

    public static void VisEffectArch_Shutdown()
    {
        if (RenderHost.Alchemy != null)
        {
            RenderHost.Alchemy.Nodes.ClearNodes();
        }
        if (RenderHost.Alchemy?.Runtime.EffectLibrary != null)
        {
            RenderHost.Alchemy.Runtime.EffectLibrary.Shutdown();
        }
    }

    public static void VisBeamArch_Read(INI_Reader ini)
    {
        VisBeamArch? beam = null;

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                CacheString nickname = new(ini.get_value_string());
                if (!beams.TryGetValue(nickname.value, out beam))
                {
                    beam = new VisBeamArch();
                    beams.Add(nickname.value, beam);
                }
                beam.nickname = nickname;
                if (ini.is_header("BeamSpear"))
                {
                    beam.type = 0;
                }
                else if (ini.is_header("BeamBolt"))
                {
                    beam.type = 1;
                }
            }
            else if (beam != null)
            {
                beam.read(ini);
            }
        }

        if (beam != null)
        {
            beam.validate();
        }
    }

    public static VisBeamArch? VisBeamArch_Find(in CacheString nickname)
    {
        return beams.GetValueOrDefault(nickname.value);
    }

    public static void CensusVisEffects(CensusWriter census)
    {
        census.section("client.effect_lod");
        for (int type = EFT_LOD_TRAIL; type < EFT_LOD_NUM_TYPES; type++)
        {
            using CensusScope scope = new(census, $"effect_lod[{type}]");
            census.real("max_lod_screen_size", lods[type].max_lod_screen_size);
            census.real("min_lod_screen_size", lods[type].min_lod_screen_size);
            census.real("min_screen_size", lods[type].min_screen_size);
        }

        census.section("client.vis_effect");
        foreach (VisEffectArch effect in effects.Values)
        {
            using CensusScope scope = new(census, $"vis_effect {effect.nickname.value}");
            census.integer("effect_crc", effect.effect_crc);
            census.text("alchemy", effect.alchemy.value);
            census.integer("textures.count", effect.textures.Count);
            for (int i = 0; i < effect.textures.Count; i++)
            {
                using CensusScope element = new(census, $"textures[{(uint)i}]");
                census.text("", effect.textures[i].value);
            }
        }
        {
            using CensusScope scope = new(census, "vis_effect");
            census.integer("count", effects.Count);
        }

        census.section("client.vis_beam");
        foreach (VisBeamArch beam in beams.Values)
        {
            using CensusScope scope = new(census, $"vis_beam {beam.nickname.value}");
            census.integer("type", beam.type);
            census.integer("head_texture", beam.head_texture);
            census.integer("trail_texture", beam.trail_texture);
            census.vector("tip_color", beam.tip_color);
            census.vector("tail_color", beam.tail_color);
            census.vector("core_color", beam.core_color);
            census.vector("sec_core_color", beam.sec_core_color);
            census.vector("outter_color", beam.outter_color);
            census.vector("sec_outter_color", beam.sec_outter_color);
            census.real("head_brightness", beam.head_brightness);
            census.real("trail_brightness", beam.trail_brightness);
            census.real("tip_length", beam.tip_length);
            census.real("tail_length", beam.tail_length);
            census.real("core_length", beam.core_length);
            census.real("core_width", beam.core_width);
            census.real("sec_core_width", beam.sec_core_width);
            census.real("head_width", beam.head_width);
            census.real("flash_size", beam.flash_size);
        }
        using CensusScope scope2 = new(census, "vis_beam");
        census.integer("count", beams.Count);
    }
}

internal static partial class VisEffectArch_cpp
{
    internal static SortedDictionary<string, VisEffectArch> effects = new(StringComparer.Ordinal);
    internal static SortedDictionary<string, VisBeamArch> beams = new(StringComparer.Ordinal);

    public partial class EffectLOD
    {
        public bool get_scale(global::Liberty.Engine.Cameras.IRenderCamera? camera, float distance, float radius, ref float scale)
        {
            if (distance < 1e-5)
            {
                scale = 1.0f;
                return true;
            }

            float size = camera!.Hpc * camera.ZNear * (radius / distance);
            bool visible = size > min_screen_size;
            if (!visible)
            {
                scale = 0.0f;
            }
            else
            {
                float t = (size - min_lod_screen_size) / (max_lod_screen_size - min_lod_screen_size);
                scale = t > 1.0f ? 1.0f : t < 0.0f ? 0.0f : t;
            }
            return visible;
        }

        public float max_lod_screen_size = -1.0f;
        public float min_lod_screen_size = -1.0f;
        public float min_screen_size = -1.0f;
    }

    internal static EffectLOD[] lods = Arrays.New<EffectLOD>(7);
}
