#pragma once

#ifndef CEQUIPMANAGER_H
#define CEQUIPMANAGER_H

#include <list>

#include "CEquipTraverser.h"
#include "Common.h"

/*
 * CEquipManager.h
 *
 * The equipment of a CEqObj, in two lists: the lights, attached effects,
 * cargo, internal effects and trade lane equipment (CEquip type bits
 * 0xC10003) in the second, everything else in the first. Traverse() walks
 * the first list, then the second. It also counts the cargo items that
 * decay.
 */

struct CEqObj;
struct CacheString;
class CEquip;
class CExternalEquip;
class EquipDescList;

class COMMON_DEC CEquipManager
{
public:
	CEquipManager() : owner(nullptr), decayingCargo(0)
	{
	}

	~CEquipManager();

	bool AddNewEquipment(CEquip* equipment);
	int CleanUp();
	void Clear();
	CExternalEquip* FindByHardpoint(const CacheString& hardpoint);
	const CExternalEquip* FindByHardpoint(const CacheString& hardpoint) const;
	CEquip* FindByID(unsigned short id);
	const CEquip* FindByID(unsigned short id) const;
	CEquip* FindFirst(unsigned int types);
	const CEquip* FindFirst(unsigned int types) const;

	int Size() const
	{
		return static_cast<int>(others.size() + equip.size());
	}

	bool HasDecayingCargo() const
	{
		return decayingCargo > 0;
	}

	bool Init(CEqObj* object);
	unsigned short InstToSubObjID(INSTANCE_INDEX instance) const;
	CEquip* ReverseTraverse(CEquipTraverser& traverser);
	const CEquip* ReverseTraverse(CEquipTraverser& traverser) const;
	CEquip* Traverse(CEquipTraverser& traverser);
	const CEquip* Traverse(CEquipTraverser& traverser) const;
	bool VerifyListSync(const EquipDescList& cargo) const;

private:
	int CleanUp(std::list<CEquip*>& list);
	static void Clear(std::list<CEquip*>& list);

public:
	CEqObj* owner;
	std::list<CEquip*> equip;
	std::list<CEquip*> others;				// the passive equipment
	int decayingCargo;
};

#endif // CEQUIPMANAGER_H
