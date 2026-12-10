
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

    public static void AddCallback(PerfOptions.CallbackClass? callback, int ids_name = 0, int ids_info = 0)
    {
        GetCallbacks().emplace_back(callback!);
        if (ids_name != 0)
        {
            callback!.ids_name = ids_name;
        }
        if (ids_info != 0)
        {
            callback!.ids_info = ids_info;
        }
    }

    public static PerfOptions.CallbackClass? FindCallback(string? name)
    {
        foreach (PerfOptions.CallbackClass callback in GetCallbacks())
        {
            if (CRuntime.StrCmp(name, callback.name) == 0)
            {
                return callback;
            }
        }
        return null;
    }

    public static PerfOptions.CallbackClass? FindCallback(int ids_name)
    {
        foreach (PerfOptions.CallbackClass callback in GetCallbacks())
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
        string path = "";
        GetPath(ref path, file);

        global::System.Array.Clear(enumValues);

        bool upToDate = false;
        int count = 0;
        int read = 0;
        using INI_Reader ini = new();
        if (!ini.open(path, false))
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
        string path = "";
        GetPath(ref path, file);
        CFile? f = CFile.fopen(path, "w");
        if (f == null)
        {
            return;
        }

        StdList<PerfOptions.CallbackClass> list = GetCallbacks();
        CFile.fprintf(f, "[PerfVersion]\nversion=%g\n", (double)PERF_VERSION);
        CFile.fprintf(f, "SkipMachineWarnings=%s\n\n", clientConfig.skipMachineWarnings ? "TRUE" : "FALSE");
        CFile.fprintf(f, "[PerfCount]\ncount=%g\n\n", (double)list.size());
        CFile.fprintf(f, "[PerfOptions]\n");
        foreach (PerfOptions.CallbackClass callback in list)
        {
            float value = callback.applied;
            if (value >= 0.0f)
            {
                CFile.fprintf(f, "%s = %.2f\n", callback.name, (double)value);
            }
        }
        CFile.fprintf(f, "\n[Display]\n");
        CFile.fprintf(f, "size= %d, %d\n", clientConfig.display.width, clientConfig.display.height);
        CFile.fprintf(f, "color_bpp= %d\n", clientConfig.display.color_bpp);
        CFile.fprintf(f, "depth_bpp= %d\n", clientConfig.display.depth_bpp);
        CFile.fclose(f);
    }

    public static void Shutdown()
    {
        foreach (PerfOptions.CallbackClass callback in GetCallbacks())
        {
            callback.Delete();
        }
        GetCallbacks().clear();
    }

    public static void ApplyAll()
    {
        foreach (PerfOptions.CallbackClass callback in GetCallbacks())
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
        foreach (PerfOptions.CallbackClass callback in GetCallbacks())
        {
            using CensusScope scope = new(census, "perf_option[%d]", index++);
            census.text("name", callback.name);
            census.integer("ids_name", callback.ids_name);
            census.integer("ids_info", callback.ids_info);
            census.real("value", callback.value);
            census.real("applied", callback.applied);
        }
        {
            using CensusScope scope = new(census, "perf_option");
            census.integer("count", index);
        }
        for (int i = 0; i < (int)PerfOptions.EnumOptionType.NUM_ENUM_OPTIONS; i++)
        {
            using CensusScope scope = new(census, "enum_option[%d]", i);
            census.real("value", enumValues[i]);
        }
    }
}

internal static partial class PerfOptions_cpp
{
    internal const float PERF_VERSION = 5.0f;
    internal static float[] enumValues = new float[7];
    internal static int generalGraphics = -1;
    internal static bool enableTooltips = true;
    internal static bool enableRollover = true;
    internal static int maxSubmittedSounds = 32;
    internal static bool advancedGraphics = false;
    internal static int defaultGraphics = 0;
    internal static bool cockpit = false;
    internal static bool autohideManeuverBar = false;

    internal static StdList<PerfOptions.CallbackClass>? GetCallbacks_callbacks;

    internal static StdList<PerfOptions.CallbackClass> GetCallbacks()
    {
        GetCallbacks_callbacks ??= new StdList<PerfOptions.CallbackClass>();
        return GetCallbacks_callbacks;
    }

    internal static void GetPath(ref string path, string? file)
    {
        string dir = "";
        GetUserDataPath(ref dir);
        path = CRuntime._makepath(null, dir, file, null);
    }

    internal static void SetEnableTooltips(float value)
    {
        enableTooltips = value > 0.5;
    }

    internal static void SetEnableRollover(float value)
    {
        enableRollover = value > 0.5;
    }

    internal static void SetCockpit(float value)
    {
        cockpit = value > 0.5;
    }

    internal static void SetRunInBackground(float value)
    {
        clientConfig.runInactive = value > 0.5;
    }

    internal static PerfOptions.CallbackClass? MakeRunInBackgroundOption()
    {
        PerfOptions.CallbackClass option = new("run_in_background", SetRunInBackground);
        option.value = 1.0f;
        return option;
    }

    internal static void SetAutohideManeuverBar(float value)
    {
        autohideManeuverBar = value > 0.5;
    }

    internal static void SetMaxSubmittedSounds(float value)
    {
        maxSubmittedSounds = FloatToInt(value * 100.0f + 0.5f);
    }

    internal static void SetGeneralGraphics(float value)
    {
        generalGraphics = FloatToInt(value);
    }

    internal static void SetAdvancedGraphics(float value)
    {
        advancedGraphics = value != 0.0;
    }

    internal static void SetDefaultGraphics(float value)
    {
        defaultGraphics = FloatToInt(value);
    }

    public partial class MaterialCallback : PerfOptions.CallbackClass
    {
        public MaterialCallback(string? name, uint option) : base(name, null)
        {
            this.option = option;
        }

        public override void apply(float v)
        {
            if (ClientDALib.MaterialLib != null)
            {
                uint on = v > 0.999 ? 1u : 0u;
                ClientDALib.MaterialLib.SetGlobalOption(option, on);
                ClientDALib.MaterialLib.UpdateLibrary(0, 0.0f);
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
            if (v > 0.0f && ClientDALib.Pipeline != null)
            {
                ClientDALib.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureCubeMaps, out cubemaps);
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
            if (ClientDALib.Pipeline != null && ClientDALib.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.Ability3, out ability) >= global::Liberty.Graphics.GraphicsResult.Ok)
            {
                oldDevice = (ability & 0xFFF00000) < 0x01100000;
            }
            bool highDetail = v > 0.6 && !oldDevice;
            bool allow32Bit = v > 0.5;
            bool detailTextures = v > 0.4;
            bool emissiveTextures = v > 0.3;
            if (ClientDALib.MaterialLib != null)
            {
                uint value = detailTextures ? 1u : 0u;
                ClientDALib.MaterialLib.SetGlobalOption(global::Liberty.Rendering.Materials.MaterialLibrary.DetailTextureOption, value);
                value = emissiveTextures ? 1u : 0u;
                ClientDALib.MaterialLib.SetGlobalOption(global::Liberty.Rendering.Materials.MaterialLibrary.EmissiveTextureOption, value);
                ClientDALib.MaterialLib.UpdateLibrary(0, 0.0f);
            }
            if (ClientDALib.TextureLib != null)
            {
                ClientDALib.TextureLib.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, highDetail ? 0u : 0x80u);
            }
            base.apply(highDetail ? 1.0f : 0.0f);
            if (ClientDALib.Pipeline != null)
            {
                ClientDALib.Pipeline.SetPipelineState(global::Liberty.Graphics.PipelineState.TextureAllow32Bit, allow32Bit ? 1u : 0u);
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

    internal static PerfOptions.Registrar atmosphereMaterialOption;
    internal static PerfOptions.Registrar hudAnimMaterialOption;
    internal static PerfOptions.Registrar levelOfDetailOption;
    internal static PerfOptions.Registrar environmentMapOption;
    internal static PerfOptions.Registrar textureDetailOption;
    internal static PerfOptions.Registrar soundMaxDistScaleOption;
    internal static PerfOptions.Registrar soundLODLevelOption;
    internal static PerfOptions.Registrar use3DSoundsOption;
    internal static PerfOptions.Registrar audioMusicOption;
    internal static PerfOptions.Registrar audioAmbientOption;
    internal static PerfOptions.Registrar audioSfxOption;
    internal static PerfOptions.Registrar audioInterfaceOption;
    internal static PerfOptions.Registrar audioVoiceOption;
    internal static PerfOptions.Registrar rtcPerformanceOption;
    internal static PerfOptions.Registrar generalGraphicsOption;
    internal static PerfOptions.Registrar advancedGraphicsOption;
    internal static PerfOptions.Registrar defaultGraphicsOption;
    internal static PerfOptions.Registrar skipTransitionScriptsOption;
    internal static PerfOptions.Registrar enableTooltipsOption;
    internal static PerfOptions.Registrar enableRolloverOption;
    internal static PerfOptions.Registrar cockpitOption;
    internal static PerfOptions.Registrar useDynamicCommHeadOption;
    internal static PerfOptions.Registrar difficultyScaleOption;
    internal static PerfOptions.Registrar autohideManeuverBarOption;
    internal static PerfOptions.Registrar maxSubmittedSoundsOption;
    internal static PerfOptions.Registrar runInBackgroundOption;
}
