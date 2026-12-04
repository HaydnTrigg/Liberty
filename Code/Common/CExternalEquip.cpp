#include <stdint.h>

#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>

#include "Archetype.h"
#include "CEAttachedFX.h"
#include "CELightEquip.h"
#include "CEqObj.h"
#include "CExternalEquip.h"
#include "Common.h"
#include "EquipDesc.h"

/*
 * CExternalEquip.cpp
 *
 * Equipment on a hardpoint of its owner (CExternalEquip), and the two kinds
 * that have no model of their own: effects (CEAttachedFX) and lights
 * (CELightEquip).
 */

CExternalEquip::CExternalEquip(unsigned int type, CEqObj* owner, unsigned short id, const Archetype::Equipment* archetype,
	bool temporary) : CEquip(type, owner, id, archetype, temporary), parent_connector(-1)
{
}

CExternalEquip::~CExternalEquip()
{
}

CExternalEquip* CExternalEquip::cast(CEquip* equip)
{
	if (equip != nullptr && (equip->GetType() & EXTERNAL_TYPES) != 0)
	{
		return static_cast<CExternalEquip*>(equip);
	}
	return nullptr;
}

const CExternalEquip* CExternalEquip::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

bool CExternalEquip::Update(float delta, unsigned int flags)
{
	return CEquip::Update(delta, flags);
}

bool CExternalEquip::GetEquipDesc(EquipDesc& desc) const
{
	const bool result = CEquip::GetEquipDesc(desc);
	desc.set_hardpoint(parent_hp_name);
	return result;
}

// Equipment that is not connected counts as destroyed.
bool CExternalEquip::IsDestroyed() const
{
	if (IsConnected())
	{
		return CEquip::IsDestroyed();
	}
	return true;
}

bool CExternalEquip::IsConnected() const
{
	return GetParentConnector(false) != -1;
}

// Mounts the equipment on the owner's hardpoint; false if the owner has none
// of that name.
bool CExternalEquip::Connect(const char* hardpoint)
{
	parent_hp_name.value = StringAlloc(hardpoint, false);
	parent_connector = GetParentConnector(true);
	if (parent_connector == -1)
	{
		Disconnect();
		return false;
	}
	return true;
}

void CExternalEquip::Disconnect()
{
	parent_connector = -1;
}

void CExternalEquip::Destroy()
{
	CEquip::Destroy();
	Disconnect();
}

// The hardpoint's position and orientation in the world (either may be
// null).
bool CExternalEquip::GetConnectionPosition(Vector* position, Matrix* orientation) const
{
	if (!IsConnected())
	{
		return false;
	}
	HardpointInfo info;
	if (!GetHardPointInfo(info))
	{
		return false;
	}
	const Transform& parent = DALib::Engine->get_transform(parent_connector);
	if (position != nullptr)
	{
		*position = parent * info.point;
	}
	if (orientation != nullptr)
	{
		*orientation = parent.get_orientation() * info.orientation;
	}
	return true;
}

// The owner's instance that carries the hardpoint: looked up when 'find' is
// set (-1 and a warning when the owner has no such hardpoint), else the one
// Connect found.
INSTANCE_INDEX CExternalEquip::GetParentConnector(bool find) const
{
	if (find)
	{
		INSTANCE_INDEX connector = -1;
		if (!FindHardpoint(owner->get_index(), parent_hp_name.get_string(), connector))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: CExternalEquip: Object (%s) missing hardpoint (%s) for item (%s)\n",
				__FILE__, __LINE__, owner->eqobjarch()->archID.get_string(), parent_hp_name.get_string(), archetype->archID.get_string());
		}
		return connector;
	}
	return parent_connector;
}

// The hardpoint's description in the archetype of the instance that carries
// it.
bool CExternalEquip::GetHardPointInfo(HardpointInfo& info) const
{
	if (GetParentConnector(false) == -1)
	{
		return false;
	}
	const ARCHETYPE_INDEX parent = DALib::Engine->get_instance_archetype(GetParentConnector(false));
	const bool result = DALib::Hardpoint->retrieve_hardpoint_info(parent, PartName(parent_hp_name.value), info);
	DALib::Engine->release_archetype(parent);
	return result;
}

// The owner's velocity while connected, else zero. False: the equipment has
// no velocity of its own.
bool CExternalEquip::GetVelocity(Vector& velocity) const
{
	velocity.zero();
	if (IsConnected())
	{
		velocity = owner->get_velocity();
	}
	return false;
}

// The position of the instance that carries the hardpoint while connected,
// else zero. False: the equipment has no mass of its own.
bool CExternalEquip::GetCenterOfMass(Vector& center) const
{
	center.zero();
	if (IsConnected())
	{
		center = DALib::Engine->get_position(GetParentConnector(false));
	}
	return false;
}

// Whether the hardpoint of connected equipment lies under a collision group
// of its owner (one that was destroyed: the equipment comes off). Effects
// and lights ask.
static bool is_under_group(const CExternalEquip* equipment, const CEqObj* owner, INSTANCE_INDEX connector, unsigned short group)
{
	if (!equipment->IsConnected())
	{
		return false;
	}
	const INSTANCE_INDEX instance = owner->sub_obj_id_to_inst(group);
	return instance != -1 && IsDescendant(instance, connector);
}

CEAttachedFX::~CEAttachedFX()
{
	Destroy();
}

const Archetype::AttachedFXEquip* CEAttachedFX::FXArch() const
{
	return static_cast<const Archetype::AttachedFXEquip*>(archetype);
}

// Off with a destroyed group, announced with the sub-object id.
void CEAttachedFX::NotifyArchGroupDestroyed(unsigned short group)
{
	if (is_under_group(this, owner, parent_connector, group))
	{
		Disconnect();
		Notify(INotify::EQUIP_DISCONNECTING, reinterpret_cast<void*>(static_cast<uintptr_t>(id)));
	}
}

CEAttachedFX* CEAttachedFX::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == ATTACHED_FX_TYPE)
	{
		return static_cast<CEAttachedFX*>(equip);
	}
	return nullptr;
}

const CEAttachedFX* CEAttachedFX::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

// A light that is always on starts switched on.
CELightEquip::CELightEquip(CEqObj* owner, unsigned short id, const Archetype::Light* archetype, bool temporary) :
	CExternalEquip(LIGHT_TYPE, owner, id, archetype, temporary)
{
	if (archetype->alwaysOn)
	{
		Activate(true);
	}
}

CELightEquip::~CELightEquip()
{
	Destroy();
}

const Archetype::Light* CELightEquip::LightArch() const
{
	return static_cast<const Archetype::Light*>(archetype);
}

// Off with a destroyed group, announced with the sub-object id.
void CELightEquip::NotifyArchGroupDestroyed(unsigned short group)
{
	if (is_under_group(this, owner, parent_connector, group))
	{
		Disconnect();
		Notify(INotify::EQUIP_DISCONNECTING, reinterpret_cast<void*>(static_cast<uintptr_t>(id)));
	}
}

CELightEquip* CELightEquip::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == LIGHT_TYPE)
	{
		return static_cast<CELightEquip*>(equip);
	}
	return nullptr;
}

const CELightEquip* CELightEquip::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}
