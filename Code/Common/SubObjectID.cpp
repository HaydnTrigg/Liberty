#include <stdlib.h>
#include <string.h>

#include <Core/Utf16.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>

#include "Common.h"
#include "HardpointSummary.h"
#include "SubObjectID.h"

/*
 * SubObjectID.cpp
 *
 * The sub-object ids and their makers, HardpointSummary, and the helpers for
 * strings on the C heap.
 */

const unsigned short SUBOBJ_ID_NONE = 0;
const unsigned short SUBOBJ_ID_ROOT = 1;
const unsigned short SUBOBJ_ID_POWER = 2;

//-----------------------------------------------------------------------------
// Strings on the C heap
//-----------------------------------------------------------------------------

const char* malloc_strcpy(char** target, const char* text)
{
	if (text != nullptr)
	{
		*target = _strdup(text);
	}
	else
	{
		*target = nullptr;
	}
	return *target;
}

void malloc_strfree(char** target)
{
	if (*target != nullptr)
	{
		free(*target);
		*target = nullptr;
	}
}

const unsigned short* malloc_wstrcpy(unsigned short** target, const unsigned short* text)
{
	if (text != nullptr)
	{
		*target = AsU16(_wcsdup(AsWide(text)));
	}
	else
	{
		*target = nullptr;
	}
	return *target;
}

void malloc_wstrfree(unsigned short** target)
{
	if (*target != nullptr)
	{
		free(*target);
		*target = nullptr;
	}
}

// Equal strings, or both null.
bool strequal(const char* a, const char* b)
{
	if (a == nullptr)
	{
		return b == nullptr;
	}
	if (b == nullptr)
	{
		return false;
	}
	return strcmp(a, b) == 0;
}

//-----------------------------------------------------------------------------
// SubObjectID
//-----------------------------------------------------------------------------

namespace
{
	const unsigned short FIRST_GROUP_ID = 0x0003;
	const unsigned short FIRST_EQUIP_ID = 0x0021;
	const unsigned short FIRST_SHIELD_ID = 0xFFF0;
	const unsigned short END_EQUIP_ID = 0xFFFF;
}

bool SubObjectID::IsArchGroupID(unsigned short id)
{
	return id >= FIRST_GROUP_ID && id < FIRST_EQUIP_ID;
}

bool SubObjectID::IsEquipID(unsigned short id)
{
	return id >= FIRST_EQUIP_ID && id < END_EQUIP_ID;
}

bool SubObjectID::IsShieldEquipID(unsigned short id)
{
	return id >= FIRST_SHIELD_ID && id < END_EQUIP_ID;
}

// Each maker starts at the first id of its range and hands out the ones after
// it (the first id itself is never handed out).

SubObjectID::CollGroupIdMaker::CollGroupIdMaker() : lastID(FIRST_GROUP_ID)
{
}

unsigned short SubObjectID::CollGroupIdMaker::CreateGroupID()
{
	return ++lastID;
}

void SubObjectID::CollGroupIdMaker::Reset()
{
	lastID = FIRST_GROUP_ID;
}

SubObjectID::EquipIdMaker::EquipIdMaker() : lastID(FIRST_EQUIP_ID)
{
}

unsigned short SubObjectID::EquipIdMaker::CreateEquipID()
{
	return ++lastID;
}

void SubObjectID::EquipIdMaker::Reset()
{
	lastID = FIRST_EQUIP_ID;
}

SubObjectID::ShieldIdMaker::ShieldIdMaker() : lastID(FIRST_SHIELD_ID)
{
}

unsigned short SubObjectID::ShieldIdMaker::CreateShieldID()
{
	return ++lastID;
}

void SubObjectID::ShieldIdMaker::Reset()
{
	lastID = FIRST_SHIELD_ID;
}

//-----------------------------------------------------------------------------
// HardpointSummary
//-----------------------------------------------------------------------------

HardpointSummary::HardpointSummary()
{
	clear();
}

HardpointSummary::~HardpointSummary()
{
	destroy();
}

void HardpointSummary::clear()
{
	count = 0;
	names = nullptr;
	infos = nullptr;
	instances = nullptr;
	fillInstance = -1;
	fillArchetype = -1;
	fillIndex = 0;
}

// Frees the names and the arrays.
void HardpointSummary::destroy()
{
	for (int i = 0; i < count; i++)
	{
		malloc_strfree(&names[i]);
	}
	delete[] names;
	names = nullptr;
	delete[] infos;
	infos = nullptr;
	delete[] instances;
	instances = nullptr;
	clear();
}

int HardpointSummary::get_count() const
{
	return count;
}

const char* HardpointSummary::get_name(int index) const
{
	return names[index];
}

const HardpointInfo& HardpointSummary::get_info(int index) const
{
	return infos[index];
}

INSTANCE_INDEX HardpointSummary::get_instance(int index) const
{
	return instances[index];
}

// The last hardpoint of that name (-1 when there is none).
int HardpointSummary::find_name(const char* name) const
{
	int index = -1;
	for (int i = 0; i < count; i++)
	{
		if (_stricmp(names[i], name) == 0)
		{
			index = i;
		}
	}
	return index;
}

INSTANCE_INDEX HardpointSummary::find_name_instance(const char* name) const
{
	const int index = find_name(name);
	if (index != -1)
	{
		return instances[index];
	}
	return -1;
}

// The last hardpoint of that name (null when there is none).
const HardpointInfo* HardpointSummary::get_info_by_name(const char* name) const
{
	const HardpointInfo* info = nullptr;
	for (int i = 0; i < count; i++)
	{
		if (_stricmp(names[i], name) == 0)
		{
			info = &infos[i];
		}
	}
	return info;
}

void HardpointSummary::hardpoint_callback1(const char*, void* context)
{
	static_cast<HardpointSummary*>(context)->count++;
}

// CompoundInstanceAnalyze's callback of count_hardpoints: counts the
// hardpoints of one part.
void HardpointSummary::count_hardpoints_callback(INSTANCE_INDEX instance, void* context)
{
	const ARCHETYPE_INDEX archetype = DALib::Engine->get_instance_archetype(instance);
	DALib::Hardpoint->enumerate_hardpoints(hardpoint_callback1, archetype, context);
	DALib::Engine->release_archetype(archetype);
}

void HardpointSummary::count_hardpoints(INSTANCE_INDEX instance)
{
	count = 0;
	CompoundInstanceAnalyze(instance, count_hardpoints_callback, this);
}

// The next hardpoint of the part being filled in: its name, its information
// (when the engine has it) and the part's instance.
void HardpointSummary::hardpoint_callback2(const char* name, void* context)
{
	HardpointSummary* summary = static_cast<HardpointSummary*>(context);

	malloc_strcpy(&summary->names[summary->fillIndex], name);

	HardpointInfo info;
	if (DALib::Hardpoint->retrieve_hardpoint_info(summary->fillArchetype, PartName(name), info))
	{
		summary->infos[summary->fillIndex] = info;
	}
	summary->instances[summary->fillIndex] = summary->fillInstance;
	summary->fillIndex++;
}

// CompoundInstanceAnalyze's callback of fill_hardpoints.
void HardpointSummary::fill_hardpoints_callback(INSTANCE_INDEX instance, void* context)
{
	HardpointSummary* summary = static_cast<HardpointSummary*>(context);
	const ARCHETYPE_INDEX archetype = DALib::Engine->get_instance_archetype(instance);

	summary->fillInstance = instance;
	summary->fillArchetype = archetype;
	DALib::Hardpoint->enumerate_hardpoints(hardpoint_callback2, archetype, summary);
	DALib::Engine->release_archetype(archetype);
}

void HardpointSummary::fill_hardpoints(INSTANCE_INDEX instance)
{
	fillIndex = 0;
	CompoundInstanceAnalyze(instance, fill_hardpoints_callback, this);
}

// Collects the hardpoints of every part of a (compound) instance: counts
// them, then fills in their names, information and part instances. Returns
// how many; none for an invalid instance (-1).
int HardpointSummary::analyze_instance(INSTANCE_INDEX instance)
{
	destroy();
	if (instance != -1)
	{
		count_hardpoints(instance);
		names = new char*[count];
		infos = new HardpointInfo[count];
		instances = new INSTANCE_INDEX[count];
		for (int i = 0; i < count; i++)
		{
			names[i] = nullptr;
			instances[i] = -1;
		}
		fill_hardpoints(instance);
	}
	fillIndex = 0;
	fillInstance = -1;
	fillArchetype = -1;
	return count;
}

void HardpointSummary::expire_instance()
{
	for (int i = 0; i < count; i++)
	{
		instances[i] = -1;
	}
}
