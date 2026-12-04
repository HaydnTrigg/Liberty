#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#include <list>
#include <map>
#include <string>
#include <vector>

#include <windows.h>

#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <DACOM/DACOM.h>

#include "cmn/Mouse.h"
#include "cmn/ResourceString.h"
#include "Interface/Event.h"
#include "Interface/KeyMap.h"
#include "Product.h"

/*
 * Interface/KeyMap.cpp
 *
 * The user's events: the handlers registered for the events' ids
 * (Event::Handler), the key commands and their sets ("interface/KeyMap.ini",
 * the user's own keys in "UserKeyMap.ini"), and the way of a key message, a
 * mouse button or a window's event to the handlers.
 */

// An event's name is its id's ("nickname = " of a [KeyCmd] section).
static const char* const eventNames[] =
{
	"USER_NONE",
	"USER_KEY",
	"USER_CHAR",
	"USER_BUTTON",
	"USER_WHEEL",
	"USER_MOVE",
	"USER_BUTTON0",
	"USER_BUTTON1",
	"USER_BUTTON2",
	"USER_BUTTON3",
	"USER_BUTTON4",
	"USER_BUTTON5",
	"USER_BUTTON6",
	"USER_BUTTON7",
	"USER_EVENTS",
	"USER_CANCEL",
	"USER_STACKABLE_CANCEL",
	"USER_ENTER",
	"USER_NO",
	"USER_YES",
	"USER_PAUSE",
	"USER_RESET",
	"USER_SAVE_GAME",
	"USER_FULLSCREEN",
	"USER_USE_ITEM",
	"USER_ACTIVATE_ITEM",
	"USER_NEXT_ITEM",
	"USER_PREV_ITEM",
	"USER_SET_TARGET",
	"USER_NEXT_TARGET",
	"USER_PREV_TARGET",
	"USER_NEXT_WEAPON_SUBTARGET",
	"USER_PREV_WEAPON_SUBTARGET",
	"USER_NEXT_SUBTARGET",
	"USER_PREV_SUBTARGET",
	"USER_CLEAR_TARGET",
	"USER_NEXT_ENEMY",
	"USER_PREV_ENEMY",
	"USER_CLOSEST_ENEMY",
	"USER_ZOOM_IN",
	"USER_ZOOM_OUT",
	"USER_ZOOM_TOGGLE",
	"USER_X_ROTATE",
	"USER_X_UNROTATE",
	"USER_Y_ROTATE",
	"USER_Y_UNROTATE",
	"USER_Z_ROTATE",
	"USER_Z_UNROTATE",
	"USER_VIEW_RESET",
	"USER_COCKPIT_CAMERA_MODE",
	"USER_LOOK_ROTATE_CAMERA_LEFT",
	"USER_LOOK_ROTATE_CAMERA_RIGHT",
	"USER_LOOK_ROTATE_CAMERA_UP",
	"USER_LOOK_ROTATE_CAMERA_DOWN",
	"USER_LOOK_ROTATE_CAMERA_RESET",
	"USER_CHASE_CAMERA_MODE",
	"USER_REARVIEW_CAMERA_MODE",
	"USER_REARVIEW_CAMERA_MODE_OFF",
	"USER_AFTERBURN",
	"USER_AFTERBURN_OFF",
	"USER_AFTERBURN_ON",
	"USER_TOGGLE_AUTO_AVOIDANCE",
	"USER_TOGGLE_AUTO_LEVEL",
	"USER_TOGGLE_LEVEL_CAMERA",
	"USER_WARP",
	"USER_ENGINE_TOGGLE",
	"USER_SET_THROTTLE",
	"USER_INC_THROTTLE",
	"USER_DEC_THROTTLE",
	"USER_CRUISE",
	"USER_THROTTLE_0",
	"USER_THROTTLE_10",
	"USER_THROTTLE_20",
	"USER_THROTTLE_25",
	"USER_THROTTLE_30",
	"USER_THROTTLE_40",
	"USER_THROTTLE_50",
	"USER_THROTTLE_60",
	"USER_THROTTLE_70",
	"USER_THROTTLE_75",
	"USER_THROTTLE_80",
	"USER_THROTTLE_90",
	"USER_THROTTLE_100",
	"USER_RADAR",
	"USER_CONTACT_LIST",
	"USER_RADAR_ZOOM",
	"USER_SWITCH_TO_PLAYER_SHIP",
	"USER_SWITCH_TO_WEAPON_LIST",
	"USER_SWITCH_TO_TARGET",
	"USER_FORMATION_LIST",
	"USER_RADAR_ZOOM_IN",
	"USER_RADAR_ZOOM_OUT",
	"USER_RADIO",
	"USER_CHAT",
	"USER_STATUS",
	"USER_TARGET",
	"USER_STATUS_MODE",
	"USER_TOGGLE_MAINFRAME",
	"USER_NN",
	"USER_NAV_MAP",
	"USER_NAVMAP",
	"USER_PLAYER_STATS",
	"USER_INVENTORY",
	"USER_STORY_STAR",
	"USER_CHAT_WINDOW",
	"USER_GROUP_WINDOW",
	"USER_HELP",
	"USER_INVENTORY_CLOSE",
	"NN_TOGGLE_OPEN",
	"USER_MINIMIZE_HUD",
	"USER_DISPLAY_LAST_OBJECTIVE",
	"USER_COLLECT_LOOT",
	"USER_ACTIONS",
	"USER_MANEUVER",
	"USER_SET_MANEUVER_DIRECTION",
	"USER_MANEUVER_WINDOW",
	"USER_MANEUVER_TRAIL",
	"USER_MANEUVER_AFTERBURNER",
	"USER_MANEUVER_EVADE",
	"USER_MANEUVER_ENGINEKILL",
	"USER_MANEUVER_BRAKE_REVERSE",
	"USER_MANEUVER_DOCK",
	"USER_MANEUVER_GOTO",
	"USER_MANEUVER_FACE",
	"USER_MANEUVER_CRUISE",
	"USER_MANEUVER_TRADE_LANE",
	"USER_MANEUVER_DRASTIC_EVADE",
	"USER_MANEUVER_FORMATION",
	"USER_MANEUVER_STRAFE",
	"USER_MANEUVER_TRAIL_CLOSER",
	"USER_MANEUVER_TRAIL_FARTHER",
	"USER_MANEUVER_CORKSCREW_EVADE",
	"USER_MANEUVER_SLIDE_EVADE",
	"USER_MANEUVER_SLIDE_EVADE_LEFT",
	"USER_MANEUVER_SLIDE_EVADE_RIGHT",
	"USER_MANEUVER_SLIDE_EVADE_UP",
	"USER_MANEUVER_SLIDE_EVADE_DOWN",
	"USER_ACTIVATE_MANEUVER",
	"USER_SCAN_CARGO",
	"USER_TRACTOR_BEAM",
	"USER_JAMMER",
	"USER_STEALTH",
	"USER_CLOAK",
	"USER_REPAIR_HEALTH",
	"USER_REPAIR_SHIELD",
	"USER_WEAPON_GROUP1",
	"USER_WEAPON_GROUP2",
	"USER_WEAPON_GROUP3",
	"USER_WEAPON_GROUP4",
	"USER_WEAPON_GROUP5",
	"USER_WEAPON_GROUP6",
	"USER_TOGGLE_WEAPON1",
	"USER_TOGGLE_WEAPON2",
	"USER_TOGGLE_WEAPON3",
	"USER_TOGGLE_WEAPON4",
	"USER_TOGGLE_WEAPON5",
	"USER_TOGGLE_WEAPON6",
	"USER_TOGGLE_WEAPON7",
	"USER_TOGGLE_WEAPON8",
	"USER_TOGGLE_WEAPON9",
	"USER_TOGGLE_WEAPON10",
	"USER_FIRE_WEAPON1",
	"USER_FIRE_WEAPON2",
	"USER_FIRE_WEAPON3",
	"USER_FIRE_WEAPON4",
	"USER_FIRE_WEAPON5",
	"USER_FIRE_WEAPON6",
	"USER_FIRE_WEAPON7",
	"USER_FIRE_WEAPON8",
	"USER_FIRE_WEAPON9",
	"USER_FIRE_WEAPON10",
	"USER_FIRE_WEAPON_GROUP1",
	"USER_FIRE_WEAPON_GROUP2",
	"USER_FIRE_WEAPON_GROUP3",
	"USER_FIRE_WEAPON_GROUP4",
	"USER_FIRE_WEAPON_GROUP5",
	"USER_FIRE_WEAPON_GROUP6",
	"USER_ASSIGN_WEAPON_GROUP1",
	"USER_ASSIGN_WEAPON_GROUP2",
	"USER_ASSIGN_WEAPON_GROUP3",
	"USER_ASSIGN_WEAPON_GROUP4",
	"USER_ASSIGN_WEAPON_GROUP5",
	"USER_ASSIGN_WEAPON_GROUP6",
	"USER_REMAPPABLE_LEFT",
	"USER_REMAPPABLE_RIGHT",
	"USER_REMAPPABLE_UP",
	"USER_REMAPPABLE_DOWN",
	"USER_FIRE_FORWARD",
	"USER_LAUNCH_MISSILES",
	"USER_LAUNCH_MINES",
	"USER_LAUNCH_COUNTERMEASURES",
	"USER_AUTO_TURRET",
	"USER_LAUNCH_TORPEDOS",
	"USER_LAUNCH_CRUISE_DISRUPTORS",
	"USER_TURN",
	"USER_NEXT_OBJECT",
	"USER_PREV_OBJECT",
	"USER_EXIT_GAME",
	"USER_MANEUVER_FREE_FLIGHT",
	"USER_FIRE_WEAPONS",
	"USER_TURN_SHIP",
	"USER_GROUP_INVITE",
	"USER_TRADE_REQUEST",
	"USER_SCREEN_SHOT",
};
static constexpr unsigned int EVENT_COUNT = sizeof(eventNames) / sizeof(eventNames[0]);
static_assert(EVENT_COUNT == USER_SCREEN_SHOT + 1);

static const char defaultFile[] = "interface/KeyMap.ini";

// The version header a key file starts with.
static const char KEYMAP_VERSION[] = "KeyMap=1.1";

// A named set of commands: a [KeyMap] section.
struct KeySet
{
	std::string name;						// "nickname"
	std::list<KeyCmd*> cmds;				// "key = <a command's nickname>"
};

// The handlers' registry. Handlers register from other units' static
// constructors and unregister from their destructors (Event::Handler's
// destructor), static ones included, in any order: so the registry is made on
// first use and never destroyed.
struct EventRegistry
{
	std::multimap<int, Event::Handler*> handlers;	// the handlers of each id
	Event::Handler* currentHandler = nullptr;		// the handler that gets the keys' events first
	std::vector<Event::Handler*> handlerStack;		// the ones before it
	std::list<Event::Handler*> cancelStack;			// the handlers that take USER_STACKABLE_CANCEL, the last first
};

static EventRegistry& Registry()
{
	static EventRegistry* registry = new EventRegistry;
	return *registry;
}

static bool loaded = false;					// the default file was read
static char userFile[MAX_PATH];
static KeyMapState state;					// the event being sent

static std::list<Key> pressedKeys;			// the keys that are down, each with the modifiers it went down with
static std::list<KeyCmd> keyCmds;			// the commands
static std::list<KeySet> keySets;			// the sets
static std::list<KeySet*> activeSets;		// the sets that are on, the last one first

// The id of an event's name (USER_NONE: no such name).
static int FindEvent(const char* name)
{
	for (unsigned int i = 0; i < EVENT_COUNT; i++)
	{
		if (_stricmp(name, eventNames[i]) == 0)
			return i;
	}
	return USER_NONE;
}

static const char* GetEventName(unsigned int id)
{
	return id < EVENT_COUNT ? eventNames[id] : "USER_NONE";
}

// A key is held: a mouse button's (the first three buttons only), or one of
// the keyboard.
static bool IsKeyDown(int key)
{
	if (key < 0)
	{
		int mask = 0;
		switch (key)
		{
		case KEY_BUTTON0:
			mask = 1;
			break;
		case KEY_BUTTON1:
			mask = 2;
			break;
		case KEY_BUTTON2:
			mask = 4;
			break;
		}
		return (mouseButtons & mask) != 0;
	}
	return (GetKeyState(key) & 0x8000) != 0;
}

const char* KeyMap_GetDefaultPath()
{
	return defaultFile;
}

const char* KeyMap_GetUserPath()
{
	if (!userFile[0])
	{
		GetUserDataPath(userFile);
		strcat(userFile, "/UserKeyMap.ini");
	}
	return userFile;
}

int KeyMap_GetModifiers()
{
	int modifiers = 0;
	if (GetKeyState(VK_SHIFT) & 0x8000)
		modifiers |= KEYMOD_SHIFT;
	if (GetKeyState(VK_CONTROL) & 0x8000)
		modifiers |= KEYMOD_CONTROL;
	if (GetKeyState(VK_MENU) & 0x8000)
		modifiers |= KEYMOD_ALT;
	return modifiers;
}

KeyMapState* KeyMap_GetState()
{
	return &state;
}

// ---- Event::Handler ----------------------------------------------------------

Event::Handler::~Handler()
{
	KeyMap_RemoveHandler(this);
	remove_all();
	remove_cancel(0);
}

void Event::Handler::add(int event)
{
	Registry().handlers.insert(std::make_pair(event, this));
}

void Event::Handler::remove(int event)
{
	auto& handlers = Registry().handlers;
	auto range = handlers.equal_range(event);
	for (auto it = range.first; it != range.second;)
	{
		if (it->second == this)
			it = handlers.erase(it);
		else
			++it;
	}
}

void Event::Handler::remove_all()
{
	auto& handlers = Registry().handlers;
	for (auto it = handlers.begin(); it != handlers.end();)
	{
		if (it->second == this)
			it = handlers.erase(it);
		else
			++it;
	}
}

void Event::Handler::remove_cancel(int keep)
{
	auto& cancelStack = Registry().cancelStack;
	for (auto it = cancelStack.begin(); it != cancelStack.end();)
	{
		if (*it == this && keep == 0)
		{
			it = cancelStack.erase(it);
		}
		else
		{
			if (*it == this)
				keep--;
			++it;
		}
	}
}

void Event::Handler::add_cancel(int keep)
{
	remove_cancel(keep);
	Registry().cancelStack.push_back(this);
}

// ---- Dispatching -------------------------------------------------------------

// The event's handlers called, the last registered first, until one takes it;
// a key's event (type 1) goes to the current handler only, if there is one. A
// cancel nobody took becomes the stackable cancel of the handler on top of the
// cancel stack (taken off it).
static bool KeyMap_Dispatch(int event, int type)
{
	EventRegistry& registry = Registry();
	if (registry.handlers.empty())
		return false;

	state.event = event;

	// (The shipped code collects them in an array of 32 without a count:
	// a 33rd handler of one id is written past it.)
	std::vector<Event::Handler*> found;
	auto range = registry.handlers.equal_range(event);
	for (auto it = range.first; it != range.second; ++it)
	{
		if (type != 1 || registry.currentHandler == nullptr || registry.currentHandler == it->second)
			found.push_back(it->second);
	}

	for (auto it = found.rbegin(); it != found.rend(); ++it)
	{
		if ((*it)->handle(event))
			return true;
	}

	if (type == 1 && event == USER_CANCEL && state.down && !registry.cancelStack.empty())
	{
		Event::Handler* handler = registry.cancelStack.back();
		registry.cancelStack.pop_back();
		handler->handle(USER_STACKABLE_CANCEL);
		return true;
	}
	return false;
}

bool KeyMap_SendEvent(int event, bool keepState)
{
	if (!keepState)
	{
		memset(&state, 0, sizeof(state));
		state.modifiers = KeyMap_GetModifiers();
		state.down = true;
	}
	return KeyMap_Dispatch(event, 0);
}

// ---- Key commands ------------------------------------------------------------

bool KeyCmd::match(const Key& key, const KeyMapState& event) const
{
	if (!(state & (event.down ? KEYCMD_KEYDOWN : KEYCMD_KEYUP)))
		return false;
	if (event.repeat && !(state & KEYCMD_REPEAT))
		return false;
	if (state & KEYCMD_SHIFT_IGNORE)
		return true;
	return key.modifiers == event.modifiers;
}

bool Key::read(INI_Reader& reader)
{
	key = 0;
	modifiers = 0;

	const char* value = reader.get_value_string(0);
	if (value[0] == '"')
	{
		key = value[1];
	}
	else if (value[0] == '0')
	{
		if (sscanf(value, "%X", reinterpret_cast<unsigned int*>(&key)) != 1)
		{
			key = 0;
			return false;
		}
	}
	else
	{
		const int code = atoi(value);
		if (code < KEY_WHEEL || code >= 256)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: invalid KeyMap key value (%s)", __FILE__,
				__LINE__, value);
			return false;
		}
		key = code;
	}

	for (int i = 1; !reader.is_value_empty(i); i++)
	{
		value = reader.get_value_string(i);
		if (!value[0])
			break;
		if (_strnicmp(value, "shift", 5) == 0)
			modifiers |= KEYMOD_SHIFT;
		else if (_strnicmp(value, "control", 7) == 0)
			modifiers |= KEYMOD_CONTROL;
		else if (_strnicmp(value, "alt", 3) == 0)
			modifiers |= KEYMOD_ALT;
		else
			return false;
	}
	return true;
}

bool KeyCmd::read(INI_Reader& reader)
{
	id = USER_NONE;
	while (reader.read_value())
	{
		if (reader.is_value("nickname"))
		{
			id = FindEvent(reader.get_value_string());
			if (id == USER_NONE)
				return false;
		}
		else if (reader.is_value("ids_name"))
		{
			ids_name = static_cast<int>(reader.get_value_float(0));
		}
		else if (reader.is_value("ids_info"))
		{
			ids_info = static_cast<int>(reader.get_value_float(0));
		}
		else if (reader.is_value("state"))
		{
			int flags = 0;
			for (int i = 0; !reader.is_value_empty(i); i++)
			{
				const char* value = reader.get_value_string(i);
				if (_stricmp(value, "keydown") == 0)
					flags |= KEYCMD_KEYDOWN;
				else if (_stricmp(value, "keyup") == 0)
					flags |= KEYCMD_KEYUP;
				else if (_stricmp(value, "repeat") == 0)
					flags |= KEYCMD_REPEAT;
				else if (_stricmp(value, "shift_ignore") == 0)
					flags |= KEYCMD_SHIFT_IGNORE;
			}
			state = flags != 0 ? flags : KEYCMD_KEYDOWN;
		}
		else if (reader.is_value("key"))
		{
			Key key;
			if (key.read(reader))
				keys.push_back(key);
		}
	}
	return is_valid();
}

// A [KeyMap] section: a new set with its name and its commands.
static void ReadSet(INI_Reader& reader)
{
	keySets.push_back(KeySet());
	KeySet& set = keySets.back();
	while (reader.read_value())
	{
		if (reader.is_value("nickname"))
		{
			set.name = reader.get_value_string();
		}
		else if (reader.is_value("key"))
		{
			KeyCmd* cmd = KeyMap_FindCmd(reader.get_value_string(0));
			if (cmd != nullptr)
				set.cmds.push_back(cmd);
		}
	}
}

// The file starts with the header of this version.
static bool ReadVersion(INI_Reader& reader)
{
	return reader.read_header() && reader.is_header(KEYMAP_VERSION);
}

static KeySet* FindSet(const char* name)
{
	for (KeySet& set : keySets)
	{
		if (_stricmp(set.name.c_str(), name) == 0)
			return &set;
	}
	return nullptr;
}

// The commands and the sets of a file; the count of sets read. A [KeyCmd]
// section that names no event is dropped again. A file that does not start
// with the version's header is reported as an old version and read from its
// start all the same.
static int LoadFile(const char* name, bool throwError)
{
	int count = 0;
	char path[MAX_PATH];
	GetFileSysPath(path, name, nullptr);

	INI_Reader reader;
	if (reader.open(path, throwError))
	{
		if (!ReadVersion(reader))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: KeyMap file (%s) is an old version",
				__FILE__, __LINE__, path);
			reader.reset();
		}

		while (reader.read_header())
		{
			if (reader.is_header("KeyCmd"))
			{
				keyCmds.push_back(KeyCmd());
				if (!keyCmds.back().read(reader))
					keyCmds.pop_back();
			}
			else if (reader.is_header("KeyMap"))
			{
				count++;
				ReadSet(reader);
			}
		}
	}
	return count;
}

// The user's keys replace all the commands' keys.
unsigned int KeyMap_LoadUser(const char* name)
{
	unsigned int count = 0;
	char path[MAX_PATH];
	GetFileSysPath(path, name, nullptr);

	INI_Reader reader;
	if (!reader.open(path, false))
		return 0;
	if (!ReadVersion(reader))
		return 0;

	for (KeyCmd& cmd : keyCmds)
		cmd.keys.clear();

	while (reader.read_header())
	{
		if (!reader.is_header("KeyCmd"))
			continue;

		KeyCmd* cmd = nullptr;
		while (reader.read_value())
		{
			if (reader.is_value("nickname"))
			{
				cmd = KeyMap_FindCmd(reader.get_value_string());
			}
			else if (reader.is_value("key") && cmd != nullptr)
			{
				Key key;
				if (key.read(reader))
					cmd->keys.push_back(key);
			}
		}
		count++;
	}
	return count;
}

// The keys of the commands that have any, as a file for KeyMap_LoadUser.
bool KeyMap_SaveUser(const char* path)
{
	FILE* file = fopen(path, "w");
	if (file == nullptr)
		return false;

	fputs(PRODUCT_KEYMAP_HEADER, file);
	fprintf(file, "\n[%s]\n", KEYMAP_VERSION);
	for (const KeyCmd& cmd : keyCmds)
	{
		if (cmd.keys.empty() || cmd.id == USER_NONE)
			continue;

		fprintf(file, "\n[KeyCmd]\n");
		fprintf(file, "nickname = %s\n", GetEventName(cmd.id));
		for (const Key& key : cmd.keys)
		{
			fprintf(file, "key = %d", key.key);
			if (key.modifiers & KEYMOD_SHIFT)
				fputs(",SHIFT", file);
			if (key.modifiers & KEYMOD_CONTROL)
				fputs(",CONTROL", file);
			if (key.modifiers & KEYMOD_ALT)
				fputs(",ALT", file);
			fputs("\n", file);
		}
	}
	fclose(file);
	return true;
}

// A set by its name. The files are read first, once: the default file, then
// the user's if the default file gave a set.
static KeySet* GetSet(const char* name)
{
	if (!loaded)
	{
		loaded = true;
		if (LoadFile(defaultFile, true))
			KeyMap_LoadUser(KeyMap_GetUserPath());
	}
	return FindSet(name);
}

bool KeyMap_ActivateMap(const char* name)
{
	KeySet* set = GetSet(name);
	if (set == nullptr)
	{
		MessageBoxA(NULL, "Invalid accelerator", "Error:", MB_OK);
		return false;
	}

	for (KeySet* active : activeSets)
	{
		if (active == set)
			return true;
	}
	activeSets.push_front(set);
	return true;
}

void KeyMap_DeactivateMap(const char* name)
{
	if (activeSets.empty())
		return;

	KeySet* set = GetSet(name);
	if (set == nullptr)
	{
		MessageBoxA(NULL, "Invalid accelerator", "Error:", MB_OK);
		return;
	}

	for (auto it = activeSets.begin(); it != activeSets.end(); ++it)
	{
		if (*it == set)
		{
			activeSets.erase(it);
			return;
		}
	}
}

// The commands of the event's key in the sets that are on, until a handler
// takes one.
static bool DispatchKey(int type)
{
	if (state.key == 0)
		return false;

	for (KeySet* set : activeSets)
	{
		for (KeyCmd* cmd : set->cmds)
		{
			for (const Key& key : cmd->keys)
			{
				if (key.key == state.key && cmd->match(key, state) && KeyMap_Dispatch(cmd->id, type))
					return true;
			}
		}
	}
	return false;
}

// A mouse button or the wheel: its own event first, then the commands of its
// key.
bool KeyMap_MouseEvent(const KeyMapState* event)
{
	int id = USER_NONE;
	switch (event->key)
	{
	case KEY_BUTTON0:
		id = USER_BUTTON0;
		break;
	case KEY_BUTTON1:
		id = USER_BUTTON1;
		break;
	case KEY_BUTTON2:
		id = USER_BUTTON2;
		break;
	case KEY_BUTTON3:
		id = USER_BUTTON3;
		break;
	case KEY_BUTTON4:
		id = USER_BUTTON4;
		break;
	case KEY_BUTTON5:
		id = USER_BUTTON5;
		break;
	case KEY_BUTTON6:
		id = USER_BUTTON6;
		break;
	case KEY_BUTTON7:
		id = USER_BUTTON7;
		break;
	case KEY_WHEEL:
		id = USER_WHEEL;
		break;
	}

	state = *event;
	state.message = 0;
	state.wParam = 0;
	state.lParam = 0;
	state.modifiers = KeyMap_GetModifiers();
	if (KeyMap_Dispatch(id, 2))
		return true;
	return DispatchKey(2);
}

// A key or character message of the game's window: USER_KEY / USER_CHAR
// first, then the commands of the key. The keys that are down are remembered
// with the modifiers held when they went down: a key that goes up is given
// those again for its commands.
bool KeyMap_KeyMessage(UINT message, WPARAM wParam, LPARAM lParam)
{
	int event;
	state.repeat = false;
	switch (message)
	{
	case WM_KEYDOWN:
	case WM_SYSKEYDOWN:
		state.key = wParam;
		state.repeat = (lParam & 0x40000000) != 0;	// the key was down already
		event = USER_KEY;
		state.down = true;
		break;
	case WM_KEYUP:
	case WM_SYSKEYUP:
		state.key = wParam;
		state.down = false;
		state.repeat = (lParam & 0xF0000000) == 0x40000000;
		event = USER_KEY;
		break;
	case WM_CHAR:
		state.key = 0;
		event = USER_CHAR;
		state.down = true;
		break;
	default:
		return false;
	}

	state.message = message;
	state.wParam = wParam;
	state.lParam = lParam;
	state.modifiers = KeyMap_GetModifiers();
	if (KeyMap_Dispatch(event, 1))
		return true;

	if (state.key != 0)
	{
		bool restore = false;
		const int modifiers = state.modifiers;
		if (event == USER_KEY && state.key != VK_SHIFT && state.key != VK_CONTROL && state.key != VK_MENU &&
			!state.repeat)
		{
			if (state.down)
			{
				pressedKeys.push_back(Key(state.key, modifiers));
			}
			else
			{
				for (auto it = pressedKeys.begin(); it != pressedKeys.end();)
				{
					if (it->key == state.key)
					{
						state.modifiers = it->modifiers;
						it = pressedKeys.erase(it);
						restore = true;
					}
					else
					{
						++it;
					}
				}
			}
		}

		if (DispatchKey(1))
			return true;

		if (restore)
			state.modifiers = modifiers;
	}

	return event == USER_KEY && wParam == VK_MENU;
}

// ---- The handler stack -------------------------------------------------------

void KeyMap_PushHandler(Event::Handler* handler)
{
	EventRegistry& registry = Registry();
	if (registry.currentHandler != nullptr)
		registry.handlerStack.push_back(registry.currentHandler);
	registry.currentHandler = handler;
}

void KeyMap_RemoveHandler(Event::Handler* handler)
{
	EventRegistry& registry = Registry();
	if (registry.currentHandler == handler)
	{
		if (registry.handlerStack.empty())
		{
			registry.currentHandler = nullptr;
			return;
		}
		registry.currentHandler = registry.handlerStack.back();
		registry.handlerStack.pop_back();
		return;
	}

	for (auto it = registry.handlerStack.begin(); it != registry.handlerStack.end(); ++it)
	{
		if (*it == handler)
		{
			registry.handlerStack.erase(it);
			break;
		}
	}
}

Event::Handler* KeyMap_GetHandler()
{
	return Registry().currentHandler;
}

// ---- Bindings ----------------------------------------------------------------

// The index-th key of a command's keys.
static bool GetBinding(const KeyCmd& cmd, KeyBinding* binding, unsigned int index)
{
	binding->id = cmd.id;
	if (index >= cmd.keys.size())
		return false;
	binding->key = cmd.keys[index].key;
	binding->modifiers = cmd.keys[index].modifiers;
	return true;
}

bool KeyMap_FindBinding(int id, KeyBinding* binding)
{
	for (KeySet* set : activeSets)
	{
		for (KeyCmd* cmd : set->cmds)
		{
			if (cmd->id == id && GetBinding(*cmd, binding, 0))
				return true;
		}
	}
	return false;
}

// The index-th key of a command.
static bool GetCmdBinding(int id, KeyBinding* binding, unsigned int index)
{
	for (const KeyCmd& cmd : keyCmds)
	{
		if (cmd.id == id && GetBinding(cmd, binding, index))
			return true;
	}
	return false;
}

bool KeyMap_GetKey(int id, KeyBinding* binding)
{
	return GetCmdBinding(id, binding, 0);
}

bool KeyMap_GetAltKey(int id, KeyBinding* binding)
{
	return GetCmdBinding(id, binding, 1);
}

KeyCmd* KeyMap_FindCmd(int id)
{
	for (KeyCmd& cmd : keyCmds)
	{
		if (cmd.id == id)
			return &cmd;
	}
	return nullptr;
}

KeyCmd* KeyMap_FindCmd(const char* name)
{
	return KeyMap_FindCmd(FindEvent(name));
}

// The modifier's name behind the text in the buffer: Windows' name, then
// " + " if there is room, or its string resource.
static void AddModifierName(wchar_t* buffer, int size, int virtualKey, unsigned int ids)
{
	const int length = wcslen(buffer);
	const unsigned int scan = MapVirtualKeyA(virtualKey, 0) << 16;
	if (!GetKeyNameTextW(scan, buffer + length, size - length))
		LoadResourceString(resourceModule, ids, buffer + length, size - length);
	else if (wcslen(buffer) + 3 < static_cast<unsigned int>(size))
		wcscat(buffer, L" + ");
}

// The key's own name (Windows' name of the scan code, the extended one for
// the navigation keys) or the mouse button's string, after its modifiers'
// names.
void KeyMap_GetKeyName(const KeyBinding* binding, wchar_t* buffer, int size)
{
	const unsigned int IDS_UNKNOWN_KEY = 942;

	if (static_cast<unsigned int>(binding->key) > 256)
	{
		unsigned int ids;
		switch (binding->key)
		{
		case KEY_BUTTON0:
			ids = 934;
			break;
		case KEY_BUTTON1:
			ids = 935;
			break;
		case KEY_BUTTON2:
			ids = 936;
			break;
		case KEY_BUTTON3:
			ids = 937;
			break;
		case KEY_BUTTON4:
			ids = 938;
			break;
		case KEY_BUTTON5:
			ids = 939;
			break;
		case KEY_BUTTON6:
			ids = 940;
			break;
		case KEY_BUTTON7:
			ids = 941;
			break;
		case KEY_WHEEL:
			ids = 1258;
			break;
		default:
			ids = IDS_UNKNOWN_KEY;
			break;
		}
		LoadResourceString(resourceModule, ids, buffer, size);
	}
	else
	{
		unsigned int scan = MapVirtualKeyA(binding->key, 0) << 16;
		const bool extended = binding->key == VK_UP || binding->key == VK_END || binding->key == VK_HOME ||
			binding->key == VK_LEFT || binding->key == VK_RIGHT || binding->key == VK_DOWN ||
			binding->key == VK_INSERT || binding->key == VK_DELETE || binding->key == VK_PRIOR ||
			binding->key == VK_NEXT;
		if (scan != 0 && (extended || !GetKeyNameTextW(scan, buffer, size)))
		{
			scan |= 0x1000000;
			if (!GetKeyNameTextW(scan, buffer, size))
				scan = 0;
		}
		if (scan == 0)
			LoadResourceString(resourceModule, IDS_UNKNOWN_KEY, buffer, size);
	}

	if (binding->modifiers == 0)
		return;

	const std::wstring name = buffer;
	buffer[0] = 0;
	if (binding->modifiers & KEYMOD_SHIFT)
		AddModifierName(buffer, size, VK_SHIFT, 1259);
	if (binding->modifiers & KEYMOD_CONTROL)
		AddModifierName(buffer, size, VK_CONTROL, 1260);
	if (binding->modifiers & KEYMOD_ALT)
		AddModifierName(buffer, size, VK_MENU, 1261);

	if (wcslen(buffer) + name.size() < static_cast<unsigned int>(size))
		wcscat(buffer, name.c_str());
	else
		LoadResourceString(resourceModule, IDS_UNKNOWN_KEY, buffer, size);
}

bool KeyMap_SetKey(int id, int key, int modifiers, int oldKey, int oldModifiers)
{
	KeyCmd* cmd = KeyMap_FindCmd(id);
	if (cmd == nullptr)
		return false;

	const Key old(oldKey, oldModifiers);
	for (auto it = cmd->keys.begin(); it != cmd->keys.end(); ++it)
	{
		if (*it == old)
		{
			if (key == 0)
				cmd->keys.erase(it);
			else
				*it = Key(key, modifiers);
			return true;
		}
	}

	if (cmd->keys.size() < 2 && key != 0)
		cmd->keys.push_back(Key(key, modifiers));
	return false;
}

bool KeyMap_IsCmdKeyDown(int id)
{
	KeyCmd* cmd = KeyMap_FindCmd(id);
	if (cmd == nullptr)
		return false;

	for (const Key& key : cmd->keys)
	{
		if ((KeyMap_GetModifiers() & key.modifiers) == key.modifiers && IsKeyDown(key.key))
			return true;
	}
	return false;
}
