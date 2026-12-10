using static Liberty.Game.Common.RtcSlider_cpp;

namespace Liberty.Game.Common;

public static partial class RtcSlider
{
    public static void load(string? file_name)
    {
        using INI_Reader ini = new INI_Reader();
        if (!ini.open(file_name, false))
        {
            COMMON_ERROR("Common/RtcSlider.cpp", 45, "Cannot open rtc performance slider ini file %s\n", file_name);
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("RtcSlider"))
            {
                COMMON_WARNING("Common/RtcSlider.cpp", 53, "Invalid header %s in rtc performance slider ini file %s\n", ini.get_header_ptr(), file_name);
                continue;
            }
            while (ini.read_value())
            {
                bool set = ini.is_value("set");
                if (!set && !ini.is_value("set_less"))
                {
                    COMMON_WARNING("Common/RtcSlider.cpp", 61, "Invalid value %s in rtc performance slider ini file %s\n", ini.get_value_string(), file_name);
                    continue;
                }
                if (ini.is_value_empty(0) || ini.is_value_empty(1))
                {
                    COMMON_WARNING("Common/RtcSlider.cpp", 66, "Invalid syntax %s in rtc performance slider ini file %s\n", ini.get_line_ptr(), file_name);
                    continue;
                }
                uint name_crc = CreateID(ini.get_value_string(0));
                settings.try_emplace(name_crc, new SliderSetting { threshold = ini.get_value_float(1), less = !set });
            }
        }
    }

    public static bool is_enabled(string? name)
    {
        SliderSetting? setting = find(CreateID(name));
        if (setting == null)
        {
            COMMON_WARNING("Common/RtcSlider.cpp", 81, "Cannot find performance slider setting for name %s\n", name);
            return true;
        }
        return setting.is_enabled(slider);
    }

    public static bool is_enabled(uint name_crc)
    {
        if (name_crc == 0)
        {
            return true;
        }
        SliderSetting? setting = find(name_crc);
        if (setting == null)
        {
            COMMON_WARNING("Common/RtcSlider.cpp", 97, "Cannot find performance slider setting for name_crc %u\n", name_crc);
            return true;
        }
        return setting.is_enabled(slider);
    }

    public static bool validate_setting(string? arg0, string? arg1)
    {
        return true;
    }

    public static void set_slider(float value)
    {
        slider = value;
    }

    public static float get_slider()
    {
        return slider;
    }

    public static float get_fps_cap()
    {
        if (is_enabled("fps_20_cap"))
        {
            return 20.0f;
        }
        if (is_enabled("fps_30_cap"))
        {
            return 30.0f;
        }
        return get_default_fps_cap();
    }

    public static float get_default_fps_cap()
    {
        return 200.0f;
    }
}

internal static partial class RtcSlider_cpp
{
    public partial class SliderSetting
    {
        public float threshold;
        public bool less;

        public bool is_enabled(float value)
        {
            return less ? value < threshold : value >= threshold;
        }
    }

    internal static float slider = 0.0f;
    internal static StdMap<uint, SliderSetting> settings = new();

    internal static SliderSetting? find(uint name_crc)
    {
        var it = settings.find(name_crc);
        return it != settings.end() ? it.Value.second : null;
    }
}
