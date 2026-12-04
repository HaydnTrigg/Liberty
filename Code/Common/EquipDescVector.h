#pragma once

#ifndef EQUIPDESCVECTOR_H
#define EQUIPDESCVECTOR_H

#include <vector>

#include "Common.h"
#include "EquipDesc.h"

/*
 * EquipDescVector.h
 *
 * A ship's equipment and cargo as a vector; see EquipDescList.h.
 */

class EquipDescList;

struct COMMON_DEC EquipDescVector
{
	EquipDescVector()
	{
	}

	EquipDescVector(const EquipDescList& list);

	~EquipDescVector()
	{
	}

	int add_equipment_item(const EquipDesc& item, bool combine);
	void append(const EquipDescVector& other);
	EquipDesc* traverse_equipment_type(unsigned int archID, const EquipDesc* prev);

	std::vector<EquipDesc> equip;
};

#endif // EQUIPDESCVECTOR_H
