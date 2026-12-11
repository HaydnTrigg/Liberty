using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Liberty.Client;
using static Liberty.Client.PerfOptions_cpp;

public static partial class PerfOptions
{
    public partial class EnumOption_HIGH_DETAIL_TEXTURES : PerfOptions.CallbackClass
    {
        public const int N = 1;

        public EnumOption_HIGH_DETAIL_TEXTURES(string? name) : base(name, null)
        {
        }

        public override void apply(float v)
        {
            enumValues[N] = v;
        }
    }

    public partial class EnumOption_SOUND_LEVEL_OF_DETAIL : PerfOptions.CallbackClass
    {
        public const int N = 3;

        public EnumOption_SOUND_LEVEL_OF_DETAIL(string? name) : base(name, null)
        {
        }

        public override void apply(float v)
        {
            enumValues[N] = v;
        }
    }

    public partial class EnumOption_USE_ENVIRONMENT_MAPS : PerfOptions.CallbackClass
    {
        public const int N = 0;

        public EnumOption_USE_ENVIRONMENT_MAPS(string? name) : base(name, null)
        {
        }

        public override void apply(float v)
        {
            enumValues[N] = v;
        }
    }

    public partial class EnumOption_SOUND_MAX_DIST_SCALE : PerfOptions.CallbackClass
    {
        public const int N = 2;

        public EnumOption_SOUND_MAX_DIST_SCALE(string? name) : base(name, null)
        {
        }

        public override void apply(float v)
        {
            enumValues[N] = v;
        }
    }

    public partial class EnumOption_USE_3D_SOUNDS : PerfOptions.CallbackClass
    {
        public const int N = 4;

        public EnumOption_USE_3D_SOUNDS(string? name) : base(name, null)
        {
        }

        public override void apply(float v)
        {
            enumValues[N] = v;
        }
    }

    public partial class EnumOption_USE_DYNAMIC_COMM_HEAD : PerfOptions.CallbackClass
    {
        public const int N = 5;

        public EnumOption_USE_DYNAMIC_COMM_HEAD(string? name) : base(name, null)
        {
        }

        public override void apply(float v)
        {
            enumValues[N] = v;
        }
    }

    public partial class EnumOption_DIFFICULTY_SCALE : PerfOptions.CallbackClass
    {
        public const int N = 6;

        public EnumOption_DIFFICULTY_SCALE(string? name) : base(name, null)
        {
        }

        public override void apply(float v)
        {
            enumValues[N] = v;
        }
    }
}

public static partial class PerfOptions
{
    public static float GetEnumOption(PerfOptions.EnumOptionType type)
    {
        return enumValues[(int)type];
    }

    public static PerfOptions.CallbackClass? FindCallback(string? name)
    {
        foreach (PerfOptions.CallbackClass callback in callbacks)
        {
            if (callback.name == name)
            {
                return callback;
            }
        }
        return null;
    }

    public static PerfOptions.CallbackClass? FindCallback(int ids_name)
    {
        foreach (PerfOptions.CallbackClass callback in callbacks)
        {
            if (ids_name == callback.ids_name)
            {
                return callback;
            }
        }
        return null;
    }

    public static int GetMaxSubmittedSounds()
    {
        return maxSubmittedSounds;
    }

    public static bool Load(string? file, DisplayMode? display)
    {
        string path = GetPath(file!);

        global::System.Array.Clear(enumValues);

        bool upToDate = false;
        int count = 0;
        int read = 0;
        INI_Reader ini = new();
        if (!ini.open(path))
        {
            return false;
        }

        while (ini.read_header())
        {
            if (ini.is_header("PerfVersion"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("version"))
                    {
                        upToDate = ini.get_value_float(0) >= PERF_VERSION;
                    }
                    else if (ini.is_value("SkipMachineWarnings"))
                    {
                        clientConfig.skipMachineWarnings = ini.get_value_bool(0);
                    }
                }
            }
            else if (ini.is_header("PerfCount"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("count"))
                    {
                        count = FloatToInt(ini.get_value_float(0));
                    }
                }
            }
            else if (ini.is_header("PerfOptions"))
            {
                if (!upToDate)
                {
                    break;
                }
                while (ini.read_value() && upToDate)
                {
                    PerfOptions.CallbackClass? callback = FindCallback(ini.get_name_ptr());
                    if (callback != null)
                    {
                        float value = ini.get_value_float(0);
                        read++;
                        if (value >= 0.0)
                        {
                            callback.set_value(value);
                        }
                        else
                        {
                            upToDate = false;
                        }
                    }
                }
            }
            else if (ini.is_header("Display") && display != null)
            {
                while (ini.read_value())
                {
                    if (ini.is_value("size"))
                    {
                        display.width = (uint)ini.get_value_int(0);
                        display.height = (uint)ini.get_value_int(1);
                    }
                    else if (ini.is_value("color_bpp"))
                    {
                        display.color_bpp = ini.get_value_int(0);
                    }
                    else if (ini.is_value("depth_bpp"))
                    {
                        display.depth_bpp = ini.get_value_int(0);
                    }
                }
            }
        }
        if (read != count)
        {
            upToDate = false;
        }
        ini.close();
        if (upToDate)
        {
            ApplyAll();
        }
        return upToDate;
    }

    public static void Save(string? file)
    {
        List<PerfOptions.CallbackClass> list = callbacks;
        StringBuilder text = new();
        text.Append(CultureInfo.InvariantCulture, $"[PerfVersion]\r\nversion={PERF_VERSION}\r\n");
        text.Append(CultureInfo.InvariantCulture, $"SkipMachineWarnings={(clientConfig.skipMachineWarnings ? "TRUE" : "FALSE")}\r\n\r\n");
        text.Append(CultureInfo.InvariantCulture, $"[PerfCount]\r\ncount={list.Count}\r\n\r\n");
        text.Append("[PerfOptions]\r\n");
        foreach (PerfOptions.CallbackClass callback in list)
        {
            float value = callback.applied;
            if (value >= 0.0f)
            {
                text.Append(CultureInfo.InvariantCulture, $"{callback.name} = {(double)value:F2}\r\n");
            }
        }
        text.Append("\r\n[Display]\r\n");
        text.Append(CultureInfo.InvariantCulture, $"size= {clientConfig.display.width}, {clientConfig.display.height}\r\n");
        text.Append(CultureInfo.InvariantCulture, $"color_bpp= {clientConfig.display.color_bpp}\r\n");
        text.Append(CultureInfo.InvariantCulture, $"depth_bpp= {clientConfig.display.depth_bpp}\r\n");
        try
        {
            File.WriteAllText(GetPath(file!), text.ToString(), Encoding.Latin1);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static void Shutdown()
    {
        foreach (PerfOptions.CallbackClass callback in callbacks)
        {
            callback.Delete();
        }
        callbacks.Clear();
    }

    public static void ApplyAll()
    {
        foreach (PerfOptions.CallbackClass callback in callbacks)
        {
            callback.update();
        }
    }
}

public static partial class Globals
{

    public static void CensusPerfOptions(CensusWriter census)
    {
        census.section("client.perf_options");
        int index = 0;
        foreach (PerfOptions.CallbackClass callback in callbacks)
        {
            using CensusScope scope = new(census, $"perf_option[{index++}]");
            census.text("name", callback.name);
            census.integer("ids_name", callback.ids_name);
            census.real("value", callback.value);
            census.real("applied", callback.applied);
        }
        {
            using CensusScope scope = new(census, "perf_option");
            census.integer("count", index);
        }
        for (int i = 0; i < (int)PerfOptions.EnumOptionType.NUM_ENUM_OPTIONS; i++)
        {
            using CensusScope scope = new(census, $"enum_option[{i}]");
            census.real("value", enumValues[i]);
        }
    }
}

internal static partial class PerfOptions_cpp
{
    internal const float PERF_VERSION = 5.0f;
    internal static float[] enumValues = new float[7];
    internal static int maxSubmittedSounds = 32;

    internal static readonly List<PerfOptions.CallbackClass> callbacks =
    [
        new MaterialCallback("AtmosphereMaterialConfig", global::Liberty.Rendering.Materials.MaterialLibrary.AtmosphereOption) { ids_name = 1481 },
        new MaterialCallback("HUDAnimConfig", global::Liberty.Rendering.Materials.MaterialLibrary.HudAnimationOption) { ids_name = 1630 },
        new LODPerf { ids_name = 1493 },
        new EnvironmentMapCallback { ids_name = 1623 },
        new TextureDetailCallback { ids_name = 1624 },
        new PerfOptions.EnumOption_SOUND_MAX_DIST_SCALE("sound_max_dist_scale") { ids_name = 1914 },
        new SoundLODLevel { ids_name = 1915 },
        new PerfOptions.EnumOption_USE_3D_SOUNDS("USE_3D_SOUNDS") { ids_name = 1918 },
        new PerfOptions.CallbackClass("audio_music", Sound_SetMusicVolume) { ids_name = 1337 },
        new PerfOptions.CallbackClass("audio_ambient", Sound_SetAmbientVolume) { ids_name = 1412 },
        new PerfOptions.CallbackClass("audio_sfx", Sound_SetSfxVolume) { ids_name = 1336 },
        new PerfOptions.CallbackClass("audio_interface", Sound_SetInterfaceVolume) { ids_name = 1411 },
        new PerfOptions.CallbackClass("audio_voice", Sound_SetVoiceVolume) { ids_name = 1409 },
        new PerfOptions.CallbackClass("rtc_performance", RtcSlider.set_slider) { ids_name = 1622 },
        new PerfOptions.CallbackClass("general_graphics", SetGeneralGraphics),
        new PerfOptions.CallbackClass("advanced_graphics", SetAdvancedGraphics),
        new PerfOptions.CallbackClass("default_graphics", SetDefaultGraphics),
        new PerfOptions.CallbackClass("skip_transition_scripts", ScriptSequence_SetTransitions) { ids_name = 1495 },
        new PerfOptions.CallbackClass("enable_tooltips", SetEnableTooltips) { ids_name = 1400 },
        new PerfOptions.CallbackClass("enable_rollover", SetEnableRollover) { ids_name = 1401 },
        new PerfOptions.CallbackClass("cockpit", SetCockpit) { ids_name = 1498 },
        new PerfOptions.EnumOption_USE_DYNAMIC_COMM_HEAD("USE_DYNAMIC_COMM_HEAD") { ids_name = 1585 },
        new PerfOptions.EnumOption_DIFFICULTY_SCALE("DIFFICULTY_SCALE") { ids_name = 1407 },
        new PerfOptions.CallbackClass("autohide_maneuver_bar", SetAutohideManeuverBar) { ids_name = 1555 },
        new PerfOptions.CallbackClass("max_submitted_sounds", SetMaxSubmittedSounds) { ids_name = 1671 },
        new PerfOptions.CallbackClass("run_in_background", SetRunInBackground) { ids_name = PerfOptions.IDS_RUN_IN_BACKGROUND, value = 1.0f },
        new RenderMgr_cpp.GammaCallback(),
        new RenderMgr_cpp.DitherControlCallback(),
        new RenderMgr_cpp.MipFilterControlCallback(),
        new mouse_cpp.MouseSpeedOption(),
        new PerfOptions.CallbackClass("Asteroids", CliAsteroid_cpp.CliAsteroid_SetDetail) { ids_name = 1404 },
        new Effect_cpp.GenericEffectPerf { ids_name = 1483 },
        new PerfOptions.CallbackClass("TurnSensitivity", HUD_cpp.SetTurnSensitivity) { ids_name = 1556 },
        new PerfOptions.CallbackClass("Nebula", Nebula_SetDetail) { ids_name = 1405 },
        new SpaceDust_cpp.SpaceDustPerf(),
        new PerfOptions.CallbackClass("SunEffect", StarEffects_cpp.StarEffects_SetDetail) { ids_name = 1482 },
        new PerfOptions.CallbackClass("star_sphere", StarSys_cpp.SetStarSphereDetail) { ids_name = StarSys_cpp.IDS_STAR_SPHERE },
    ];

    internal static string GetPath(string file)
    {
        string dir = "";
        GetUserDataPath(ref dir);
        return Path.Combine(dir, file);
    }

    internal static void SetEnableTooltips(float value)
    {
    }

    internal static void SetEnableRollover(float value)
    {
    }

    internal static void SetCockpit(float value)
    {
    }

    internal static void SetRunInBackground(float value)
    {
        clientConfig.runInactive = value > 0.5;
    }

    internal static void SetAutohideManeuverBar(float value)
    {
    }

    internal static void SetMaxSubmittedSounds(float value)
    {
        maxSubmittedSounds = FloatToInt(value * 100.0f + 0.5f);
    }

    internal static void SetGeneralGraphics(float value)
    {
    }

    internal static void SetAdvancedGraphics(float value)
    {
    }

    internal static void SetDefaultGraphics(float value)
    {
    }

    public partial class MaterialCallback : PerfOptions.CallbackClass
    {
        public MaterialCallback(string? name, uint option) : base(name, null)
        {
            this.option = option;
        }

        public override void apply(float v)
        {
            if (RenderHost.Started)
            {
                uint on = v > 0.999 ? 1u : 0u;
                RenderHost.Batcher.SetGlobalOption(option, on);
                RenderHost.Batcher.UpdateLibrary(0, 0.0f);
            }
        }

        public uint option;
    }

    public partial class LODPerf : PerfOptions.CallbackClass, Archetype.ArchEnumerator
    {
        public LODPerf() : base("level_of_detail", null)
        {
        }

        public virtual bool enumerate(Archetype.Root? arch)
        {
            if (arch!.cliObj != null)
            {
                ((Archetype_Client.CliRoot)arch.cliObj).ApplyLods(null);
            }
            return true;
        }

        public override void apply(float v)
        {
            bool minSpecLod = v < 0.75;
            float lodScale;
            if (!minSpecLod)
            {
                lodScale = (float)((v - 0.75) * 4.0 + 1.0);
            }
            else
            {
                lodScale = (float)(v / 0.75) * 0.5f + 0.5f;
            }
            ArchLod_SetOptions(minSpecLod, lodScale);
            Archetype.EnumSimples(this);
            Archetype.EnumShips(this);
            Archetype.EnumEquipment(this);
            Archetype.EnumSolars(this);
            Solar_SetLodScale(lodScale);
        }
    }

    public partial class EnvironmentMapCallback : PerfOptions.EnumOption_USE_ENVIRONMENT_MAPS
    {
        public EnvironmentMapCallback() : base("use_environment_maps")
        {
        }

        public override void apply(float v)
        {
            uint cubemaps = 0;
            if (v > 0.0f && RenderHost.Started)
            {
                RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureCubeMaps, out cubemaps);
            }
            enumValues[(int)PerfOptions.EnumOptionType.USE_ENVIRONMENT_MAPS] = cubemaps != 0 ? v : 0.0f;
        }
    }

    public partial class TextureDetailCallback : PerfOptions.EnumOption_HIGH_DETAIL_TEXTURES
    {
        public TextureDetailCallback() : base("high_detail_textures")
        {
        }

        public override void apply(float v)
        {
            bool oldDevice = false;
            uint ability = 0;
            if (RenderHost.Started && RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.VertexShaderVersion, out ability) >= global::Liberty.Graphics.GraphicsResult.Ok)
            {
                oldDevice = (ability & 0xFFF00000) < 0x01100000;
            }
            bool highDetail = v > 0.6 && !oldDevice;
            bool allow32Bit = v > 0.5;
            bool detailTextures = v > 0.4;
            bool emissiveTextures = v > 0.3;
            if (RenderHost.Started)
            {
                uint value = detailTextures ? 1u : 0u;
                RenderHost.Batcher.SetGlobalOption(global::Liberty.Rendering.Materials.MaterialLibrary.DetailTextureOption, value);
                value = emissiveTextures ? 1u : 0u;
                RenderHost.Batcher.SetGlobalOption(global::Liberty.Rendering.Materials.MaterialLibrary.EmissiveTextureOption, value);
                RenderHost.Batcher.UpdateLibrary(0, 0.0f);
            }
            if (RenderHost.Textures != null)
            {
                RenderHost.Textures.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, highDetail ? 0u : 0x80u);
            }
            base.apply(highDetail ? 1.0f : 0.0f);
            if (RenderHost.Started)
            {
                RenderHost.Pipeline.SetPipelineState(global::Liberty.Graphics.PipelineState.TextureAllow32Bit, allow32Bit ? 1u : 0u);
            }
        }
    }

    public partial class SoundLODLevel : PerfOptions.EnumOption_SOUND_LEVEL_OF_DETAIL
    {
        public SoundLODLevel() : base("sound_level_of_detail")
        {
        }

        public override void apply(float v)
        {
            enumValues[(int)PerfOptions.EnumOptionType.SOUND_LEVEL_OF_DETAIL] = v;
            SoundArch_SetLodLevel(FloatToInt(global::System.MathF.Floor((1.0f - v) * 2)));
        }
    }
}
