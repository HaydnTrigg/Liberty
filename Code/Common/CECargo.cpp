#include <string.h>

#include <DACOM/DACOM.h>

#include "Archetype.h"
#include "CECargo.h"
#include "CECargoPod.h"
#include "CEqObj.h"
#include "CEquipManager.h"
#include "CEquipTraverser.h"
#include "EquipDesc.h"

/*
 * CECargo.cpp
 *
 * A stack of goods in the hold or in a cargo pod.
 */

// An empty stack, switched off.
CECargo::CECargo(CEqObj* owner, unsigned short id, const Archetype::Equipment* archetype, bool temporary) :
	CInternalEquip(CARGO_TYPE, owner, id, archetype, temporary), container(nullptr), hit_points(0.0f), count(0)
{
	Activate(false);
}

CECargo::~CECargo()
{
	Destroy();
}

// The stack's health and count. Cargo that is not in the hold sits in the
// cargo pod on its hardpoint (reported when the owner has none there).
void CECargo::Init(float health, unsigned int units, const CacheString& hardpoint)
{
	hit_points = GetMaxHitPoints() * health;
	count = units;

	if (*hardpoint.get_string() == '\0' || _stricmp(hardpoint.get_string(), EquipDesc::CARGO_BAY_HP_NAME.get_string()) == 0)
	{
		return;
	}
	CEquipTraverser traverser(CARGO_POD_TYPE);
	for (CECargoPod* pod = CECargoPod::cast(owner->equipManager.Traverse(traverser)); pod != nullptr;
		pod = CECargoPod::cast(owner->equipManager.Traverse(traverser)))
	{
		if (pod->IsConnected() && _stricmp(pod->GetParentHPName().get_string(), hardpoint.get_string()) == 0)
		{
			container = pod;
			pod->FillPod(this);
			break;
		}
	}
	if (container == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s cannot find a cargo pod attached to hardpoint %s for %s.",
			__FILE__, __LINE__, IdentifyEquipment(), hardpoint.get_string(), owner->get_archetype()->archID.get_string());
	}
}

// Units added with a health (a fraction of one unit's): a damaged stack
// merges a damaged addition into its top unit; a damaged stack given whole
// units keeps its hit points.
void CECargo::AddToStack(unsigned int units, float health)
{
	if (GetRelativeHealth() < 1.0f)
	{
		if (health < 1.0f)
		{
			health += GetRelativeHealth();
			const unsigned int total = count + units;
			if (health < 1.0f)
			{
				count = total - 1;
			}
			else
			{
				count = total;
				health -= 1.0f;
			}
			SetHitPoints(GetMaxHitPoints() * health);
		}
		else
		{
			count += units;
		}
	}
	else
	{
		count += units;
		SetHitPoints(GetMaxHitPoints() * health);
	}
}

// What is left is whole.
void CECargo::RemoveFromStack(unsigned int units)
{
	if (count >= units)
	{
		count -= units;
	}
	else
	{
		count = 0;
	}
	SetHitPoints(GetMaxHitPoints());
}

void CECargo::SetCount(unsigned int units)
{
	count = units;
}

// Only commodities decay.
float CECargo::GetDecayDamagePerSecond() const
{
	if (archetype->get_class_type() == Archetype::COMMODITY)
	{
		return static_cast<const Archetype::Commodity*>(archetype)->get_decay_per_second();
	}
	return 0.0f;
}

unsigned int CECargo::GetType() const
{
	return CARGO_TYPE;
}

// An empty stack has no description; the hardpoint is its pod's, else the
// hold's.
bool CECargo::GetEquipDesc(EquipDesc& desc) const
{
	if (count == 0)
	{
		return false;
	}
	desc.set_arch_id(archetype->archID.id);
	desc.set_id(id);
	desc.set_status(hit_points / archetype->hitPoints);
	desc.set_count(count);
	desc.set_equipped(false);
	desc.set_temporary(temporary);
	if (container != nullptr)
	{
		desc.set_hardpoint(container->GetParentHPName());
	}
	else
	{
		desc.make_internal();
	}
	return true;
}

// An empty stack counts as destroyed.
bool CECargo::IsDestroyed() const
{
	if (count > 0)
	{
		return CEquip::IsDestroyed();
	}
	return true;
}

void CECargo::Destroy()
{
	if (container != nullptr)
	{
		container->EmptyPod();
	}
	CInternalEquip::Destroy();
}

float CECargo::GetHitPoints() const
{
	return hit_points;
}

void CECargo::SetHitPoints(float hit_pts)
{
	hit_points = hit_pts;
}

CECargo* CECargo::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == CARGO_TYPE)
	{
		return static_cast<CECargo*>(equip);
	}
	return nullptr;
}

const CECargo* CECargo::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}
