#include <string.h>

#include "Archetype.h"
#include "Common.h"
#include "EquipDesc.h"
#include "EquipDescList.h"
#include "EquipDescVector.h"

/*
 * EquipDesc.cpp
 *
 * EquipDesc, and the equipment lists of ships (EquipDescList as a list,
 * EquipDescVector as a vector).
 */

namespace
{
	// Adds an item to a list or a vector. With 'combine' it goes onto the
	// first item of its archetype with the same temporary flag, owner and
	// hardpoint (returns 1); otherwise it is appended (returns 0).
	//
	// Combining adds the counts. The status is the health of the last, partly
	// used unit: two partly used units are summed, and a whole unit is carried
	// over into the count.
	template <class Equipment>
	int AddEquipmentItem(Equipment& equipment, const EquipDesc& item, bool combine)
	{
		if (combine)
		{
			EquipDesc* desc = nullptr;
			while ((desc = equipment.traverse_equipment_type(item.get_arch_id(), desc)) != nullptr)
			{
				if (desc->get_temporary() == item.get_temporary() && desc->get_owner() == item.get_owner() &&
					_stricmp(desc->get_hardpoint().get_string(), item.get_hardpoint().get_string()) == 0)
				{
					if (desc->get_status() < 1.0f)
					{
						if (item.get_status() < 1.0f)
						{
							const float status = desc->get_status() + item.get_status();
							const int count = desc->get_count() + item.get_count();
							if (status < 1.0f)
							{
								desc->set_count(count - 1);
								desc->set_status(status);
							}
							else
							{
								desc->set_count(count);
								desc->set_status(status - 1.0f);
							}
						}
						else
						{
							desc->set_count(desc->get_count() + item.get_count());
						}
					}
					else
					{
						desc->set_count(desc->get_count() + item.get_count());
						desc->set_status(item.get_status());
					}
					return 1;
				}
			}
		}
		equipment.equip.push_back(item);
		return 0;
	}
}

//-----------------------------------------------------------------------------
// EquipDesc
//-----------------------------------------------------------------------------

const CacheString EquipDesc::CARGO_BAY_HP_NAME("BAY");

EquipDesc::EquipDesc() : selected(false), id(SUBOBJ_ID_NONE), archID(0), hardpoint(CARGO_BAY_HP_NAME),
	equipped(false), status(1.0f), count(1), temporary(false), owner(0)
{
}

void EquipDesc::set_id(unsigned short newID)
{
	id = newID;
}

void EquipDesc::set_arch_id(unsigned int newArchID)
{
	archID = newArchID;
}

void EquipDesc::set_hardpoint(const CacheString& newHardpoint)
{
	hardpoint.value = newHardpoint.value;
}

void EquipDesc::set_equipped(bool isEquipped)
{
	equipped = isEquipped;
}

void EquipDesc::set_status(float newStatus)
{
	status = newStatus;
}

void EquipDesc::set_count(int newCount)
{
	count = newCount;
}

void EquipDesc::set_owner(int newOwner)
{
	owner = newOwner;
}

bool EquipDesc::is_internal() const
{
	return hardpoint.value == CARGO_BAY_HP_NAME.value;
}

void EquipDesc::make_internal()
{
	hardpoint.value = CARGO_BAY_HP_NAME.value;
}

// The cargo hold space the item takes: count times its archetype's volume;
// none for mounted equipment and for an item without archetype.
float EquipDesc::get_cargo_space_occupied() const
{
	float space = 0.0f;
	if (is_internal() && archID != 0)
	{
		space = count * Archetype::GetEquipment(archID)->volume;
	}
	return space;
}

//-----------------------------------------------------------------------------
// EquipDescVector
//-----------------------------------------------------------------------------

EquipDescVector::EquipDescVector(const EquipDescList& list)
{
	equip.reserve(list.equip.size());
	for (const EquipDesc& item : list.equip)
	{
		equip.push_back(item);
	}
}

// Appends the other vector's items.
void EquipDescVector::append(const EquipDescVector& other)
{
	equip.reserve(equip.size() + other.equip.size());
	for (const EquipDesc& item : other.equip)
	{
		equip.push_back(item);
	}
}

int EquipDescVector::add_equipment_item(const EquipDesc& item, bool combine)
{
	return AddEquipmentItem(*this, item, combine);
}

// The next item of an archetype after 'prev' (the first when 'prev' is null).
EquipDesc* EquipDescVector::traverse_equipment_type(unsigned int archID, const EquipDesc* prev)
{
	for (EquipDesc& item : equip)
	{
		if (item.get_arch_id() == archID)
		{
			if (prev == nullptr)
			{
				return &item;
			}
			if (prev == &item)
			{
				prev = nullptr;
			}
		}
	}
	return nullptr;
}

//-----------------------------------------------------------------------------
// EquipDescList
//-----------------------------------------------------------------------------

EquipDescList::EquipDescList(const EquipDescVector& vector)
{
	for (const EquipDesc& item : vector.equip)
	{
		equip.push_back(item);
	}
}

// Appends the other list's items.
void EquipDescList::append(const EquipDescList& other)
{
	for (const EquipDesc& item : other.equip)
	{
		equip.push_back(item);
	}
}

int EquipDescList::add_equipment_item(const EquipDesc& item, bool combine)
{
	return AddEquipmentItem(*this, item, combine);
}

// Takes 'count' units (all when -1) off the item with that id: 0 when the
// item is gone, 1 when some are left, -1 when there is no such item. Taking
// some units off leaves the rest at full health.
int EquipDescList::remove_equipment_item(unsigned short id, int count)
{
	for (auto it = equip.begin(); it != equip.end(); ++it)
	{
		if (it->get_id() != id)
		{
			continue;
		}

		if (count == -1)
		{
			it->set_count(0);
		}
		else
		{
			it->set_count(it->get_count() - count);
			it->set_status(1.0f);
		}

		if (it->get_count() == 0)
		{
			equip.erase(it);
			return 0;
		}
		return 1;
	}
	return -1;
}

EquipDesc* EquipDescList::find_equipment_item(const CacheString& hardpoint)
{
	for (EquipDesc& item : equip)
	{
		if (item.hardpoint.value == hardpoint.value)
		{
			return &item;
		}
	}
	return nullptr;
}

const EquipDesc* EquipDescList::find_equipment_item(const CacheString& hardpoint) const
{
	return const_cast<EquipDescList*>(this)->find_equipment_item(hardpoint);
}

EquipDesc* EquipDescList::find_equipment_item(unsigned short id)
{
	for (EquipDesc& item : equip)
	{
		if (item.get_id() == id)
		{
			return &item;
		}
	}
	return nullptr;
}

const EquipDesc* EquipDescList::find_equipment_item(unsigned short id) const
{
	return const_cast<EquipDescList*>(this)->find_equipment_item(id);
}

// The next item of an archetype after 'prev' (the first when 'prev' is null).
EquipDesc* EquipDescList::traverse_equipment_type(unsigned int archID, const EquipDesc* prev)
{
	for (EquipDesc& item : equip)
	{
		if (item.get_arch_id() == archID)
		{
			if (prev == nullptr)
			{
				return &item;
			}
			if (prev == &item)
			{
				prev = nullptr;
			}
		}
	}
	return nullptr;
}

const EquipDesc* EquipDescList::traverse_equipment_type(unsigned int archID, const EquipDesc* prev) const
{
	return const_cast<EquipDescList*>(this)->traverse_equipment_type(archID, prev);
}

// The cargo of an archetype to take from: for a combinable archetype the
// first permanent item holding at least 'count'; otherwise the free (neither
// mounted nor temporary) item with the smallest 'status' minus its status,
// which is the one in the best condition.
const EquipDesc* EquipDescList::find_matching_cargo(unsigned int archID, int count, float status) const
{
	const EquipDesc* match = nullptr;
	const EquipDesc* desc = nullptr;
	if (arch_is_combinable(archID))
	{
		while ((desc = traverse_equipment_type(archID, desc)) != nullptr)
		{
			if (!desc->get_temporary() && desc->get_count() >= count)
			{
				return desc;
			}
		}
	}
	else
	{
		float best = 2.0f;
		while ((desc = traverse_equipment_type(archID, desc)) != nullptr)
		{
			if (!desc->get_temporary() && !desc->is_equipped())
			{
				const float difference = status - desc->get_status();
				if (difference < best)
				{
					best = difference;
					match = desc;
				}
			}
		}
	}
	return match;
}

// The cargo hold space all items take.
float EquipDescList::get_cargo_space_occupied() const
{
	float space = 0.0f;
	for (const EquipDesc& item : equip)
	{
		space += item.get_cargo_space_occupied();
	}
	return space;
}
