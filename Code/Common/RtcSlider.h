#pragma once

#ifndef RTCSLIDER_H
#define RTCSLIDER_H

#include "Common.h"

/*
 * RtcSlider.h
 *
 * The performance slider of the real-time cutscenes (the client's option):
 * which cutscene features are enabled at the slider's setting, and the
 * frame rate cap that goes with it.
 */

namespace RtcSlider
{
	COMMON_DEC void load(const char* file_name);
	COMMON_DEC float get_slider();
	COMMON_DEC void set_slider(float slider);
	COMMON_DEC float get_fps_cap();
	COMMON_DEC float get_default_fps_cap();

	// Whether a setting (by name or by the CRC of its name) is enabled at
	// the slider's position.
	COMMON_DEC bool is_enabled(unsigned long name_crc);
	COMMON_DEC bool is_enabled(const char* name);

	// Always true ('file' names where the setting was read).
	COMMON_DEC bool validate_setting(const char* name, const char* file);
}

#endif // RTCSLIDER_H
