#pragma once

#ifndef LANCER_INTERFACE_INTERFACESOUND_H
#define LANCER_INTERFACE_INTERFACESOUND_H

/*
 * Interface/InterfaceSound.h
 *
 * The interface's 45 sounds (Interface/InterfaceSound.cpp): sound archetypes
 * by nickname, looked up and referenced the first time one is played and
 * played through cmn/Sound.h. The callers use the index (InterfaceSound); the
 * button controls find theirs by nickname.
 */

// The sounds; each one's nickname is the enumerator's name in lower case
// (INTERFACE_SOUND_SELECT_ITEM: "ui_select_item", INTERFACE_SOUND_ZOOM_IN:
// "hud_zoom_in", INTERFACE_SOUND_COMM_WINDOW: "hud_comm_window").
enum InterfaceSound
{
	INTERFACE_SOUND_SELECT_ITEM,				// ui_select_item
	INTERFACE_SOUND_ITEM_SELECT,				// ui_item_select
	INTERFACE_SOUND_WINDOW_OPEN,				// ui_window_open
	INTERFACE_SOUND_OPEN_INFOCARD,				// ui_open_infocard
	INTERFACE_SOUND_FILTER_SELECT,				// ui_filter_select
	INTERFACE_SOUND_NAV_MAP_EXPAND,				// ui_nav_map_expand
	INTERFACE_SOUND_ZOOM_IN,					// hud_zoom_in
	INTERFACE_SOUND_ZOOM_OUT,					// hud_zoom_out
	INTERFACE_SOUND_NAV_MAP_FADE,				// ui_nav_map_fade
	INTERFACE_SOUND_NAV_MAP_SUBMENU,			// ui_nav_map_submenu
	INTERFACE_SOUND_WAYPOINT,					// hud_waypoint
	INTERFACE_SOUND_TYPING,						// ui_typing_characters
	INTERFACE_SOUND_NN_EXPANSION,				// ui_nn_expansioncontraction
	INTERFACE_SOUND_BEGIN_SCAN,					// ui_begin_scan
	INTERFACE_SOUND_END_SCAN,					// ui_end_scan
	INTERFACE_SOUND_NEW_STORY_STAR,				// ui_new_story_star
	INTERFACE_SOUND_LOAD_CARGO,					// ui_load_cargo
	INTERFACE_SOUND_EQUIP_DETACH,				// ui_equip_detach
	INTERFACE_SOUND_EQUIP_MOUNT01,				// ui_equip_mount01
	INTERFACE_SOUND_EQUIP_MOUNT02,				// ui_equip_mount02
	INTERFACE_SOUND_EQUIP_MOUNT03,				// ui_equip_mount03
	INTERFACE_SOUND_EQUIP_MOUNT04,				// ui_equip_mount04
	INTERFACE_SOUND_EQUIP_MOUNT05,				// ui_equip_mount05
	INTERFACE_SOUND_WEAPON_SELECT,				// hud_weapon_select
	INTERFACE_SOUND_SUBTARGET,					// hud_subtarget
	INTERFACE_SOUND_INCOMING_MISSILE,			// ui_incoming_missile
	INTERFACE_SOUND_EXECUTE_TRANSACTION,		// ui_execute_transaction
	INTERFACE_SOUND_MOTION_SWISH,				// ui_motion_swish
	INTERFACE_SOUND_TOGGLE_MOUSE_FLIGHT,		// ui_toggle_mouse_flight
	INTERFACE_SOUND_ROLLOVER,					// ui_rollover
	INTERFACE_SOUND_VOICE_TEST,					// ui_voice_test
	INTERFACE_SOUND_EFFECTS_TEST,				// ui_effects_test
	INTERFACE_SOUND_MUSIC_TEST,					// ui_music_test
	INTERFACE_SOUND_INTERFACE_TEST,				// ui_interface_test
	INTERFACE_SOUND_AMBIANCE_TEST,				// ui_ambiance_test
	INTERFACE_SOUND_TARGET_CHANGE,				// ui_target_change
	INTERFACE_SOUND_TARGET_EXPAND_BRACKETS,		// ui_target_expand_brackets
	INTERFACE_SOUND_BUY_COMMODITY,				// ui_buy_commodity
	INTERFACE_SOUND_RECEIVE_MONEY,				// ui_receive_money
	INTERFACE_SOUND_GAIN_LEVEL,					// ui_gain_level
	INTERFACE_SOUND_USE_NANOBOTS_SUCCESS,		// ui_use_nanobots_success
	INTERFACE_SOUND_USE_SHIELD_BATTERY_SUCCESS,	// ui_use_shield_battery_success
	INTERFACE_SOUND_USE_NANOBOTS_FAILURE,		// ui_use_nanobots_failure
	INTERFACE_SOUND_USE_SHIELD_BATTERY_FAILURE,	// ui_use_shield_battery_failure
	INTERFACE_SOUND_COMM_WINDOW,				// hud_comm_window

	INTERFACE_SOUND_COUNT
};

// (main.cpp) no sound referenced yet / every one released.
void InterfaceSound_Startup();
void InterfaceSound_Shutdown();

// A sound's index by nickname (case does not matter); -1 if there is none.
int InterfaceSound_Find(const char* nickname);

// Played unless it plays already.
void InterfaceSound_Play(int sound);

// Played; restarted when it plays already.
void InterfaceSound_PlayOrRestart(int sound);

// Played looped, unless it plays already; InterfaceSound_Stop ends it.
void InterfaceSound_PlayLooped(int sound);
void InterfaceSound_Stop(int sound);

// ui_rollover, played only in the intro or while the game is suspended.
void InterfaceSound_PlayRollover();

// One of the sounds plays.
bool InterfaceSound_IsPlaying();

#endif // LANCER_INTERFACE_INTERFACESOUND_H
