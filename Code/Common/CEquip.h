#pragma once

#ifndef CEQUIP_H
#define CEQUIP_H

#include <x86math/3dMath.h>

#include "Common.h"
#include "INotify.h"

/*
 * CEquip.h
 *
 * A piece of equipment of a CEqObj (Common.dll): its owner, its sub-object
 * id, its archetype and its state. The objects of the server and the client
 * that go with it are told about events through INotify
 * (ConnectServerEquip / ConnectClientEquip, Notify).
 *
 * The type is one bit per concrete class; the static cast() of every
 * subclass tests it:
 *   0x00000001 CELightEquip             0x00000400 CEThruster        0x00100000 CETractor
 *   0x00000002 CEAttachedFX             0x00000800 CECargoPod        0x00200000 CERepairDroid
 *   0x00000020 CEMineDropper            0x00001000 CECloakingDevice  0x00400000 CEInternalFX
 *   0x00000040 CECounterMeasureDropper  0x00010000 CECargo           0x00800000 CETradeLaneEquip
 *   0x00000080 CEGun                    0x00020000 CEEngine          0x01000000 CEArmor
 *   0x00000100 CEShield                 0x00040000 CEPower
 *   0x00000200 CEShieldGenerator        0x00080000 CEScanner
 * CExternalEquip (0x1FE3), CAttachedEquip (0x1FE0) and CInternalEquip
 * (0x1FF0000) test the masks of their subclasses; CELauncher accepts guns,
 * mine droppers and countermeasure droppers.
 */

struct CEqObj;
struct EquipDesc;

namespace Archetype
{
	struct Equipment;
}

// The state of a piece of equipment (CEquip::GetStatus): active, destroyed
// and disabled, and more flags of the launchers (CELauncher::GetStatus:
// bits 1, 2 and 8; 4 without ammunition).
struct EquipStatus
{
	EquipStatus()
	{
		active = false;
		destroyed = false;
		disabled = false;
		flags = 0;
	}

	bool active : 1;
	bool destroyed : 1;
	bool disabled : 1;
	unsigned int flags : 29;
};

class COMMON_DEC CEquip
{
public:
	// The type bits (GetType) and the masks of the abstract classes.
	enum TypeBits : unsigned int
	{
		LIGHT_TYPE = 0x00000001,
		ATTACHED_FX_TYPE = 0x00000002,
		MINE_DROPPER_TYPE = 0x00000020,
		COUNTERMEASURE_DROPPER_TYPE = 0x00000040,
		GUN_TYPE = 0x00000080,
		SHIELD_TYPE = 0x00000100,
		SHIELD_GENERATOR_TYPE = 0x00000200,
		THRUSTER_TYPE = 0x00000400,
		CARGO_POD_TYPE = 0x00000800,
		CLOAKING_DEVICE_TYPE = 0x00001000,
		CARGO_TYPE = 0x00010000,
		ENGINE_TYPE = 0x00020000,
		POWER_TYPE = 0x00040000,
		SCANNER_TYPE = 0x00080000,
		TRACTOR_TYPE = 0x00100000,
		REPAIR_DROID_TYPE = 0x00200000,
		INTERNAL_FX_TYPE = 0x00400000,
		TRADE_LANE_EQUIP_TYPE = 0x00800000,
		ARMOR_TYPE = 0x01000000,

		LAUNCHER_TYPES = 0x000000E0,		// CELauncher
		ATTACHED_TYPES = 0x00001FE0,		// CAttachedEquip
		EXTERNAL_TYPES = 0x00001FE3,		// CExternalEquip
		INTERNAL_TYPES = 0x01FF0000,		// CInternalEquip
		PASSIVE_TYPES = 0x00C10003,			// CEquipManager's second list
	};

	unsigned short GetID() const
	{
		return id;
	}

	virtual ~CEquip();

	virtual bool IsActive() const
	{
		return active;
	}

	virtual bool IsDestroyed() const
	{
		return destroyed;
	}

	virtual bool IsFunctioning() const
	{
		return IsActive() && !IsDisabled() && !IsDestroyed();
	}

	virtual bool IsDisabled() const;

	virtual bool IsTemporary() const
	{
		return temporary;
	}

	virtual bool CanDelete() const;
	virtual void NotifyArchGroupDestroyed(unsigned short group);
	virtual bool IsLootable() const;
	virtual bool Update(float delta, unsigned int flags);
	virtual bool GetEquipDesc(EquipDesc& desc) const;
	virtual void GetStatus(EquipStatus& status) const;
	virtual bool Activate(bool on);
	virtual void Destroy();
	virtual float GetMaxHitPoints() const;
	virtual float GetHitPoints() const;
	virtual void SetHitPoints(float hit_pts);
	virtual float GetRelativeHealth() const;
	virtual bool GetConnectionPosition(Vector* position, Matrix* orientation) const;
	virtual bool EnableController();
	virtual bool DisableController();
	virtual bool IsControllerEnabled() const;

	CEquip(unsigned int type, CEqObj* owner, unsigned short id, const Archetype::Equipment* archetype, bool temporary);

	void ConnectClientEquip(INotify* notify);
	void ConnectServerEquip(INotify* notify);

	const Archetype::Equipment* EquipArch() const
	{
		return archetype;
	}

	CEqObj* GetOwner() const
	{
		return owner;
	}

	unsigned int GetType() const
	{
		return type;
	}

	// The archetype's nickname and the hardpoint, for messages.
	const char* IdentifyEquipment() const;

	void Notify(INotify::Event event, void* data);
	void NotifyDisconnecting(INotify* notify);

	static void operator delete(void* equipment);
	static void* operator new(size_t size);

protected:
	CEqObj* owner;
	unsigned short id;						// the sub-object id
	const Archetype::Equipment* archetype;
	bool active;
	bool destroyed;
	bool temporary;
	unsigned int type;						// the class bit (see above)
	INotify* server_equip;					// the server's object of the equipment
	INotify* client_equip;					// the client's

private:
	// (As shipped: leaves 'destroyed' unset.)
	CEquip() : owner(nullptr), id(SUBOBJ_ID_NONE), archetype(nullptr), active(false), temporary(false), type(0),
		server_equip(nullptr), client_equip(nullptr)
	{
	}

	CEquip& operator=(const CEquip&) = delete;
};

#endif // CEQUIP_H
