#include <map>

#include "Common.h"
#include "CommonInternal.h"
#include "INI_Reader.h"
#include "RtcSlider.h"

/*
 * RtcSlider.cpp
 *
 * The real time cinematics' performance slider: the slider's value and the
 * settings of the [RtcSlider] ini file, by the id of their names. A setting
 * is enabled while the slider is at or above its threshold ("set") or below
 * it ("set_less"). A setting that is not listed is enabled (and reported).
 */

namespace
{
	struct SliderSetting
	{
		float threshold;
		bool less;		// enabled below the threshold ("set_less"), else at or above it

		bool is_enabled(float value) const
		{
			return less ? value < threshold : value >= threshold;
		}
	};

	float slider = 0.0f;
	std::map<unsigned long, SliderSetting> settings;

	const SliderSetting* find(unsigned long name_crc)
	{
		const auto it = settings.find(name_crc);
		return it != settings.end() ? &it->second : nullptr;
	}
}

void RtcSlider::load(const char* file_name)
{
	INI_Reader ini;
	if (!ini.open(file_name, false))
	{
		COMMON_ERROR("Cannot open rtc performance slider ini file %s\n", file_name);
		return;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("RtcSlider"))
		{
			COMMON_WARNING("Invalid header %s in rtc performance slider ini file %s\n", ini.get_header_ptr(), file_name);
			continue;
		}
		while (ini.read_value())
		{
			const bool set = ini.is_value("set");
			if (!set && !ini.is_value("set_less"))
			{
				COMMON_WARNING("Invalid value %s in rtc performance slider ini file %s\n", ini.get_value_string(), file_name);
				continue;
			}
			if (ini.is_value_empty(0) || ini.is_value_empty(1))
			{
				COMMON_WARNING("Invalid syntax %s in rtc performance slider ini file %s\n", ini.get_line_ptr(), file_name);
				continue;
			}
			// A setting listed twice keeps its first entry.
			const unsigned long name_crc = CreateID(ini.get_value_string(0));
			settings.try_emplace(name_crc, SliderSetting { ini.get_value_float(1), !set });
		}
	}
}

bool RtcSlider::is_enabled(const char* name)
{
	const SliderSetting* setting = find(CreateID(name));
	if (setting == nullptr)
	{
		COMMON_WARNING("Cannot find performance slider setting for name %s\n", name);
		return true;
	}
	return setting->is_enabled(slider);
}

// Setting 0 is always enabled.
bool RtcSlider::is_enabled(unsigned long name_crc)
{
	if (name_crc == 0)
	{
		return true;
	}
	const SliderSetting* setting = find(name_crc);
	if (setting == nullptr)
	{
		COMMON_WARNING("Cannot find performance slider setting for name_crc %u\n", name_crc);
		return true;
	}
	return setting->is_enabled(slider);
}

bool RtcSlider::validate_setting(const char*, const char*)
{
	return true;
}

void RtcSlider::set_slider(float value)
{
	slider = value;
}

float RtcSlider::get_slider()
{
	return slider;
}

// The frame rate cap the settings ask for: 20 or 30, else 200.
float RtcSlider::get_fps_cap()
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

float RtcSlider::get_default_fps_cap()
{
	return 200.0f;
}
