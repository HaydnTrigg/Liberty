#include <math.h>
#include <string.h>

#include "Archetype.h"
#include "CAttachedEquip.h"
#include "CECargo.h"
#include "CEquip.h"
#include "CEquipManager.h"
#include "CEquipTraverser.h"
#include "CExternalEquip.h"
#include "EquipDesc.h"
#include "EquipDescList.h"

/*
 * CEquipManager.cpp
 *
 * The equipment of a CEqObj and the walks over it (CEquipTraverser).
 */

namespace
{
	bool is_decaying_cargo(const CEquip* equipment)
	{
		return equipment->GetType() == CEquip::CARGO_TYPE && static_cast<const CECargo*>(equipment)->GetDecayDamagePerSecond() != 0.0f;
	}

	// What a walk visits: the equipment of the traverser's classes, the
	// destroyed equipment only if it asks for it.
	bool visits(const CEquipTraverser& traverser, const CEquip* equipment)
	{
		return equipment != nullptr && (traverser.typeMask & equipment->GetType()) != 0 &&
			(traverser.includeDestroyed || !equipment->IsDestroyed());
	}
}

CEquipTraverser::CEquipTraverser() : typeMask(-1), includeDestroyed(false), state(0)
{
}

CEquipTraverser::CEquipTraverser(int types) : typeMask(types), includeDestroyed(false), state(0)
{
}

CEquipTraverser::CEquipTraverser(int types, bool include_destroyed) : typeMask(types), includeDestroyed(include_destroyed),
	state(0)
{
}

CEquipManager::~CEquipManager()
{
	Clear();
}

// The owner is set once.
bool CEquipManager::Init(CEqObj* object)
{
	if (owner == nullptr)
	{
		owner = object;
	}
	return owner != nullptr;
}

// The cargo that decays is counted.
bool CEquipManager::AddNewEquipment(CEquip* equipment)
{
	if ((equipment->GetType() & CEquip::PASSIVE_TYPES) != 0)
	{
		others.push_back(equipment);
	}
	else
	{
		equip.push_back(equipment);
	}
	if (is_decaying_cargo(equipment))
	{
		decayingCargo++;
	}
	return true;
}

// Every piece of equipment is deleted.
void CEquipManager::Clear()
{
	Clear(others);
	Clear(equip);
	decayingCargo = 0;
}

void CEquipManager::Clear(std::list<CEquip*>& list)
{
	for (CEquip*& slot : list)
	{
		CEquip* const equipment = slot;
		slot = nullptr;
		delete equipment;
	}
	list.clear();
}

// The equipment that can go (CEquip::CanDelete) is deleted; answers how much
// went.
int CEquipManager::CleanUp()
{
	return CleanUp(others) + CleanUp(equip);
}

int CEquipManager::CleanUp(std::list<CEquip*>& list)
{
	int count = 0;
	std::list<CEquip*>::iterator it = list.begin();
	while (it != list.end())
	{
		if ((*it)->CanDelete())
		{
			CEquip* const equipment = *it;
			if (is_decaying_cargo(equipment))
			{
				decayingCargo--;
			}
			it = list.erase(it);
			delete equipment;
			count++;
		}
		else
		{
			++it;
		}
	}
	return count;
}

// The attached equipment that holds the engine instance.
unsigned short CEquipManager::InstToSubObjID(INSTANCE_INDEX instance) const
{
	if (instance == -1)
	{
		return SUBOBJ_ID_NONE;
	}
	CEquipTraverser traverser(CEquip::ATTACHED_TYPES);
	const CAttachedEquip* equipment;
	while ((equipment = static_cast<const CAttachedEquip*>(Traverse(traverser))) != nullptr)
	{
		if (equipment->IsInstOnEquip(instance))
		{
			return equipment->GetID();
		}
	}
	return SUBOBJ_ID_NONE;
}

const CEquip* CEquipManager::Traverse(CEquipTraverser& traverser) const
{
	return const_cast<CEquipManager*>(this)->Traverse(traverser);
}

// The next piece of the walk: the first list, then the second; null at the
// end (the traverser starts over then).
CEquip* CEquipManager::Traverse(CEquipTraverser& traverser)
{
	if (equip.size() == 0 && others.size() == 0)
	{
		return nullptr;
	}

	while (true)
	{
		switch (traverser.state)
		{
		case 0:
			if (equip.size() != 0 && (traverser.typeMask & ~CEquip::PASSIVE_TYPES) != 0)
			{
				traverser.state = 1;
				traverser.current = equip.begin();
				break;
			}
			traverser.state = 2;
			continue;
		case 1:
			++traverser.current;
			if (traverser.current == equip.end())
			{
				traverser.state = 2;
				continue;
			}
			break;
		case 2:
			if (others.size() != 0 && (traverser.typeMask & CEquip::PASSIVE_TYPES) != 0)
			{
				traverser.state = 3;
				traverser.current = others.begin();
				break;
			}
			traverser.state = 0;
			return nullptr;
		case 3:
			++traverser.current;
			if (traverser.current == others.end())
			{
				traverser.state = 0;
				return nullptr;
			}
			break;
		default:
			return nullptr;
		}

		CEquip* const equipment = *traverser.current;
		if (visits(traverser, equipment))
		{
			return equipment;
		}
	}
}

const CEquip* CEquipManager::ReverseTraverse(CEquipTraverser& traverser) const
{
	return const_cast<CEquipManager*>(this)->ReverseTraverse(traverser);
}

// Traverse backwards: the second list from its end, then the first.
CEquip* CEquipManager::ReverseTraverse(CEquipTraverser& traverser)
{
	if (equip.size() == 0 && others.size() == 0)
	{
		return nullptr;
	}

	while (true)
	{
		switch (traverser.state)
		{
		case 0:
			if (others.size() != 0 && (traverser.typeMask & CEquip::PASSIVE_TYPES) != 0)
			{
				traverser.state = 3;
				traverser.current = others.end();
				--traverser.current;
				break;
			}
			traverser.state = 2;
			continue;
		case 3:
			if (traverser.current == others.begin())
			{
				traverser.state = 2;
				continue;
			}
			--traverser.current;
			break;
		case 2:
			if (equip.size() != 0 && (traverser.typeMask & ~CEquip::PASSIVE_TYPES) != 0)
			{
				traverser.state = 1;
				traverser.current = equip.end();
				--traverser.current;
				break;
			}
			traverser.state = 0;
			return nullptr;
		case 1:
			if (traverser.current == equip.begin())
			{
				traverser.state = 0;
				return nullptr;
			}
			--traverser.current;
			break;
		default:
			return nullptr;
		}

		CEquip* const equipment = *traverser.current;
		if (visits(traverser, equipment))
		{
			return equipment;
		}
	}
}

// The external equipment on that hardpoint (the name compared without case).
CExternalEquip* CEquipManager::FindByHardpoint(const CacheString& hardpoint)
{
	CEquipTraverser traverser(CEquip::EXTERNAL_TYPES);
	while (true)
	{
		CExternalEquip* const equipment = static_cast<CExternalEquip*>(Traverse(traverser));
		if (equipment == nullptr)
		{
			return nullptr;
		}
		if (_stricmp(equipment->GetParentHPName().get_string(), hardpoint.get_string()) == 0)
		{
			return equipment;
		}
	}
}

const CExternalEquip* CEquipManager::FindByHardpoint(const CacheString& hardpoint) const
{
	return const_cast<CEquipManager*>(this)->FindByHardpoint(hardpoint);
}

// The first list, then the second.
CEquip* CEquipManager::FindByID(unsigned short id)
{
	for (CEquip* equipment : equip)
	{
		if (equipment->GetID() == id)
		{
			return equipment;
		}
	}
	for (CEquip* equipment : others)
	{
		if (equipment->GetID() == id)
		{
			return equipment;
		}
	}
	return nullptr;
}

const CEquip* CEquipManager::FindByID(unsigned short id) const
{
	return const_cast<CEquipManager*>(this)->FindByID(id);
}

CEquip* CEquipManager::FindFirst(unsigned int types)
{
	CEquipTraverser traverser(types);
	return Traverse(traverser);
}

const CEquip* CEquipManager::FindFirst(unsigned int types) const
{
	CEquipTraverser traverser(types);
	return Traverse(traverser);
}

// Every entry of the list has its equipment (the same archetype, the same
// health within 0.001, external equipment on the same hardpoint), and every
// piece of equipment that describes itself is in the list.
bool CEquipManager::VerifyListSync(const EquipDescList& list) const
{
	for (const EquipDesc& desc : list.equip)
	{
		const CEquip* const equipment = FindByID(desc.get_id());
		if (equipment == nullptr || desc.get_arch_id() != equipment->EquipArch()->get_id() ||
			!(fabs(desc.get_status() - equipment->GetRelativeHealth()) < 0.001))
		{
			return false;
		}

		const CExternalEquip* const external = CExternalEquip::cast(equipment);
		if (external != nullptr && _stricmp(desc.get_hardpoint().get_string(), external->GetParentHPName().get_string()) != 0)
		{
			return false;
		}
	}

	CEquipTraverser traverser;
	while (const CEquip* const equipment = Traverse(traverser))
	{
		EquipDesc desc;
		if (equipment->GetEquipDesc(desc) && list.find_equipment_item(equipment->GetID()) == nullptr)
		{
			return false;
		}
	}
	return true;
}
