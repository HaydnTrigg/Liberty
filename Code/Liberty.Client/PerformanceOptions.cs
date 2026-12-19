using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Screens;
using Liberty.Rendering.Materials;

namespace Liberty.Client;

public static class PerformanceOptions
{
    public enum EnumOptionType
    {
        UseEnvironmentMaps,
        HighDetailTextures,
        SoundMaxDistanceScale,
        SoundLevelOfDetail,
        Use3DSounds,
        UseDynamicCommHead,
        DifficultyScale,
        Count,
    }

    public delegate void Callback(float value);

    public class CallbackClass
    {
        public CallbackClass(string? name, PerformanceOptions.Callback? callback = null)
        {
            this.Name = name;
            Applied = -1.0f;
            this.Callback = callback;
        }

        public virtual void Apply(float value)
        {
            if (Callback != null)
            {
                Callback(value);
            }
        }

        public virtual void Delete()
        {
        }

        public void Update()
        {
            if (Applied != Value)
            {
                Applied = Value;
                Apply(Applied);
            }
        }

        public string? Name;
        public StringId NameTextId;
        public float Value;
        public float Applied;
        public PerformanceOptions.Callback? Callback;
    }

    public const StringId RunInBackgroundTextId = (StringId)1695;
    public const StringId RunInBackgroundTipTextId = (StringId)1696;

    public class EnumOption(string? name, EnumOptionType slot) : CallbackClass(name)
    {
        public override void Apply(float value) => s_enumValues[(int)slot] = value;
    }

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.perf_options");
        int index = 0;
        foreach (PerformanceOptions.CallbackClass callback in s_callbacks)
        {
            using CensusScope scope = new(census, $"perf_option[{index++}]");
            census.Text("name", callback.Name);
            census.Integer("ids_name", callback.NameTextId);
            census.Real("value", callback.Value);
            census.Real("applied", callback.Applied);
        }
        {
            using CensusScope scope = new(census, "perf_option");
            census.Integer("count", index);
        }
        for (int optionIndex = 0; optionIndex < (int)PerformanceOptions.EnumOptionType.Count; optionIndex++)
        {
            using CensusScope scope = new(census, $"enum_option[{optionIndex}]");
            census.Real("value", s_enumValues[optionIndex]);
        }
    }

    internal const float PerfVersion = 5.0f;
    internal static readonly float[] s_enumValues = new float[(int)EnumOptionType.Count];
    public static int MaxSubmittedSounds { get; internal set; } = 32;

    internal static readonly List<CallbackClass> s_callbacks =
    [
        new MaterialCallback("AtmosphereMaterialConfig", (materials, enabled) => materials.Atmosphere = enabled) { NameTextId = (StringId)1481 },
        new MaterialCallback("HUDAnimConfig", (materials, enabled) => materials.HudAnimation = enabled) { NameTextId = (StringId)1630 },
        new LevelOfDetailOption { NameTextId = (StringId)1493 },
        new EnvironmentMapCallback { NameTextId = NeuroNetPreferences.IdsOptionEnvironmentMaps },
        new TextureDetailCallback { NameTextId = PlanetaryRings.PlanetRing.TextureDetailOption },
        new EnumOption("sound_max_dist_scale", EnumOptionType.SoundMaxDistanceScale) { NameTextId = (StringId)1914 },
        new SoundLevelOfDetailOption { NameTextId = (StringId)1915 },
        new EnumOption("USE_3D_SOUNDS", EnumOptionType.Use3DSounds) { NameTextId = (StringId)1918 },
        new PerformanceOptions.CallbackClass("audio_music", Sound.SetMusicVolume) { NameTextId = NeuroNetPreferences.IdsOptionMusicVolume },
        new PerformanceOptions.CallbackClass("audio_ambient", Sound.SetAmbienceVolume) { NameTextId = NeuroNetPreferences.IdsOptionAmbientVolume },
        new PerformanceOptions.CallbackClass("audio_sfx", Sound.SetEffectsVolume) { NameTextId = NeuroNetPreferences.IdsOptionSoundEffectsVolume },
        new PerformanceOptions.CallbackClass("audio_interface", Sound.SetInterfaceVolume) { NameTextId = NeuroNetPreferences.IdsOptionInterfaceVolume },
        new PerformanceOptions.CallbackClass("audio_voice", Sound.SetVoiceVolume) { NameTextId = NeuroNetPreferences.IdsOptionVoiceVolume },
        new PerformanceOptions.CallbackClass("rtc_performance", RtcSlider.SetSlider) { NameTextId = (StringId)1622 },
        new PerformanceOptions.CallbackClass("general_graphics"),
        new PerformanceOptions.CallbackClass("advanced_graphics"),
        new PerformanceOptions.CallbackClass("default_graphics"),
        new PerformanceOptions.CallbackClass("skip_transition_scripts", ScriptSequence.SetTransitionScripts) { NameTextId = (StringId)1495 },
        new PerformanceOptions.CallbackClass("enable_tooltips") { NameTextId = (StringId)1400 },
        new PerformanceOptions.CallbackClass("enable_rollover") { NameTextId = (StringId)1401 },
        new PerformanceOptions.CallbackClass("cockpit") { NameTextId = (StringId)1498 },
        new EnumOption("USE_DYNAMIC_COMM_HEAD", EnumOptionType.UseDynamicCommHead) { NameTextId = (StringId)1585 },
        new EnumOption("DIFFICULTY_SCALE", EnumOptionType.DifficultyScale) { NameTextId = NeuroNetPreferences.IdsOptionDifficulty },
        new PerformanceOptions.CallbackClass("autohide_maneuver_bar") { NameTextId = (StringId)1555 },
        new PerformanceOptions.CallbackClass("max_submitted_sounds", SetMaxSubmittedSounds) { NameTextId = NeuroNetPreferences.IdsOptionMaxSounds },
        new PerformanceOptions.CallbackClass("run_in_background", SetRunInBackground) { NameTextId = PerformanceOptions.RunInBackgroundTextId, Value = 1.0f },
        new PerformanceOptions.CallbackClass("dock_assist", SetDockAssist) { Value = 1.0f },
        new DisplayManager.GammaCallback(),
        new DisplayManager.DitherControlCallback(),
        new DisplayManager.MipFilterControlCallback(),
        new Mouse.MouseSpeedOption(),
        new PerformanceOptions.CallbackClass("Asteroids", AsteroidFields.SetDetail) { NameTextId = NeuroNetPreferences.IdsOptionAsteroids },
        new EffectSystem.GenericEffectPerformanceOption { NameTextId = (StringId)1483 },
        new PerformanceOptions.CallbackClass("TurnSensitivity", PlayerControls.SetTurnSensitivity) { NameTextId = (StringId)1556 },
        new PerformanceOptions.CallbackClass("Nebula", Nebulae.SetDetail) { NameTextId = NeuroNetPreferences.IdsOptionNebula },
        new SpaceDust.SpaceDustDetailOption(),
        new PerformanceOptions.CallbackClass("SunEffect", StarEffects.SetDetail) { NameTextId = NeuroNetPreferences.IdsOptionSunEffect },
        new PerformanceOptions.CallbackClass("star_sphere", CurrentSystem.SetStarSphereDetail) { NameTextId = CurrentSystem.StarSphereNameTextId },
    ];

    internal static string GetPath(string file)
    {
        string directory = "";
        GamePaths.GetUserDataPath(ref directory);
        return Path.Combine(directory, file);
    }

    internal static void SetRunInBackground(float value) => ClientConfig.Current.RunInactive = value > 0.5;

    internal static void SetDockAssist(float value) => DockAssist.Enabled = value > 0.5;

    internal static void SetMaxSubmittedSounds(float value) => MaxSubmittedSounds = FloatToInt(value * 100.0f + 0.5f);

    public class MaterialCallback : PerformanceOptions.CallbackClass
    {
        public MaterialCallback(string? name, Action<MaterialLibrary, bool> set) : base(name, null) => this.Set = set;

        public override void Apply(float value)
        {
            if (RenderHost.Started)
            {
                Set(RenderHost.Materials, value > 0.999);
                RenderHost.Materials.UpdateMaterials(0.0f);
            }
        }

        public Action<MaterialLibrary, bool> Set;
    }

    public class LevelOfDetailOption : PerformanceOptions.CallbackClass, Archetype.IArchetypeEnumerator
    {
        public LevelOfDetailOption() : base("level_of_detail", null)
        {
        }

        public virtual bool Enumerate(Archetype.Root archetype)
        {
            if (archetype.ClientObject != null)
            {
                ((ArchetypeClient.Root)archetype.ClientObject).ApplyLods(null);
            }
            return true;
        }

        public override void Apply(float value)
        {
            bool minSpecLod = value < 0.75;
            float lodScale;
            if (!minSpecLod)
            {
                lodScale = (float)((value - 0.75) * 4.0 + 1.0);
            }
            else
            {
                lodScale = (float)(value / 0.75) * 0.5f + 0.5f;
            }
            LodRanges.SetOptions(minSpecLod, lodScale);
            Archetype.EnumerateSimples(this);
            Archetype.EnumerateShips(this);
            Archetype.EnumerateEquipment(this);
            Archetype.EnumerateSolars(this);
            ClientSolar.SetLodScale(lodScale);
        }
    }

    public class EnvironmentMapCallback() : EnumOption("use_environment_maps", EnumOptionType.UseEnvironmentMaps)
    {
        public override void Apply(float value)
        {
            bool cubemaps = value > 0.0f && RenderHost.Started && RenderHost.Pipeline.Abilities.CubeMaps;
            s_enumValues[(int)PerformanceOptions.EnumOptionType.UseEnvironmentMaps] = cubemaps ? value : 0.0f;
        }
    }

    public class TextureDetailCallback() : EnumOption("high_detail_textures", EnumOptionType.HighDetailTextures)
    {
        public override void Apply(float value)
        {
            bool highDetail = value > 0.6;
            bool detailTextures = value > 0.4;
            bool emissiveTextures = value > 0.3;
            if (RenderHost.Started)
            {
                RenderHost.Materials.DetailTexture = detailTextures;
                RenderHost.Materials.EmissiveTexture = emissiveTextures;
                RenderHost.Materials.UpdateMaterials(0.0f);
            }
            if (RenderHost.Started)
            {
                RenderHost.Textures.LodLoadMin = highDetail ? 0u : 0x80u;
            }
            base.Apply(highDetail ? 1.0f : 0.0f);
        }
    }

    public class SoundLevelOfDetailOption() : EnumOption("sound_level_of_detail", EnumOptionType.SoundLevelOfDetail)
    {
        public override void Apply(float value)
        {
            s_enumValues[(int)PerformanceOptions.EnumOptionType.SoundLevelOfDetail] = value;
            ArchetypeClient.IniSound.SetLodLevel(FloatToInt(MathF.Floor((1.0f - value) * 2)));
        }
    }

    public static float GetEnumOption(PerformanceOptions.EnumOptionType type) => s_enumValues[(int)type];

    public static PerformanceOptions.CallbackClass? FindCallback(string? name)
    {
        foreach (PerformanceOptions.CallbackClass callback in s_callbacks)
        {
            if (callback.Name == name)
            {
                return callback;
            }
        }
        return null;
    }

    public static PerformanceOptions.CallbackClass? FindCallback(StringId idsName)
    {
        foreach (PerformanceOptions.CallbackClass callback in s_callbacks)
        {
            if (idsName == callback.NameTextId)
            {
                return callback;
            }
        }
        return null;
    }

    public static PerformanceOptions.CallbackClass RequireCallback(string name) =>
        FindCallback(name) ?? throw new InvalidOperationException($"There is no performance option {name}.");

    public static PerformanceOptions.CallbackClass RequireCallback(StringId idsName) =>
        FindCallback(idsName) ?? throw new InvalidOperationException($"There is no performance option named by string {idsName:d}.");

    public static bool Load(string file, DisplayMode? display)
    {
        string path = GetPath(file);

        Array.Clear(s_enumValues);

        bool upToDate = false;
        int count = 0;
        int read = 0;
        IniFileReader ini = new();
        if (!ini.Open(path))
        {
            return false;
        }

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("PerfVersion"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("version"))
                    {
                        upToDate = ini.GetValueFloat(0) >= PerfVersion;
                    }
                    else if (ini.IsValue("SkipMachineWarnings"))
                    {
                        ClientConfig.Current.SkipMachineWarnings = ini.GetValueBool(0);
                    }
                }
            }
            else if (ini.IsHeader("PerfCount"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("count"))
                    {
                        count = FloatToInt(ini.GetValueFloat(0));
                    }
                }
            }
            else if (ini.IsHeader("PerfOptions"))
            {
                if (!upToDate)
                {
                    break;
                }
                while (ini.ReadValue() && upToDate)
                {
                    if (FindCallback(ini.GetValueName()) is { } callback)
                    {
                        float value = ini.GetValueFloat(0);
                        read++;
                        if (value >= 0.0)
                        {
                            callback.Value = value;
                        }
                        else
                        {
                            upToDate = false;
                        }
                    }
                }
            }
            else if (ini.IsHeader("Display") && display != null)
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("size"))
                    {
                        display.Width = (uint)ini.GetValueInt(0);
                        display.Height = (uint)ini.GetValueInt(1);
                    }
                    else if (ini.IsValue("color_bpp"))
                    {
                        display.ColorBpp = ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("depth_bpp"))
                    {
                        display.DepthBpp = ini.GetValueInt(0);
                    }
                }
            }
        }
        if (read != count)
        {
            upToDate = false;
        }
        ini.Close();
        if (upToDate)
        {
            ApplyAll();
        }
        return upToDate;
    }

    public static void Save(string file)
    {
        List<PerformanceOptions.CallbackClass> list = s_callbacks;
        StringBuilder text = new();
        text.Append(CultureInfo.InvariantCulture, $"[PerfVersion]\r\nversion={PerfVersion}\r\n");
        text.Append(CultureInfo.InvariantCulture, $"SkipMachineWarnings={(ClientConfig.Current.SkipMachineWarnings ? "TRUE" : "FALSE")}\r\n\r\n");
        text.Append(CultureInfo.InvariantCulture, $"[PerfCount]\r\ncount={list.Count}\r\n\r\n");
        text.Append("[PerfOptions]\r\n");
        foreach (PerformanceOptions.CallbackClass callback in list)
        {
            float value = callback.Applied;
            if (value >= 0.0f)
            {
                text.Append(CultureInfo.InvariantCulture, $"{callback.Name} = {(double)value:F2}\r\n");
            }
        }
        text.Append("\r\n[Display]\r\n");
        text.Append(CultureInfo.InvariantCulture, $"size= {ClientConfig.Current.Display.Width}, {ClientConfig.Current.Display.Height}\r\n");
        text.Append(CultureInfo.InvariantCulture, $"color_bpp= {ClientConfig.Current.Display.ColorBpp}\r\n");
        text.Append(CultureInfo.InvariantCulture, $"depth_bpp= {ClientConfig.Current.Display.DepthBpp}\r\n");
        try
        {
            File.WriteAllText(GetPath(file), text.ToString(), Encoding.Latin1);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static void Shutdown()
    {
        foreach (PerformanceOptions.CallbackClass callback in s_callbacks)
        {
            callback.Delete();
        }
        s_callbacks.Clear();
    }

    public static void ApplyAll()
    {
        foreach (PerformanceOptions.CallbackClass callback in s_callbacks)
        {
            callback.Update();
        }
    }
}
