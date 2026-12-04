#include "CArchGroup.h"
#include "CArchGroupManager.h"
#include "CEqObj.h"
#include "CommonInternal.h"
#include "DamageList.h"
#include "SubObjectID.h"

/*
 * CArchGroupManager.cpp
 *
 * The collision groups of an object by sub-object id. A group that dies is
 * destroyed together with the groups whose root part hangs below it, the
 * lowest first.
 */

const int CArchGroupManager::MAX_GROUP_DEPTH = 0x7FFF;

CArchGroupManager::~CArchGroupManager()
{
	if (Clear() != 0)
	{
		COMMON_WARNING("%s", "CArchGroupList: Destructing with ArchGroups still present");
	}
}

// The owner is set once.
bool CArchGroupManager::Init(CEqObj* object)
{
	if (owner == nullptr)
	{
		owner = object;
	}
	return owner != nullptr;
}

// Whether the group is there; with 'destroyed' set, whether it is there and
// destroyed.
bool CArchGroupManager::IsOnMap(unsigned short id, bool destroyed) const
{
	const auto it = groups.find(id);
	if (it == groups.end())
	{
		return false;
	}
	return destroyed ? it->second->IsDestroyed() : true;
}

// A living group of that name (cached strings compare by pointer).
CArchGroup* CArchGroupManager::FindByName(const CacheString& name)
{
	for (auto& entry : groups)
	{
		if (entry.second->Name().value == name.value && !entry.second->IsDead())
		{
			return entry.second;
		}
	}
	return nullptr;
}

const CArchGroup* CArchGroupManager::FindByName(const CacheString& name) const
{
	return const_cast<CArchGroupManager*>(this)->FindByName(name);
}

CArchGroup* CArchGroupManager::FindByID(unsigned short id)
{
	const auto it = groups.find(id);
	return it != groups.end() ? it->second : nullptr;
}

const CArchGroup* CArchGroupManager::FindByID(unsigned short id) const
{
	return const_cast<CArchGroupManager*>(this)->FindByID(id);
}

// The next group of a walk; null past the last, and the walk starts over.
CArchGroup* CArchGroupManager::Traverse(CArchGrpTraverser& traverser)
{
	if (traverser.restart)
	{
		if (groups.size() == 0)
		{
			return nullptr;
		}
		traverser.restart = false;
		traverser.current = groups.begin();
		return traverser.current->second;
	}

	++traverser.current;
	if (traverser.current == groups.end())
	{
		traverser.Restart();
		return nullptr;
	}
	return traverser.current->second;
}

const CArchGroup* CArchGroupManager::Traverse(CArchGrpTraverser& traverser) const
{
	return const_cast<CArchGroupManager*>(this)->Traverse(traverser);
}

// The id of the group that holds the part least deep (SUBOBJ_ID_NONE when
// none does).
unsigned short CArchGroupManager::InstToSubObjID(INSTANCE_INDEX instance) const
{
	unsigned short id = SUBOBJ_ID_NONE;
	if (instance != -1)
	{
		int best = MAX_GROUP_DEPTH;
		for (auto it = groups.begin(); it != groups.end() && best > 0; ++it)
		{
			const int depth = it->second->InstDepthInGroup(instance);
			if (depth != -1 && depth < best)
			{
				best = depth;
				id = it->second->GetID();
			}
		}
	}
	return id;
}

// Deletes every group; returns how many there were.
int CArchGroupManager::Clear()
{
	const int count = static_cast<int>(groups.size());
	for (auto& entry : groups)
	{
		delete entry.second;
	}
	groups.clear();
	return count;
}

int CArchGroupManager::NumLiving() const
{
	int count = 0;
	CArchGrpTraverser traverser;
	const CArchGroup* group;
	while ((group = Traverse(traverser)) != nullptr)
	{
		if (!group->IsDead())
		{
			count++;
		}
	}
	return count;
}

// Adds a group under its sub-object id; false (with a warning) when the id
// is taken.
bool CArchGroupManager::AddNewArchGroup(CArchGroup* group)
{
	if (groups.find(group->GetID()) == groups.end())
	{
		groups[group->GetID()] = group;
		return true;
	}
	COMMON_WARNING("CArchGroupList: Insertion failed: Group SUBOBJ_ID[%d] already on list", group->GetID());
	return false;
}

// Deletes a group; false (with a warning) when there is none of that id.
bool CArchGroupManager::DeleteArchGroup(unsigned short id)
{
	const auto it = groups.find(id);
	if (it == groups.end())
	{
		COMMON_WARNING("CArchGroupList: Removal failed: Group SUBOBJ_ID[%d] not on list", id);
		return false;
	}
	delete it->second;
	groups.erase(it);
	return true;
}

// Kills each living group the damage list gives a fate, then destroys the
// dead groups. (As shipped, 'explode' changes nothing: a group meant to
// become debris becomes debris either way.)
bool CArchGroupManager::DestroyGroups(const DamageList& damage, bool)
{
	for (const DamageEntry& entry : damage.damageEntries)
	{
		if (!SubObjectID::IsArchGroupID(entry.subObj) || entry.fate == DamageEntry::SOF_ALIVE)
		{
			continue;
		}

		CArchGroup* group = FindByID(entry.subObj);
		if (group != nullptr && !group->IsDead())
		{
			group->Kill(entry.fate);
		}
	}
	return DestroyDeadGroups();
}

// Destroys each group that is dead and not destroyed yet; the owner's
// animations are flushed first.
bool CArchGroupManager::DestroyDeadGroups()
{
	for (auto& entry : groups)
	{
		if (!entry.second->IsDestroyed() && entry.second->IsDead())
		{
			owner->flush_animations();
			DestroyDeadGroup(*entry.second);
		}
	}
	return true;
}

// The other groups whose root part lies in the group: dead ones are
// destroyed (their own lower groups first), living ones are deleted with a
// warning.
void CArchGroupManager::DestroyLowerGroups(const CArchGroup& group)
{
	for (auto it = groups.begin(); it != groups.end();)
	{
		CArchGroup* const lower = it->second;
		if (group.GetID() == lower->GetID() || !group.IsInstInGroup(lower->GetRootIndex()))
		{
			++it;
			continue;
		}

		if (lower->IsDead())
		{
			DestroyDeadGroup(*lower);
			++it;
		}
		else
		{
			COMMON_WARNING("DestroyLowerGroups(%s): Deleting UnDead lower group[%s].", group.Name().get_string(),
				lower->Name().get_string());
			COMMON_WARNING("Dead DUMP: Inst:%d\t ID:%d", lower->GetRootIndex(), lower->GetID());

			// The walk goes on with the next group. (The shipped walk stepped
			// back before the erase: from the first group that is the map's
			// head node, and it went on near the end of the map, skipping the
			// groups between.)
			delete it->second;
			it->second = nullptr;
			it = groups.erase(it);
		}
	}
}

// Destroys a group, the groups below it first.
void CArchGroupManager::DestroyDeadGroup(CArchGroup& group)
{
	DestroyLowerGroups(group);
	group.Destroy();
}
