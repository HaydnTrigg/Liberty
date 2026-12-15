using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Screens;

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
            NameTextId = StringId.None;
            Value = 0.0f;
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

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public void SetValue(float value)
        {
            Value = value;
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

    public class EnumOptionHighDetailTextures : PerformanceOptions.CallbackClass
    {
        public const int Slot = (int)EnumOptionType.HighDetailTextures;

        public EnumOptionHighDetailTextures(string? name) : base(name, null)
        {
        }

        public override void Apply(float value)
        {
            s_enumValues[Slot] = value;
        }
    }

    public class EnumOptionSoundLevelOfDetail : PerformanceOptions.CallbackClass
    {
        public const int Slot = (int)EnumOptionType.SoundLevelOfDetail;

        public EnumOptionSoundLevelOfDetail(string? name) : base(name, null)
        {
        }

        public override void Apply(float value)
        {
            s_enumValues[Slot] = value;
        }
    }

    public class EnumOptionUseEnvironmentMaps : PerformanceOptions.CallbackClass
    {
        public const int Slot = (int)EnumOptionType.UseEnvironmentMaps;

        public EnumOptionUseEnvironmentMaps(string? name) : base(name, null)
        {
        }

        public override void Apply(float value)
        {
            s_enumValues[Slot] = value;
        }
    }

    public class EnumOptionSoundMaxDistanceScale : PerformanceOptions.CallbackClass
    {
        public const int Slot = (int)EnumOptionType.SoundMaxDistanceScale;

        public EnumOptionSoundMaxDistanceScale(string? name) : base(name, null)
        {
        }

        public override void Apply(float value)
        {
            s_enumValues[Slot] = value;
        }
    }

    public class EnumOptionUse3DSounds : PerformanceOptions.CallbackClass
    {
        public const int Slot = (int)EnumOptionType.Use3DSounds;

        public EnumOptionUse3DSounds(string? name) : base(name, null)
        {
        }

        public override void Apply(float value)
        {
            s_enumValues[Slot] = value;
        }
    }

    public class EnumOptionUseDynamicCommHead : PerformanceOptions.CallbackClass
    {
        public const int Slot = (int)EnumOptionType.UseDynamicCommHead;

        public EnumOptionUseDynamicCommHead(string? name) : base(name, null)
        {
        }

        public override void Apply(float value)
        {
            s_enumValues[Slot] = value;
        }
    }

    public class EnumOptionDifficultyScale : PerformanceOptions.CallbackClass
    {
        public const int Slot = (int)EnumOptionType.DifficultyScale;

        public EnumOptionDifficultyScale(string? name) : base(name, null)
        {
        }

        public override void Apply(float value)
        {
            s_enumValues[Slot] = value;
        }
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
    internal static float[] s_enumValues = new float[(int)EnumOptionType.Count];
    internal static int s_maxSubmittedSounds = 32;

    internal static readonly List<CallbackClass> s_callbacks =
    [
        new MaterialCallback("AtmosphereMaterialConfig", global::Liberty.Rendering.Materials.GlobalMaterialOption.Atmosphere) { NameTextId = (StringId)1481 },
        new MaterialCallback("HUDAnimConfig", global::Liberty.Rendering.Materials.GlobalMaterialOption.HudAnimation) { NameTextId = (StringId)1630 },
        new LevelOfDetailOption { NameTextId = (StringId)1493 },
        new EnvironmentMapCallback { NameTextId = NeuroNetPreferences.IdsOptionEnvironmentMaps },
        new TextureDetailCallback { NameTextId = PlanetaryRings.PlanetRing.TextureDetailOption },
        new PerformanceOptions.EnumOptionSoundMaxDistanceScale("sound_max_dist_scale") { NameTextId = (StringId)1914 },
        new SoundLevelOfDetailOption { NameTextId = (StringId)1915 },
        new PerformanceOptions.EnumOptionUse3DSounds("USE_3D_SOUNDS") { NameTextId = (StringId)1918 },
        new PerformanceOptions.CallbackClass("audio_music", Sound.SetMusicVolume) { NameTextId = NeuroNetPreferences.IdsOptionMusicVolume },
        new PerformanceOptions.CallbackClass("audio_ambient", Sound.SetAmbienceVolume) { NameTextId = NeuroNetPreferences.IdsOptionAmbientVolume },
        new PerformanceOptions.CallbackClass("audio_sfx", Sound.SetEffectsVolume) { NameTextId = NeuroNetPreferences.IdsOptionSoundEffectsVolume },
        new PerformanceOptions.CallbackClass("audio_interface", Sound.SetInterfaceVolume) { NameTextId = NeuroNetPreferences.IdsOptionInterfaceVolume },
        new PerformanceOptions.CallbackClass("audio_voice", Sound.SetVoiceVolume) { NameTextId = NeuroNetPreferences.IdsOptionVoiceVolume },
        new PerformanceOptions.CallbackClass("rtc_performance", RtcSlider.SetSlider) { NameTextId = (StringId)1622 },
        new PerformanceOptions.CallbackClass("general_graphics", SetGeneralGraphics),
        new PerformanceOptions.CallbackClass("advanced_graphics", SetAdvancedGraphics),
        new PerformanceOptions.CallbackClass("default_graphics", SetDefaultGraphics),
        new PerformanceOptions.CallbackClass("skip_transition_scripts", ScriptSequence.SetTransitionScripts) { NameTextId = (StringId)1495 },
        new PerformanceOptions.CallbackClass("enable_tooltips", SetEnableTooltips) { NameTextId = (StringId)1400 },
        new PerformanceOptions.CallbackClass("enable_rollover", SetEnableRollover) { NameTextId = (StringId)1401 },
        new PerformanceOptions.CallbackClass("cockpit", SetCockpit) { NameTextId = (StringId)1498 },
        new PerformanceOptions.EnumOptionUseDynamicCommHead("USE_DYNAMIC_COMM_HEAD") { NameTextId = (StringId)1585 },
        new PerformanceOptions.EnumOptionDifficultyScale("DIFFICULTY_SCALE") { NameTextId = NeuroNetPreferences.IdsOptionDifficulty },
        new PerformanceOptions.CallbackClass("autohide_maneuver_bar", SetAutohideManeuverBar) { NameTextId = (StringId)1555 },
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
        ClientConfig.Current.RunInactive = value > 0.5;
    }

    internal static void SetDockAssist(float value)
    {
        DockAssist.Enabled = value > 0.5;
    }

    internal static void SetAutohideManeuverBar(float value)
    {
    }

    internal static void SetMaxSubmittedSounds(float value)
    {
        s_maxSubmittedSounds = FloatToInt(value * 100.0f + 0.5f);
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

    public class MaterialCallback : PerformanceOptions.CallbackClass
    {
        public MaterialCallback(string? name, global::Liberty.Rendering.Materials.GlobalMaterialOption option) : base(name, null)
        {
            this.Option = option;
        }

        public override void Apply(float value)
        {
            if (RenderHost.Started)
            {
                uint enabled = value > 0.999 ? 1u : 0u;
                RenderHost.Batcher.SetGlobalOption(Option, enabled);
                RenderHost.Batcher.UpdateLibrary(0, 0.0f);
            }
        }

        public global::Liberty.Rendering.Materials.GlobalMaterialOption Option;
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

    public class EnvironmentMapCallback : PerformanceOptions.EnumOptionUseEnvironmentMaps
    {
        public EnvironmentMapCallback() : base("use_environment_maps")
        {
        }

        public override void Apply(float value)
        {
            uint cubemaps = 0;
            if (value > 0.0f && RenderHost.Started)
            {
                RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureCubeMaps, out cubemaps);
            }
            s_enumValues[(int)PerformanceOptions.EnumOptionType.UseEnvironmentMaps] = cubemaps != 0 ? value : 0.0f;
        }
    }

    public class TextureDetailCallback : PerformanceOptions.EnumOptionHighDetailTextures
    {
        public TextureDetailCallback() : base("high_detail_textures")
        {
        }

        public override void Apply(float value)
        {
            bool oldDevice = false;
            uint ability = 0;
            if (RenderHost.Started && RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.VertexShaderVersion, out ability) >= global::Liberty.Graphics.GraphicsResult.Ok)
            {
                oldDevice = (ability & 0xFFF00000) < 0x01100000;
            }
            bool highDetail = value > 0.6 && !oldDevice;
            bool allow32Bit = value > 0.5;
            bool detailTextures = value > 0.4;
            bool emissiveTextures = value > 0.3;
            if (RenderHost.Started)
            {
                uint optionValue = detailTextures ? 1u : 0u;
                RenderHost.Batcher.SetGlobalOption(global::Liberty.Rendering.Materials.GlobalMaterialOption.DetailTexture, optionValue);
                optionValue = emissiveTextures ? 1u : 0u;
                RenderHost.Batcher.SetGlobalOption(global::Liberty.Rendering.Materials.GlobalMaterialOption.EmissiveTexture, optionValue);
                RenderHost.Batcher.UpdateLibrary(0, 0.0f);
            }
            if (RenderHost.FindTextures() != null)
            {
                RenderHost.Textures.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, highDetail ? 0u : 0x80u);
            }
            base.Apply(highDetail ? 1.0f : 0.0f);
            if (RenderHost.Started)
            {
                RenderHost.Pipeline.SetPipelineState(global::Liberty.Graphics.PipelineState.TextureAllow32Bit, allow32Bit ? 1u : 0u);
            }
        }
    }

    public class SoundLevelOfDetailOption : PerformanceOptions.EnumOptionSoundLevelOfDetail
    {
        public SoundLevelOfDetailOption() : base("sound_level_of_detail")
        {
        }

        public override void Apply(float value)
        {
            s_enumValues[(int)PerformanceOptions.EnumOptionType.SoundLevelOfDetail] = value;
            ArchetypeClient.IniSound.SetLodLevel(FloatToInt(global::System.MathF.Floor((1.0f - value) * 2)));
        }
    }

    public static float GetEnumOption(PerformanceOptions.EnumOptionType type)
    {
        return s_enumValues[(int)type];
    }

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

    public static PerformanceOptions.CallbackClass RequireCallback(string name)
    {
        return FindCallback(name) ?? throw new InvalidOperationException($"There is no performance option {name}.");
    }

    public static PerformanceOptions.CallbackClass RequireCallback(StringId idsName)
    {
        return FindCallback(idsName) ?? throw new InvalidOperationException($"There is no performance option named by string {idsName:d}.");
    }

    public static int GetMaxSubmittedSounds()
    {
        return s_maxSubmittedSounds;
    }

    public static bool Load(string file, DisplayMode? display)
    {
        string path = GetPath(file);

        global::System.Array.Clear(s_enumValues);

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
                    PerformanceOptions.CallbackClass? callback = FindCallback(ini.GetValueName());
                    if (callback != null)
                    {
                        float value = ini.GetValueFloat(0);
                        read++;
                        if (value >= 0.0)
                        {
                            callback.SetValue(value);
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
