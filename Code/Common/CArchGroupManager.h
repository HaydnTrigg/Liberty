#pragma once

#ifndef CARCHGROUPMANAGER_H
#define CARCHGROUPMANAGER_H

#include <map>

#include "CArchGrpTraverser.h"
#include "Common.h"

/*
 * CArchGroupManager.h
 *
 * The collision groups of a CEqObj, by sub-object id: made from the
 * archetype (Init), destroyed by damage (with the groups that hang on a
 * destroyed group, up to MAX_GROUP_DEPTH below it), walked with a
 * CArchGrpTraverser.
 */

struct CEqObj;
struct CacheString;
struct DamageList;
class CArchGroup;

class COMMON_DEC CArchGroupManager
{
public:
	CArchGroupManager() : owner(nullptr)
	{
	}

	~CArchGroupManager();

	bool AddNewArchGroup(CArchGroup* group);
	int Clear();
	bool DeleteArchGroup(unsigned short id);
	bool DestroyDeadGroups();
	bool DestroyGroups(const DamageList& damage, bool explode);
	CArchGroup* FindByID(unsigned short id);
	const CArchGroup* FindByID(unsigned short id) const;
	CArchGroup* FindByName(const CacheString& name);
	const CArchGroup* FindByName(const CacheString& name) const;
	bool Init(CEqObj* object);
	unsigned short InstToSubObjID(INSTANCE_INDEX instance) const;
	bool IsOnMap(unsigned short id, bool destroyed) const;
	int NumLiving() const;

	int Size() const
	{
		return static_cast<int>(groups.size());
	}

	CArchGroup* Traverse(CArchGrpTraverser& traverser);
	const CArchGroup* Traverse(CArchGrpTraverser& traverser) const;

protected:
	void DestroyDeadGroup(CArchGroup& group);
	void DestroyLowerGroups(const CArchGroup& group);

	static const int MAX_GROUP_DEPTH;

public:
	CEqObj* owner;
	std::map<unsigned short, CArchGroup*> groups;
};

#endif // CARCHGROUPMANAGER_H
