#pragma once

#ifndef EQUIPDESCLIST_H
#define EQUIPDESCLIST_H

#include <list>

#include "Common.h"
#include "EquipDesc.h"

/*
 * EquipDescList.h
 *
 * A ship's equipment and cargo as a list. EquipDescVector is the same as a
 * vector.
 */

struct EquipDescVector;

class COMMON_DEC EquipDescList
{
public:
	EquipDescList()
	{
	}

	EquipDescList(const EquipDescVector& vector);

	~EquipDescList()
	{
	}

	int add_equipment_item(const EquipDesc& item, bool combine);
	void append(const EquipDescList& other);
	EquipDesc* find_equipment_item(const CacheString& hardpoint);
	EquipDesc* find_equipment_item(unsigned short id);
	const EquipDesc* find_equipment_item(const CacheString& hardpoint) const;
	const EquipDesc* find_equipment_item(unsigned short id) const;
	const EquipDesc* find_matching_cargo(unsigned int archID, int count, float status) const;
	float get_cargo_space_occupied() const;
	int remove_equipment_item(unsigned short id, int count);
	EquipDesc* traverse_equipment_type(unsigned int archID, const EquipDesc* prev);
	const EquipDesc* traverse_equipment_type(unsigned int archID, const EquipDesc* prev) const;

	std::list<EquipDesc> equip;
};

#endif // EQUIPDESCLIST_H
