#pragma once

#ifndef INOTIFY_H
#define INOTIFY_H

/*
 * INotify.h
 *
 * What a piece of equipment or an object (CEquip, CSolar, CShip) tells the
 * object of the server or the client that goes with it
 * (CEquip::ConnectServerEquip / ConnectClientEquip): an event and its data.
 * Implemented outside Common.dll (the server's equipment objects, the
 * client); no object of the interface itself is ever made.
 */

struct __declspec(novtable) INotify
{
	enum Event
	{
		DOCK_ANIMATION = 0,				// a docking point starts opening or closing; data: a bool*, true when it opens (CEqObj)
		SYSTEM_GATE = 1,				// data: an int, the gate's state (0 opening, 1 open, 2 closing, 3 closed)
		BAY_DOORS = 2,					// data: a bool, true when they open
		EQUIP_DECAYED = 3,				// equipment destroyed by decay; data: its sub-object id
		CARGO_DECAYED = 4,				// cargo destroyed by decay; data: its sub-object id
		EQUIP_DEBRIS = 5,				// attached equipment broke off as debris; data: the CAttachedEquip
		EQUIP_DETACHED = 6,				// attached equipment was taken off; data: the CAttachedEquip
		ARCH_GROUP_DETACHED = 7,		// data: the CArchGroup, which broke off as debris
		ARCH_GROUP_VANISHED = 8,		// data: the CArchGroup, whose part is removed (gone or loot)
		ARCH_GROUP_DAMAGED = 9,			// data: the CArchGroup, which lost hit points and lives
		EQUIP_DISCONNECTING = 10,		// the equipment goes away
		EQUIP_ACTIVATED = 11,			// CEquip::Activate switched it on
		EQUIP_DEACTIVATED = 12,			// and off
		ARCH_GROUP_DESTROYED = 13,
		CRUISE_STATE = 14,				// data: an int*, 0 off, 1 disrupted, 2 charging, 3 charged (CEEngine)
		NOT_ENOUGH_POWER = 15,
		REMOVE_SHIELD_GENERATOR = 16,
		SET_SHIELD_INTERNAL = 17,
		SHIELD_OFFLINE = 18,			// the shield dropped at its offline threshold (CEShield)
		UPDATE_SHIELD_HEALTH = 19,
		TRACTOR_REFUSED = 20,			// data: the TractorFailureCode* (CETractor::AddTarget)
		TRACTOR_ARM_FAILED = 21,		// the arm's target became invalid; data: the TractorArm (its error code)
		TRACTOR_ARM_HOLDING = 23,		// the arm reached its loot; data: the TractorArm
		TRACTORED_LOOT_ARRIVED = 24,	// data: the TractorArm
		COUNTERMEASURE_AUTOFIRE = 25,
	};

	virtual void notify(Event event, void* data) = 0;
};

#endif // INOTIFY_H
