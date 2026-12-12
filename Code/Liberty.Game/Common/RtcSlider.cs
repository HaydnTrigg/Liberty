using System.Collections.Generic;

namespace Liberty.Game.Common;

public static class RtcSlider
{
    public static void Load(string? fileName)
    {
        IniFileReader ini = new IniFileReader();
        if (!ini.Open(fileName))
        {
            GameLog.Error($"Cannot open rtc performance slider ini file {fileName}");
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("RtcSlider"))
            {
                GameLog.Warning($"Invalid header {ini.GetHeader()} in rtc performance slider ini file {fileName}");
                continue;
            }
            while (ini.ReadValue())
            {
                bool set = ini.IsValue("set");
                if (!set && !ini.IsValue("set_less"))
                {
                    GameLog.Warning($"Invalid value {ini.GetValueString()} in rtc performance slider ini file {fileName}");
                    continue;
                }
                if (ini.IsValueEmpty(0) || ini.IsValueEmpty(1))
                {
                    GameLog.Warning($"Invalid syntax {ini.GetLine()} in rtc performance slider ini file {fileName}");
                    continue;
                }
                uint nameCrc = NicknameId.Create(ini.GetValueString(0));
                s_settings.TryAdd(nameCrc, new SliderSetting { Threshold = ini.GetValueFloat(1), EnabledBelowThreshold = !set });
            }
        }
    }

    public static bool IsEnabled(string? name)
    {
        SliderSetting? setting = FindSetting(NicknameId.Create(name));
        if (setting == null)
        {
            GameLog.Warning($"Cannot find performance slider setting for name {name}");
            return true;
        }
        return setting.IsEnabled(s_slider);
    }

    public static bool IsEnabled(uint nameCrc)
    {
        if (nameCrc == 0)
        {
            return true;
        }
        SliderSetting? setting = FindSetting(nameCrc);
        if (setting == null)
        {
            GameLog.Warning($"Cannot find performance slider setting for name_crc {nameCrc}");
            return true;
        }
        return setting.IsEnabled(s_slider);
    }

    public static void SetSlider(float value)
    {
        s_slider = value;
    }

    public static float GetFpsCap()
    {
        if (IsEnabled("fps_20_cap"))
        {
            return 20.0f;
        }
        if (IsEnabled("fps_30_cap"))
        {
            return 30.0f;
        }
        return GetDefaultFpsCap();
    }

    public static float GetDefaultFpsCap()
    {
        return 200.0f;
    }

    internal static SliderSetting? FindSetting(uint nameCrc)
    {
        return s_settings.GetValueOrDefault(nameCrc);
    }

    internal static Dictionary<uint, SliderSetting> s_settings = [];

    internal static float s_slider = 0.0f;

    internal class SliderSetting
    {
        public float Threshold;
        public bool EnabledBelowThreshold;

        public bool IsEnabled(float value)
        {
            return EnabledBelowThreshold ? value < Threshold : value >= Threshold;
        }
    }
}
