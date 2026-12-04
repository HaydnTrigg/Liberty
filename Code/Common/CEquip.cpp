#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>

#include "Archetype.h"
#include "CEqObj.h"
#include "CEquip.h"
#include "CPhysControllerEquip.h"
#include "Common.h"
#include "EquipDesc.h"

/*
 * CEquip.cpp
 *
 * The base of the equipment of a CEqObj, and the switchable physics
 * controller of the engines and thrusters (CPhysControllerEquip).
 */

CEquip::CEquip(unsigned int type, CEqObj* owner, unsigned short id, const Archetype::Equipment* archetype, bool temporary) :
	owner(owner), id(id), archetype(archetype), active(false), destroyed(false), temporary(temporary), type(type),
	server_equip(nullptr), client_equip(nullptr)
{
}

CEquip::~CEquip()
{
}

void* CEquip::operator new(size_t size)
{
	return malloc(size);
}

void CEquip::operator delete(void* equipment)
{
	free(equipment);
}

bool CEquip::IsDisabled() const
{
	return false;
}

// Destroyed equipment may go, but never that of a solar.
bool CEquip::CanDelete() const
{
	if (owner != nullptr && (owner->objectClass & CObject::CSOLAR_OBJECT) == CObject::CSOLAR_OBJECT)
	{
		return false;
	}
	return IsDestroyed();
}

void CEquip::NotifyArchGroupDestroyed(unsigned short)
{
}

// A lootable archetype that is a good.
bool CEquip::IsLootable() const
{
	if (archetype->lootable)
	{
		return Arch2Good(archetype->archID.id) != 0;
	}
	return false;
}

// False once destroyed.
bool CEquip::Update(float, unsigned int)
{
	return !IsDestroyed();
}

// What the owner's equipment list holds of it; nothing once destroyed.
bool CEquip::GetEquipDesc(EquipDesc& desc) const
{
	if (IsDestroyed())
	{
		return false;
	}
	desc.set_id(id);
	desc.set_status(GetRelativeHealth());
	desc.set_arch_id(archetype->archID.id);
	desc.set_count(1);
	desc.set_equipped(true);
	desc.set_temporary(temporary);
	return true;
}

void CEquip::GetStatus(EquipStatus& status) const
{
	status.destroyed = IsDestroyed();
	status.active = IsActive();
	status.disabled = IsDisabled();
}

// A change of state is announced; answers whether the equipment is active.
bool CEquip::Activate(bool on)
{
	if (on)
	{
		if (!active)
		{
			Notify(INotify::EQUIP_ACTIVATED, nullptr);
		}
		active = true;
	}
	else
	{
		if (active)
		{
			Notify(INotify::EQUIP_DEACTIVATED, nullptr);
		}
		active = false;
	}
	return IsActive();
}

// The data of the announcement is the sub-object id.
void CEquip::Destroy()
{
	destroyed = true;
	Notify(INotify::EQUIP_DISCONNECTING, reinterpret_cast<void*>(static_cast<uintptr_t>(GetID())));
}

float CEquip::GetMaxHitPoints() const
{
	return archetype->hitPoints;
}

float CEquip::GetHitPoints() const
{
	return GetMaxHitPoints();
}

void CEquip::SetHitPoints(float)
{
}

// 0 for equipment without hit points.
float CEquip::GetRelativeHealth() const
{
	const float max_hit_points = GetMaxHitPoints();
	if (max_hit_points != 0.0f)
	{
		return GetHitPoints() / max_hit_points;
	}
	return 0.0f;
}

bool CEquip::GetConnectionPosition(Vector*, Matrix*) const
{
	return false;
}

bool CEquip::EnableController()
{
	return false;
}

bool CEquip::DisableController()
{
	return false;
}

bool CEquip::IsControllerEnabled() const
{
	return false;
}

void CEquip::ConnectServerEquip(INotify* notify)
{
	server_equip = notify;
}

void CEquip::ConnectClientEquip(INotify* notify)
{
	client_equip = notify;
}

void CEquip::NotifyDisconnecting(INotify* notify)
{
	if (server_equip == notify)
	{
		server_equip = nullptr;
	}
	else if (client_equip == notify)
	{
		client_equip = nullptr;
	}
}

void CEquip::Notify(INotify::Event event, void* data)
{
	if (server_equip != nullptr)
	{
		server_equip->notify(event, data);
	}
	if (client_equip != nullptr)
	{
		client_equip->notify(event, data);
	}
}

// The owner's id, the sub-object id and the archetype's nickname, in one
// static buffer (a long nickname is cut short).
const char* CEquip::IdentifyEquipment() const
{
	static char buffer[64];
	snprintf(buffer, sizeof(buffer), "ID(0x%X) EQ_ID(0x%X) EQ_ARCH(%s)", owner->get_id(), GetID(), archetype->archID.get_string());
	return buffer;
}

// Registers the controller with the object once; answers whether it is
// enabled.
bool CPhysControllerEquip::ControlObject(CObject* object)
{
	if (!enabled)
	{
		enabled = true;
		PhySys::Controller::Register(this, object);
		wakeup();
	}
	return enabled;
}

bool CPhysControllerEquip::DisableController()
{
	if (enabled)
	{
		enabled = false;
		PhySys::Controller::UnRegister(this);
	}
	return enabled;
}
