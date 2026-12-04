#pragma once

#ifndef LANCER_INTERFACE_KEYMAP_H
#define LANCER_INTERFACE_KEYMAP_H

#include <vector>

#include <windows.h>

#include "Interface/Event.h"

/*
 * Interface/KeyMap.h
 *
 * The user's events (Interface/KeyMap.cpp): the key commands of
 * "interface/KeyMap.ini" ([KeyCmd] sections: the event's name, the string
 * ids, the state flags and the keys; [KeyMap] sections: named sets of
 * commands that are switched on and off), the user's own keys
 * ("UserKeyMap.ini" in the user data folder), and the way of an event - a key
 * or character message (main.cpp), a mouse button (cmn/mouse.cpp) or one a
 * window sends - to the Event::Handler objects registered for its id.
 *
 * The ids are the indexes of KeyMap.cpp's name table; the enumerators below
 * are those names.
 */

class INI_Reader;

enum UserEvent
{
	USER_NONE,
	USER_KEY,
	USER_CHAR,
	USER_BUTTON,
	USER_WHEEL,
	USER_MOVE,
	USER_BUTTON0,
	USER_BUTTON1,
	USER_BUTTON2,
	USER_BUTTON3,
	USER_BUTTON4,
	USER_BUTTON5,
	USER_BUTTON6,
	USER_BUTTON7,
	USER_EVENTS,
	USER_CANCEL,
	USER_STACKABLE_CANCEL,
	USER_ENTER,
	USER_NO,
	USER_YES,
	USER_PAUSE,
	USER_RESET,
	USER_SAVE_GAME,
	USER_FULLSCREEN,
	USER_USE_ITEM,
	USER_ACTIVATE_ITEM,
	USER_NEXT_ITEM,
	USER_PREV_ITEM,
	USER_SET_TARGET,
	USER_NEXT_TARGET,
	USER_PREV_TARGET,
	USER_NEXT_WEAPON_SUBTARGET,
	USER_PREV_WEAPON_SUBTARGET,
	USER_NEXT_SUBTARGET,
	USER_PREV_SUBTARGET,
	USER_CLEAR_TARGET,
	USER_NEXT_ENEMY,
	USER_PREV_ENEMY,
	USER_CLOSEST_ENEMY,
	USER_ZOOM_IN,
	USER_ZOOM_OUT,
	USER_ZOOM_TOGGLE,
	USER_X_ROTATE,
	USER_X_UNROTATE,
	USER_Y_ROTATE,
	USER_Y_UNROTATE,
	USER_Z_ROTATE,
	USER_Z_UNROTATE,
	USER_VIEW_RESET,
	USER_COCKPIT_CAMERA_MODE,
	USER_LOOK_ROTATE_CAMERA_LEFT,
	USER_LOOK_ROTATE_CAMERA_RIGHT,
	USER_LOOK_ROTATE_CAMERA_UP,
	USER_LOOK_ROTATE_CAMERA_DOWN,
	USER_LOOK_ROTATE_CAMERA_RESET,
	USER_CHASE_CAMERA_MODE,
	USER_REARVIEW_CAMERA_MODE,
	USER_REARVIEW_CAMERA_MODE_OFF,
	USER_AFTERBURN,
	USER_AFTERBURN_OFF,
	USER_AFTERBURN_ON,
	USER_TOGGLE_AUTO_AVOIDANCE,
	USER_TOGGLE_AUTO_LEVEL,
	USER_TOGGLE_LEVEL_CAMERA,
	USER_WARP,
	USER_ENGINE_TOGGLE,
	USER_SET_THROTTLE,
	USER_INC_THROTTLE,
	USER_DEC_THROTTLE,
	USER_CRUISE,
	USER_THROTTLE_0,
	USER_THROTTLE_10,
	USER_THROTTLE_20,
	USER_THROTTLE_25,
	USER_THROTTLE_30,
	USER_THROTTLE_40,
	USER_THROTTLE_50,
	USER_THROTTLE_60,
	USER_THROTTLE_70,
	USER_THROTTLE_75,
	USER_THROTTLE_80,
	USER_THROTTLE_90,
	USER_THROTTLE_100,
	USER_RADAR,
	USER_CONTACT_LIST,
	USER_RADAR_ZOOM,
	USER_SWITCH_TO_PLAYER_SHIP,
	USER_SWITCH_TO_WEAPON_LIST,
	USER_SWITCH_TO_TARGET,
	USER_FORMATION_LIST,
	USER_RADAR_ZOOM_IN,
	USER_RADAR_ZOOM_OUT,
	USER_RADIO,
	USER_CHAT,
	USER_STATUS,
	USER_TARGET,
	USER_STATUS_MODE,
	USER_TOGGLE_MAINFRAME,
	USER_NN,
	USER_NAV_MAP,
	USER_NAVMAP,
	USER_PLAYER_STATS,
	USER_INVENTORY,
	USER_STORY_STAR,
	USER_CHAT_WINDOW,
	USER_GROUP_WINDOW,
	USER_HELP,
	USER_INVENTORY_CLOSE,
	NN_TOGGLE_OPEN,
	USER_MINIMIZE_HUD,
	USER_DISPLAY_LAST_OBJECTIVE,
	USER_COLLECT_LOOT,
	USER_ACTIONS,
	USER_MANEUVER,
	USER_SET_MANEUVER_DIRECTION,
	USER_MANEUVER_WINDOW,
	USER_MANEUVER_TRAIL,
	USER_MANEUVER_AFTERBURNER,
	USER_MANEUVER_EVADE,
	USER_MANEUVER_ENGINEKILL,
	USER_MANEUVER_BRAKE_REVERSE,
	USER_MANEUVER_DOCK,
	USER_MANEUVER_GOTO,
	USER_MANEUVER_FACE,
	USER_MANEUVER_CRUISE,
	USER_MANEUVER_TRADE_LANE,
	USER_MANEUVER_DRASTIC_EVADE,
	USER_MANEUVER_FORMATION,
	USER_MANEUVER_STRAFE,
	USER_MANEUVER_TRAIL_CLOSER,
	USER_MANEUVER_TRAIL_FARTHER,
	USER_MANEUVER_CORKSCREW_EVADE,
	USER_MANEUVER_SLIDE_EVADE,
	USER_MANEUVER_SLIDE_EVADE_LEFT,
	USER_MANEUVER_SLIDE_EVADE_RIGHT,
	USER_MANEUVER_SLIDE_EVADE_UP,
	USER_MANEUVER_SLIDE_EVADE_DOWN,
	USER_ACTIVATE_MANEUVER,
	USER_SCAN_CARGO,
	USER_TRACTOR_BEAM,
	USER_JAMMER,
	USER_STEALTH,
	USER_CLOAK,
	USER_REPAIR_HEALTH,
	USER_REPAIR_SHIELD,
	USER_WEAPON_GROUP1,
	USER_WEAPON_GROUP2,
	USER_WEAPON_GROUP3,
	USER_WEAPON_GROUP4,
	USER_WEAPON_GROUP5,
	USER_WEAPON_GROUP6,
	USER_TOGGLE_WEAPON1,
	USER_TOGGLE_WEAPON2,
	USER_TOGGLE_WEAPON3,
	USER_TOGGLE_WEAPON4,
	USER_TOGGLE_WEAPON5,
	USER_TOGGLE_WEAPON6,
	USER_TOGGLE_WEAPON7,
	USER_TOGGLE_WEAPON8,
	USER_TOGGLE_WEAPON9,
	USER_TOGGLE_WEAPON10,
	USER_FIRE_WEAPON1,
	USER_FIRE_WEAPON2,
	USER_FIRE_WEAPON3,
	USER_FIRE_WEAPON4,
	USER_FIRE_WEAPON5,
	USER_FIRE_WEAPON6,
	USER_FIRE_WEAPON7,
	USER_FIRE_WEAPON8,
	USER_FIRE_WEAPON9,
	USER_FIRE_WEAPON10,
	USER_FIRE_WEAPON_GROUP1,
	USER_FIRE_WEAPON_GROUP2,
	USER_FIRE_WEAPON_GROUP3,
	USER_FIRE_WEAPON_GROUP4,
	USER_FIRE_WEAPON_GROUP5,
	USER_FIRE_WEAPON_GROUP6,
	USER_ASSIGN_WEAPON_GROUP1,
	USER_ASSIGN_WEAPON_GROUP2,
	USER_ASSIGN_WEAPON_GROUP3,
	USER_ASSIGN_WEAPON_GROUP4,
	USER_ASSIGN_WEAPON_GROUP5,
	USER_ASSIGN_WEAPON_GROUP6,
	USER_REMAPPABLE_LEFT,
	USER_REMAPPABLE_RIGHT,
	USER_REMAPPABLE_UP,
	USER_REMAPPABLE_DOWN,
	USER_FIRE_FORWARD,
	USER_LAUNCH_MISSILES,
	USER_LAUNCH_MINES,
	USER_LAUNCH_COUNTERMEASURES,
	USER_AUTO_TURRET,
	USER_LAUNCH_TORPEDOS,
	USER_LAUNCH_CRUISE_DISRUPTORS,
	USER_TURN,
	USER_NEXT_OBJECT,
	USER_PREV_OBJECT,
	USER_EXIT_GAME,
	USER_MANEUVER_FREE_FLIGHT,
	USER_FIRE_WEAPONS,
	USER_TURN_SHIP,
	USER_GROUP_INVITE,
	USER_TRADE_REQUEST,
	USER_SCREEN_SHOT
};

// An event no key is bound to: the player's ship's target changed
// (space/ship.cpp sends it, the HUD's target window takes it).
inline constexpr int USER_TARGET_CHANGED = 0xCC;

// A key's modifiers (Key::modifiers, KeyMapState::modifiers). The key map
// sets and compares these three bits only; the windows' key event tests each
// with the bit above it as well (0x03, 0x0C, 0x30).
enum
{
	KEYMOD_SHIFT = 0x01,
	KEYMOD_CONTROL = 0x04,
	KEYMOD_ALT = 0x10
};

// The mouse's keys (Key::key below zero): USER_BUTTON0 ... USER_BUTTON7 and
// USER_WHEEL.
enum
{
	KEY_BUTTON0 = -1,
	KEY_BUTTON1 = -2,
	KEY_BUTTON2 = -3,
	KEY_BUTTON3 = -4,
	KEY_BUTTON4 = -5,
	KEY_BUTTON5 = -6,
	KEY_BUTTON6 = -7,
	KEY_BUTTON7 = -8,
	KEY_WHEEL = -9
};

// A command's state flags (KeyCmd::state; "state = keydown, keyup, repeat,
// shift_ignore").
enum
{
	KEYCMD_KEYDOWN = 1,
	KEYCMD_KEYUP = 2,
	KEYCMD_REPEAT = 4,
	KEYCMD_SHIFT_IGNORE = 8				// the modifiers do not have to be the key's
};

// The event being sent: handlers read it while they are called
// (KeyMap_GetState). cmn/mouse.cpp fills one in for a mouse button.
struct KeyMapState
{
	int event;							// the id
	int key;							// the virtual key, a KEY_ value for the mouse, 0 for a character
	int modifiers;						// KEYMOD_ bits held
	UINT message;						// the window message of a key (WM_KEYDOWN ...)
	WPARAM wParam;
	LPARAM lParam;
	bool down;							// the key went down
	bool repeat;						// the key was down before
	bool dblclick;						// a mouse button went down again within the double click time, no more
										// than 4 pixels away
};

// A key with its modifiers.
struct Key
{
	Key()
	{
		key = 0;
		modifiers = 0;
	}

	Key(int key, int modifiers) : key(key), modifiers(modifiers)
	{
	}

	bool operator==(const Key& other) const
	{
		return key == other.key && modifiers == other.modifiers;
	}

	// "key = <code | "c" | 0xHEX> [, shift | control | alt]"
	bool read(INI_Reader& reader);

	int key;
	int modifiers;
};

// A command and one of its keys (KeyMap_FindBinding, KeyMap_GetKey).
struct KeyBinding
{
	int id;								// the command
	int key;							// Key::key (0: none)
	int modifiers;						// Key::modifiers
};

// A key command: a [KeyCmd] section.
struct KeyCmd
{
	KeyCmd()
	{
		id = USER_NONE;
		ids_name = 0;
		ids_info = 0;
		state = KEYCMD_KEYDOWN;
	}

	bool is_valid() const
	{
		return id != USER_NONE;
	}

	bool match(const Key& key, const KeyMapState& event) const;
	bool read(INI_Reader& reader);

	int id;								// "nickname": the event it sends
	int ids_name;
	int ids_info;
	int state;							// KEYCMD_ flags
	std::vector<Key> keys;				// "key" lines (the options window shows two)
};

const char* KeyMap_GetDefaultPath();	// "interface/KeyMap.ini"
const char* KeyMap_GetUserPath();		// the user's file
int KeyMap_GetModifiers();				// the KEYMOD_ bits held now
KeyMapState* KeyMap_GetState();

// An event that is not a key's sent to its handlers (keepState: the state is
// the sender's, else it is cleared to the modifiers held and "down").
bool KeyMap_SendEvent(int event, bool keepState);

// The user's keys read / written; LoadUser returns the count of sections read.
unsigned int KeyMap_LoadUser(const char* path);
bool KeyMap_SaveUser(const char* path);

// A [KeyMap] set of commands switched on / off ("Invalid accelerator" in a
// message box for a set that does not exist).
bool KeyMap_ActivateMap(const char* name);
void KeyMap_DeactivateMap(const char* name);

// A mouse button's event (cmn/mouse.cpp) / a key or character message
// (main.cpp) sent to the handlers; true: taken.
bool KeyMap_MouseEvent(const KeyMapState* event);
bool KeyMap_KeyMessage(UINT message, WPARAM wParam, LPARAM lParam);

// The handler that gets the keys' events first (a stack: an edit control
// while it has the focus, the dialogs).
void KeyMap_PushHandler(Event::Handler* handler);
void KeyMap_RemoveHandler(Event::Handler* handler);
Event::Handler* KeyMap_GetHandler();

// A command's key in the sets that are on / its first key / its second.
bool KeyMap_FindBinding(int id, KeyBinding* binding);
bool KeyMap_GetKey(int id, KeyBinding* binding);
bool KeyMap_GetAltKey(int id, KeyBinding* binding);

KeyCmd* KeyMap_FindCmd(int id);
KeyCmd* KeyMap_FindCmd(const char* name);

// The name of a binding's key with its modifiers.
void KeyMap_GetKeyName(const KeyBinding* binding, wchar_t* buffer, int size);

// A command's key (oldKey / oldModifiers) replaced, or removed with key 0;
// when it is not one of the command's keys the new one is added, as long as
// the command has fewer than two. True only when a key was replaced or
// removed (as shipped: false after adding one).
bool KeyMap_SetKey(int id, int key, int modifiers, int oldKey, int oldModifiers);

// A key of the command is held, with its modifiers.
bool KeyMap_IsCmdKeyDown(int id);

#endif // LANCER_INTERFACE_KEYMAP_H
