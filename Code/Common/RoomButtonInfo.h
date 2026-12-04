#pragma once

#ifndef ROOMBUTTONINFO_H
#define ROOMBUTTONINFO_H

#include "Common.h"

/*
 * RoomButtonInfo.h
 *
 * A hotspot of a room ([Hotspot]): its name and what it does. The strings
 * are malloc'ed; the destructor destroys. It is not copyable.
 */

// What a hotspot does (its "behavior": RoomData.cpp's names).
enum RoomButtonBehavior : int
{
	HOTSPOT_EXIT_DOOR = 1,					// ExitDoor
	HOTSPOT_NEWS_VENDOR = 2,				// NewsVendor
	HOTSPOT_MISSION_VENDOR = 3,				// MissionVendor
	HOTSPOT_LAUNCH = 4,						// Launch
	HOTSPOT_START_DEALER = 5,				// StartDealer (the commodity trader)
	HOTSPOT_FRONT_DESK = 6,					// FrontDesk
	HOTSPOT_START_SHIP_DEALER = 7,			// StartShipDealer
	HOTSPOT_START_EQUIP_DEALER = 8,			// StartEquipDealer
	HOTSPOT_MOVE_RIGHT = 9,					// MoveRight
	HOTSPOT_MOVE_LEFT = 10,					// MoveLeft
	HOTSPOT_VIRTUAL_ROOM = 11,				// VirtualRoom
	HOTSPOT_REPAIR = 12						// Repair
};

class RoomButtonInfo
{
public:
	COMMON_DEC RoomButtonInfo();
	COMMON_DEC ~RoomButtonInfo();
	RoomButtonInfo(const RoomButtonInfo&) = delete;
	RoomButtonInfo& operator=(const RoomButtonInfo&) = delete;

	COMMON_DEC void clear();
	COMMON_DEC void destroy();

	char* name;
	char* roomSwitch;					// room_switch
	char* virtualRoom;					// virtual_room
	char* setVirtualRoom;				// set_virtual_room
	int behavior;						// RoomButtonBehavior (-1 when cleared)
	unsigned int stateSend;				// state_send bits
	unsigned int stateRead;				// state_read bits
	char* stateTransitions[4];			// state_transition
};

#endif // ROOMBUTTONINFO_H
