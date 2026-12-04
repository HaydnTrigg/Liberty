#include <algorithm>

#include "DamageEntry.h"
#include "DamageList.h"

/*
 * DamageList.cpp
 *
 * The out of line members of DamageEntry and DamageList.
 */

bool DamageEntry::operator==(const DamageEntry& other) const
{
	return other.subObj == subObj && other.health == health && other.fate == fate;
}

bool DamageEntry::operator!=(const DamageEntry& other) const
{
	return !(other == *this);
}

// (As shipped: < and > compare the other way round, so that sorting puts the
// higher sub-object ids first.)
bool DamageEntry::operator<(const DamageEntry& other) const
{
	return other.subObj < subObj;
}

bool DamageEntry::operator>(const DamageEntry& other) const
{
	return other.subObj > subObj;
}

const char* DamageEntry::FateToString(SubObjFate)
{
	return "???";
}

const char* DamageList::DmgCauseToString(DamageCause)
{
	return "???";
}

// The health of the part's entry (-1 for a part without one).
float DamageList::get_hit_pts_left(unsigned short sub_obj) const
{
	for (const DamageEntry& entry : damageEntries)
	{
		if (entry.subObj == sub_obj)
		{
			return entry.health;
		}
	}
	return -1.0f;
}

// An entry for a part already listed keeps the lower health and the higher
// fate. The root at no health destroys the object.
void DamageList::add_damage_entry(unsigned short sub_obj, float hit_pts, DamageEntry::SubObjFate fate)
{
	bool found = false;
	for (DamageEntry& entry : damageEntries)
	{
		if (entry.subObj == sub_obj)
		{
			entry.health = (std::min)(entry.health, hit_pts);
			entry.fate = (std::max)(entry.fate, fate);
			found = true;
			break;
		}
	}
	if (!found)
	{
		damageEntries.push_back(DamageEntry(sub_obj, hit_pts, fate));
	}
	if (sub_obj == SUBOBJ_ID_ROOT && hit_pts <= 0.0f)
	{
		destroyed = true;
	}
}
