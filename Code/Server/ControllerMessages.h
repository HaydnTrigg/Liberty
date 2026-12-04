#pragma once

#ifndef CONTROLLERMESSAGES_H
#define CONTROLLERMESSAGES_H

#include <stdio.h>

#include <x86math/3dMath.h>

class INI_Reader;

/*
 * ControllerMessages.h
 *
 * What the server tells the controllers (the content DLLs) through
 * pub::Controller::_SendMessage: the message numbers and the data of the
 * ship requests. Server.dll sends them, Content.dll receives them. The
 * damage message is in Space/SpaceMessages.h.
 */

// The message numbers.
enum ControllerMessage
{
	CONTROLLER_MSG_PLAYER_CHANGED = 0x00,		// a player's equipment, cargo or money changed (client id)
	CONTROLLER_MSG_BASE_ENTER = 0x01,			// a player docked at a base (base, client)
	CONTROLLER_MSG_BASE_EXIT = 0x02,			// a player undocks (base, client)
	CONTROLLER_MSG_SCAN_CARGO = 0x03,			// (scanner, target)
	CONTROLLER_MSG_WRITE_SAVE = 0x04,			// a player's save game is written (client, its FILE)
	CONTROLLER_MSG_CHARACTER_LOADED = 0x05,		// a character was selected (client, INI_Reader of its file)
	CONTROLLER_MSG_PLAYER_LAUNCH = 0x06,		// a player launches (client, base)
	CONTROLLER_MSG_LOGIN = 0x07,				// a client logged in (its id)
	CONTROLLER_MSG_LOGOUT = 0x08,				// a client logged out or left its character (its id)
	CONTROLLER_MSG_GROUP_MEMBER_REMOVED = 0x09,	// a client left its group (its id)
	CONTROLLER_MSG_GROUP_MEMBER_ADDED = 0x0A,	// a client joined a group (its id)
	CONTROLLER_MSG_COMM_COMPLETE = 0x0B,
	CONTROLLER_MSG_DESTROYED = 0x0C,			// a controller is destroyed (its id)
	CONTROLLER_MSG_DAMAGE = 0x0D,				// an object took damage (Space/SpaceMessages.h)
	CONTROLLER_MSG_DOCK_CANCEL = 0x10,
	CONTROLLER_MSG_JUMP_OUT = 0x11,				// a ship went into a jump gate or hole
	CONTROLLER_MSG_DOCK_REQUEST = 0x12,
	CONTROLLER_MSG_EQUIPMENT_LOOT = 0x13,		// equipment shot off may become loot
	CONTROLLER_MSG_LANE_REQUEST = 0x14,
	CONTROLLER_MSG_LANE_CANCEL = 0x15,
	CONTROLLER_MSG_TRADELANE_ENTER = 0x16,
	CONTROLLER_MSG_TRADELANE_LEAVE = 0x17,
	CONTROLLER_MSG_TRACTORED = 0x18,			// loot was tractored in
	CONTROLLER_MSG_FORMATION_REQUEST = 0x19,
	CONTROLLER_MSG_FORMATION_CANCEL = 0x1A,
	CONTROLLER_MSG_GF_OBJ_SELECTED = 0x1B,		// an object was selected in a base (object, client)
	CONTROLLER_MSG_GF_GOOD_BUY = 0x1C,			// a player buys a good in a base (the request, client)
	CONTROLLER_MSG_GF_GOOD_SELL = 0x1D,			// ... sells one
	CONTROLLER_MSG_GF_GOOD_VAPORIZED = 0x1E,	// ... a good is gone
	CONTROLLER_MSG_HAIL = 0x1F,
	CONTROLLER_MSG_HEARTBEAT = 0x20,			// the time since the last heartbeat (a float)
	CONTROLLER_MSG_INTERFACE_ITEM_USED = 0x21,
	CONTROLLER_MSG_RTC_DONE = 0x22,				// a real-time cutscene ended
	CONTROLLER_MSG_JETTISON = 0x23,				// cargo is jettisoned
	CONTROLLER_MSG_ABORT_MISSION = 0x24,		// (client, mission)
	CONTROLLER_MSG_SHIP_JUMPED = 0x25,			// a ship is through a jump gate or hole
	CONTROLLER_MSG_JUMP_IN_COMPLETE = 0x26,
	CONTROLLER_MSG_DOCKED = 0x27,				// a ship reached a dock: it landed or moored
	CONTROLLER_MSG_LAUNCH_COMPLETE = 0x28,
	CONTROLLER_MSG_LOCATION_ENTER = 0x29,		// a player came into a room of the base (room, client)
	CONTROLLER_MSG_LOCATION_EXIT = 0x2A,		// a player leaves the room (room, client)
	CONTROLLER_MSG_LOOT_CREATED = 0x2B,
	CONTROLLER_MSG_MISSION_RESPONSE = 0x2C,
	CONTROLLER_MSG_PHANTOM_ENTER = 0x2D,		// pub::Phantom's listeners
	CONTROLLER_MSG_PHANTOM_LEAVE = 0x2E,
	CONTROLLER_MSG_MANEUVER = 0x2F,
	CONTROLLER_MSG_POPUP_DIALOG = 0x30,			// the button a player chose (client, button)
	CONTROLLER_MSG_BEST_PATH = 0x31,
	CONTROLLER_MSG_FREE_TERMINAL = 0x32,		// which dock a player launches from (pub::ReportFreeTerminal)
	CONTROLLER_MSG_PLAYER_STATS = 0x33,
	CONTROLLER_MSG_SHIP_CHANGED = 0x35,			// a player's ship archetype was set (client id)
	CONTROLLER_MSG_PLAYER_LAUNCHED = 0x36,
	CONTROLLER_MSG_PLAYER_SHIP_DESTROYED = 0x37,
	CONTROLLER_MSG_DEATH_FUSE = 0x38,			// may an object burn a death fuse (the controller sets its time)
	CONTROLLER_MSG_OBJECT_DESTROYED = 0x39,
	CONTROLLER_MSG_SYSTEM_EXIT = 0x3A,			// a player leaves a star system
	CONTROLLER_MSG_SYSTEM_ENTER = 0x3B,			// a player comes into a star system
	CONTROLLER_MSG_CHARACTER_SELECTED = CONTROLLER_MSG_SYSTEM_ENTER,	// (the character's system)
	CONTROLLER_MSG_SYSTEM_LOADED = 0x3C,		// a star system's objects are loaded (its id)
	CONTROLLER_MSG_SYSTEM_UNLOADED = 0x3D,
	CONTROLLER_MSG_TIMER_EXPIRED = 0x3E,		// pub::SetTimer's data
	CONTROLLER_MSG_TRADE_RESPONSE = 0x3F,
	CONTROLLER_MSG_LOAD_GAME = 0x40,			// a save game is loaded (its INI_Reader)
	CONTROLLER_MSG_SAVE_GAME = 0x41,			// a save game is written (its FILE)
};

// The data of the ship messages.
struct ShipRequestMessage					// dock / formation / lane cancel, formation request
{
	unsigned int ship;
	unsigned int target;
	unsigned int system;					// dock cancel: request_cancel's parameter
};

struct DockRequestMessage
{
	unsigned int ship;
	unsigned int target;
	unsigned int system;
	bool unknown0C;							// request_event's parameter was 1 (Content: the reservation's unknown20)
};

struct LaneRequestMessage
{
	unsigned int ship;
	unsigned int target;
	unsigned int param;
	unsigned int system;
};

// CONTROLLER_MSG_WRITE_SAVE: a player's save game is written (the FILE is
// the one the server writes it with).
struct WriteSaveMessage
{
	unsigned int client;
	FILE* file;
};

// CONTROLLER_MSG_CHARACTER_LOADED: a character was selected; its file.
struct CharacterLoadedMessage
{
	unsigned int client;
	INI_Reader* ini;
};

// CONTROLLER_MSG_BEST_PATH: a client's navigation map asks for the best path
// from a point of one system to a point of another ('id' goes back with the
// answer, pub::Player::ReturnBestPath).
struct BestPathMessage
{
	unsigned int client;
	unsigned int id;
	unsigned int fromSystem;
	Vector from;
	Vector to;
	unsigned int toSystem;
};

struct JettisonMessage
{
	unsigned int ship;
	unsigned short id;
	unsigned int good;
	unsigned int count;
};

// CONTROLLER_MSG_PLAYER_LAUNCH: a player launches from a base.
struct PlayerLaunchMessage
{
	unsigned int client;
	unsigned int base;
};

// CONTROLLER_MSG_PLAYER_LAUNCHED: a player's ship is in space (the dock it
// left: 0 when it did not launch from one).
struct PlayerLaunchedMessage
{
	unsigned int system;
	unsigned int client;
	unsigned int dockObject;
	int dockIndex;
};

// CONTROLLER_MSG_MANEUVER: a player's ship starts a maneuver.
struct ManeuverMessage
{
	unsigned int client;
	unsigned int ship;
	unsigned int maneuver;
};

// CONTROLLER_MSG_FREE_TERMINAL: which terminal of a dock object a player
// launches from; a controller answers with pub::ReportFreeTerminal.
struct FreeTerminalMessage
{
	unsigned int client;
	unsigned int object;
};

// CONTROLLER_MSG_COMM_COMPLETE: IServer::CommComplete's arguments (arg1 the
// speaker, arg3 the comm line; Content's missions read them so).
struct CommCompleteMessage
{
	unsigned int arg2;
	unsigned int system;					// the system of arg2, or of arg1 (0: neither found)
	unsigned int arg1;
	unsigned int arg3;
	int result;								// CommResult (0: the line was said)
};

// CONTROLLER_MSG_HAIL: IServer::Hail's arguments (the player's ship that
// hails, its target, the system).
struct HailMessage
{
	unsigned int ship;
	unsigned int target;
	unsigned int system;
};

// CONTROLLER_MSG_PHANTOM_ENTER / _LEAVE: an object came into / left a phantom.
struct PhantomMessage
{
	unsigned int object;
	uintptr_t phantom;						// pub::Phantom::Create's handle
	unsigned int system;
};

// CONTROLLER_MSG_DEATH_FUSE: may an object burn its death fuse. The
// controller sets the time the fuse burns (0: none), e.g. the length of the
// line its pilot says.
struct DeathFuseMessage
{
	unsigned int system;
	unsigned int object;
	unsigned int type;
	float time;
};

// CONTROLLER_MSG_PLAYER_SHIP_DESTROYED.
struct ShipDestroyedMessage
{
	unsigned int system;
	unsigned int client;
	unsigned int unknown08;
	unsigned int unknown0C;
};

// CONTROLLER_MSG_DOCKED: a ship reached a dock; the host it docked with
// if that is not a base's.
struct DockedMessage
{
	unsigned int ship;
	unsigned int target;
	unsigned int host;
	bool landed;
};

// CONTROLLER_MSG_JUMP_OUT.
struct JumpOutMessage
{
	unsigned int ship;
	unsigned int gate;
	unsigned int system;
};

// CONTROLLER_MSG_LOOT_CREATED.
struct LootCreatedMessage
{
	unsigned int id;
	unsigned int owner;
	unsigned int good;
	unsigned int units;
};

// CONTROLLER_MSG_TRADELANE_ENTER / _LEAVE.
struct TradelaneMessage
{
	unsigned int ship;
	unsigned int ring1;
	unsigned int ring2;
	unsigned int system;
};

// CONTROLLER_MSG_TRACTORED.
struct TractoredMessage
{
	unsigned int loot;
	unsigned int ship;
	unsigned short id;					// the cargo it became
	unsigned int good;
	unsigned int count;
};

// CONTROLLER_MSG_BASE_ENTER / _EXIT, _LOCATION_ENTER / _EXIT and
// _GF_OBJ_SELECTED: the base, room or selected object, then the player.
struct ControllerArgs
{
	unsigned int id;
	unsigned int client;
};

// CONTROLLER_MSG_INTERFACE_ITEM_USED, _RTC_DONE and _ABORT_MISSION: the two
// arguments of the IServer call (an rtc's scene is arg2; an abort's client is
// arg1).
struct ControllerArgPair
{
	unsigned int arg1;
	unsigned int arg2;
};

// CONTROLLER_MSG_MISSION_RESPONSE: a player's answer to an offer of a
// character (type 1, 'id' its handle) or of the mission vendor (type 2, 'id'
// the offer's number). Content's BaseSupport passes it on to the mission
// controller it creates.
struct MissionResponseMessage
{
	unsigned int id;
	unsigned long type;
	bool accepted;
	unsigned int client;
};

struct ShipEventMessage					// jump in / launch complete
{
	unsigned int param;
	unsigned int ship;
};

#endif // CONTROLLERMESSAGES_H
