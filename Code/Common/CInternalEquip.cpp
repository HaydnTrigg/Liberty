#include <DALib/DALib.h>
#include <EngBase/AnimTypes.h>
#include <EngBase/IAnim.h>

#include "AnimDB.h"
#include "Archetype.h"
#include "CEInternalFX.h"
#include "CEPower.h"
#include "CERepairDroid.h"
#include "CEScanner.h"
#include "CETradeLaneEquip.h"
#include "CEqObj.h"
#include "CEquipManager.h"
#include "CEquipTraverser.h"
#include "CInternalEquip.h"
#include "CShip.h"
#include "CSolar.h"
#include "EquipDesc.h"
#include "IObjRW.h"

/*
 * CInternalEquip.cpp
 *
 * Equipment inside its owner (CInternalEquip) and the simple kinds of it:
 * power plants, scanners, repair droids, trade lane equipment and internal
 * effects.
 */

namespace
{
	// The object types a scanner looks for, and those a solar that is part of
	// the system does not look for.
	const unsigned int SCANNED_TYPES = 0x357FFDFF;
	const unsigned int STATIC_SOLAR_SCANNED_TYPES = 0xDFFF0200;
}

CInternalEquip::CInternalEquip(unsigned int type, CEqObj* owner, unsigned short id, const Archetype::Equipment* archetype,
	bool temporary) : CEquip(type, owner, id, archetype, temporary)
{
}

CInternalEquip::~CInternalEquip()
{
}

bool CInternalEquip::GetEquipDesc(EquipDesc& desc) const
{
	const bool result = CEquip::GetEquipDesc(desc);
	desc.make_internal();
	return result;
}

CInternalEquip* CInternalEquip::cast(CEquip* equip)
{
	if (equip != nullptr && (equip->GetType() & INTERNAL_TYPES) != 0)
	{
		return static_cast<CInternalEquip*>(equip);
	}
	return nullptr;
}

const CInternalEquip* CInternalEquip::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

// A power plant is switched on from the start.
CEPower::CEPower(CEqObj* owner, unsigned short id, const Archetype::Power* archetype, bool temporary) :
	CInternalEquip(POWER_TYPE, owner, id, archetype, temporary)
{
	Activate(true);
}

CEPower::~CEPower()
{
	Destroy();
}

// A functioning power plant recharges the owner's power (and a ship's thrust
// power) up to the maxima.
bool CEPower::Update(float delta, unsigned int flags)
{
	if (IsFunctioning())
	{
		const float power = GetChargeRate() * delta + owner->get_power();
		owner->set_power(power < owner->get_max_power() ? power : owner->get_max_power());

		CShip* const ship = CShip::cast(owner);
		if (ship != nullptr)
		{
			const float thrust = GetThrustChargeRate() * delta + ship->get_thrust_power();
			ship->set_thrust_power(thrust < ship->get_max_thrust_power() ? thrust : ship->get_max_thrust_power());
		}
	}
	return CInternalEquip::Update(delta, flags);
}

// A scanner is switched on from the start.
CEScanner::CEScanner(CEqObj* owner, unsigned short id, const Archetype::Scanner* archetype, bool temporary) :
	CInternalEquip(SCANNER_TYPE, owner, id, archetype, temporary), scannedTypes(0)
{
	Activate(true);
}

CEScanner::~CEScanner()
{
	Destroy();
}

const Archetype::Scanner* CEScanner::ScannerArch() const
{
	return static_cast<const Archetype::Scanner*>(archetype);
}

CEScanner* CEScanner::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == SCANNER_TYPE)
	{
		return static_cast<CEScanner*>(equip);
	}
	return nullptr;
}

const CEScanner* CEScanner::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

// The objects of those types in radar range that are not in the list yet are
// added (a solar that is part of the system does not scan for some types).
void CEScanner::scan_for_types(unsigned int types)
{
	if (IsFunctioning() && owner->get_object_database() != nullptr)
	{
		const CSolar* const solar = CSolar::cast(owner);
		if (solar != nullptr && !solar->dynamic)
		{
			types &= STATIC_SOLAR_SCANNED_TYPES;
		}
		types &= ~scannedTypes;
		scanList.add_in_range(owner->get_position(), GetRadarRange(), owner->get_object_database(), types, this);
		scannedTypes |= types;
	}
}

void CEScanner::clear_cache()
{
	scanList.reset();
	scannedTypes = 0;
}

// The list is made anew on each update.
bool CEScanner::Update(float delta, unsigned int flags)
{
	clear_cache();
	if (IsFunctioning() && (flags & CObject::NO_SCANNER) == 0)
	{
		scan_for_types(SCANNED_TYPES);
	}
	return CInternalEquip::Update(delta, flags);
}

// The scan list's filter: not the owner itself, only targetable objects,
// and one that interferes more than the owner only within the range its
// interference leaves.
bool CEScanner::add_obj(IObjRW* obj)
{
	if (obj->get_id() == owner->get_id())
	{
		return false;
	}
	if (!obj->is_targetable())
	{
		return false;
	}
	const float interference = obj->get_scanner_interference();
	if (owner->get_scanner_interference() < interference)
	{
		const float range = (1.0f - interference) * ScannerArch()->range;
		if ((obj->get_position() - owner->get_position()).magnitude_squared() > range * range)
		{
			return false;
		}
	}
	return true;
}

float CEScanner::GetRadarRange() const
{
	return (1.0f - owner->get_scanner_interference()) * ScannerArch()->range;
}

float CEScanner::GetCargoScanRange() const
{
	return (1.0f - owner->get_scanner_interference()) * ScannerArch()->cargoScanRange;
}

// The target's equipment and cargo are listed when it lies in cargo scan
// range (the stronger of the two objects' scanner interferences shortens it)
// and the owner has the power; each scan draws the scanner's power usage.
CEScanner::ScanResult CEScanner::ScanCargo(CEqObj* target)
{
	scannedCargo.clear();
	if (target == nullptr)
	{
		return SCAN_NO_TARGET;
	}

	const float target_interference = target->get_scanner_interference();
	const float own_interference = owner->get_scanner_interference();
	const float interference = target_interference > own_interference ? target_interference : own_interference;
	const float range = (1.0f - interference) * ScannerArch()->cargoScanRange;
	if ((target->get_position() - owner->get_position()).magnitude_squared() > range * range)
	{
		return SCAN_OUT_OF_RANGE;
	}

	const float usage = ScannerArch()->powerUsage;
	const float power = owner->get_power();
	if (usage > power)
	{
		return SCAN_NO_POWER;
	}
	owner->set_power(power - usage);

	CEquipTraverser traverser(-1);
	CEquipManager& equipment = target->equipManager;
	for (CEquip* equip = equipment.Traverse(traverser); equip != nullptr; equip = equipment.Traverse(traverser))
	{
		EquipDesc desc;
		if (equip->GetEquipDesc(desc))
		{
			scannedCargo.push_back(desc);
		}
	}
	return SCAN_OK;
}

CERepairDroid::CERepairDroid(CEqObj* owner, unsigned short id, const Archetype::RepairDroid* archetype, bool temporary) :
	CInternalEquip(REPAIR_DROID_TYPE, owner, id, archetype, temporary)
{
}

CERepairDroid::~CERepairDroid()
{
	Destroy();
}

const Archetype::RepairDroid* CERepairDroid::RepairDroidArch() const
{
	return static_cast<const Archetype::RepairDroid*>(archetype);
}

// A droid without hit points is switched off.
void CERepairDroid::SetHitPoints(float hit_pts)
{
	hit_points = hit_pts;
	if (hit_pts <= 0.0f)
	{
		Activate(false);
	}
}

CERepairDroid* CERepairDroid::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == REPAIR_DROID_TYPE)
	{
		return static_cast<CERepairDroid*>(equip);
	}
	return nullptr;
}

const CERepairDroid* CERepairDroid::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

const Archetype::TradeLaneEquip* CETradeLaneEquip::TradeLaneArch() const
{
	return static_cast<const Archetype::TradeLaneEquip*>(archetype);
}

CETradeLaneEquip* CETradeLaneEquip::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == TRADE_LANE_EQUIP_TYPE)
	{
		return static_cast<CETradeLaneEquip*>(equip);
	}
	return nullptr;
}

const CETradeLaneEquip* CETradeLaneEquip::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

// The archetype's use_animation loops on the owner from the start.
CEInternalFX::CEInternalFX(CEqObj* owner, unsigned short id, const Archetype::InternalFXEquip* archetype, bool temporary) :
	CInternalEquip(INTERNAL_FX_TYPE, owner, id, archetype, temporary)
{
	const char* const animation = archetype->useAnimation.value;
	if (*animation != '\0')
	{
		effect.handle = DALib::Anim->create_script_inst(owner->get_archetype()->get_script_index(), owner->get_index(),
			animation, 0, 0);
		if (effect.handle != -1)
		{
			DALib::Anim->script_start(effect.handle, Animation::LOOP, Animation::CUR, 1.0f, 0.0f, 1.0f, 1.0f, 0);
			AnimDB::Add(effect.handle);
		}
	}
}

CEInternalFX::~CEInternalFX()
{
	Destroy();
}

const Archetype::InternalFXEquip* CEInternalFX::InternalFXArch() const
{
	return static_cast<const Archetype::InternalFXEquip*>(archetype);
}

// The animation stops.
void CEInternalFX::Destroy()
{
	if (effect.handle != -1)
	{
		AnimDB::Rem(effect.handle);
		DALib::Anim->script_stop(effect.handle);
		DALib::Anim->release_script_inst(effect.handle);
		effect.handle = -1;
	}
	CInternalEquip::Destroy();
}

CEInternalFX* CEInternalFX::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == INTERNAL_FX_TYPE)
	{
		return static_cast<CEInternalFX*>(equip);
	}
	return nullptr;
}

const CEInternalFX* CEInternalFX::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}
