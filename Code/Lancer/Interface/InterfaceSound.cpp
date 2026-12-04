#include <string.h>

#include <Common/ID_String.h>

#include "Main.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "cmn/Timing.h"
#include "Interface/InterfaceSound.h"

/*
 * Interface/InterfaceSound.cpp
 *
 * The interface's sounds: 45 sound archetypes by nickname, in the order of
 * enum InterfaceSound. Each one is looked up and referenced the first time
 * it is played and released at the shutdown; the playing goes through
 * cmn/Sound.h.
 */

namespace
{
	const char* const soundNames[INTERFACE_SOUND_COUNT] =
	{
		"ui_select_item",
		"ui_item_select",
		"ui_window_open",
		"ui_open_infocard",
		"ui_filter_select",
		"ui_nav_map_expand",
		"hud_zoom_in",
		"hud_zoom_out",
		"ui_nav_map_fade",
		"ui_nav_map_submenu",
		"hud_waypoint",
		"ui_typing_characters",
		"ui_nn_expansioncontraction",
		"ui_begin_scan",
		"ui_end_scan",
		"ui_new_story_star",
		"ui_load_cargo",
		"ui_equip_detach",
		"ui_equip_mount01",
		"ui_equip_mount02",
		"ui_equip_mount03",
		"ui_equip_mount04",
		"ui_equip_mount05",
		"hud_weapon_select",
		"hud_subtarget",
		"ui_incoming_missile",
		"ui_execute_transaction",
		"ui_motion_swish",
		"ui_toggle_mouse_flight",
		"ui_rollover",
		"ui_voice_test",
		"ui_effects_test",
		"ui_music_test",
		"ui_interface_test",
		"ui_ambiance_test",
		"ui_target_change",
		"ui_target_expand_brackets",
		"ui_buy_commodity",
		"ui_receive_money",
		"ui_gain_level",
		"ui_use_nanobots_success",
		"ui_use_shield_battery_success",
		"ui_use_nanobots_failure",
		"ui_use_shield_battery_failure",
		"hud_comm_window"
	};

	// The archetypes looked up so far, each with a reference.
	Archetype::ISound* sounds[INTERFACE_SOUND_COUNT];

	// The sound of the index, looked up and referenced on first use (null: the
	// sound files do not have it, nothing plays).
	Archetype::ISound* GetSound(int index)
	{
		if (sounds[index] == nullptr)
		{
			sounds[index] = SoundArch_Find(ID_String(soundNames[index]));
			if (sounds[index] != nullptr)
			{
				sounds[index]->AddRef();
			}
		}
		return sounds[index];
	}
}

void InterfaceSound_Startup()
{
	memset(sounds, 0, sizeof(sounds));
}

void InterfaceSound_Shutdown()
{
	for (int i = 0; i < INTERFACE_SOUND_COUNT; i++)
	{
		if (sounds[i] != nullptr)
		{
			sounds[i]->Release();
			sounds[i] = nullptr;
		}
	}
}

void InterfaceSound_Play(int sound)
{
	Sound_PlayOnce(GetSound(sound), nullptr, nullptr);
}

void InterfaceSound_PlayOrRestart(int sound)
{
	Sound_PlayOrRestart(GetSound(sound), nullptr, nullptr);
}

int InterfaceSound_Find(const char* nickname)
{
	for (int i = 0; i < INTERFACE_SOUND_COUNT; i++)
	{
		if (_stricmp(soundNames[i], nickname) == 0)
		{
			return i;
		}
	}

	return -1;
}

void InterfaceSound_PlayLooped(int sound)
{
	Archetype::ISound* arch = GetSound(sound);
	SoundParams params;
	params.loop = true;
	Sound_PlayOnce(arch, &params, nullptr);
}

void InterfaceSound_Stop(int sound)
{
	Sound_StopAll(sounds[sound]);
}

void InterfaceSound_PlayRollover()
{
	if (Main_InIntro() || Timing_IsSuspended())
	{
		Sound_Play(GetSound(INTERFACE_SOUND_ROLLOVER), nullptr, nullptr, false);
	}
}

bool InterfaceSound_IsPlaying()
{
	for (int i = 0; i < INTERFACE_SOUND_COUNT; i++)
	{
		if (sounds[i] != nullptr && Sound_CountPlaying(sounds[i]))
		{
			return true;
		}
	}

	return false;
}
