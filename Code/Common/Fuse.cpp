#include <algorithm>
#include <utility>

#include "CommonInternal.h"
#include "Fuse.h"
#include "FuseAction.h"
#include "FuseDB.h"
#include "INI_Reader.h"

/*
 * Fuse.cpp
 *
 * A fuse is a named list of actions on a time line (0 - 1 of its lifetime):
 * IgniteAt lights it on a sub-object at some point, Burn spreads every
 * burning towards both ends and triggers the actions it reaches, UnBurn puts
 * one out again. FuseDB keeps the ini files the fuses are read from.
 */

std::list<TString<260>> FuseDB::m_FuseINIFiles;

Fuse::~Fuse()
{
	FreeActions();
}

// The values of the archetype and copies of the actions; the burnings are not
// copied.
Fuse::Fuse(const Fuse& other) : name(other.name), lifetime(other.lifetime), deathFuse(other.deathFuse), randomize(other.randomize)
{
	for (auto it = other.actions.begin(); it != other.actions.end(); ++it)
	{
		actions.insert(ActionMap::value_type(it->first, it->second->Clone()));
	}
}

void Fuse::FreeActions()
{
	for (auto it = actions.begin(); it != actions.end(); ++it)
	{
		delete it->second;
	}
	actions.clear();
}

// name, lifetime, death_fuse.
bool Fuse::ReadFuseValues(INI_Reader& ini)
{
	FreeActions();
	name.clear();
	lifetime = -1.0f;
	deathFuse = false;

	while (ini.read_value())
	{
		if (ini.is_value("name"))
		{
			name = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("lifetime"))
		{
			lifetime = ini.get_value_float(0);
		}
		else if (ini.is_value("death_fuse"))
		{
			deathFuse = ini.get_value_bool(0);
		}
	}
	return true;
}

// A burning has reached both ends.
bool Fuse::IsSpent() const
{
	for (const Burning& burning : burnings)
	{
		if (burning.low <= 0.0f && burning.high >= 1.0f)
		{
			return true;
		}
	}
	return false;
}

bool Fuse::IsSpentAt(float t) const
{
	if (t < 0.0f || t > 1.0f)
	{
		return false;
	}

	for (const Burning& burning : burnings)
	{
		if (burning.low <= t && t <= burning.high)
		{
			return true;
		}
	}
	return false;
}

// False when the sub-object burns from that point already.
bool Fuse::IgniteAt(unsigned int id, unsigned short subObj, float t)
{
	for (const Burning& burning : burnings)
	{
		if (burning.subObj == subObj && burning.start == t)
		{
			return false;
		}
	}

	Burning burning;
	burning.id = id;
	burning.subObj = subObj;
	burning.start = t;
	burning.high = t;
	burning.low = t;
	burnings.push_back(burning);
	return true;
}

// Every burning spreads by the time (relative to the lifetime) and triggers
// the actions it covers.
void Fuse::Burn(float time)
{
	if (!IsBurning())
	{
		return;
	}

	time /= lifetime;
	for (Burning& burning : burnings)
	{
		burning.low = (std::max)(0.0f, burning.low - time);
		burning.high = (std::min)(1.0f, time + burning.high);
	}

	for (const Burning& burning : burnings)
	{
		for (auto action = actions.lower_bound(burning.low), last = actions.upper_bound(burning.high); action != last; ++action)
		{
			FuseAction* a = action->second;
			if (!a->IsTriggered(burning.subObj))
			{
				a->Trigger(burning.id, burning.subObj);
			}
		}
	}
}

// The burning of the sub-object lit at that point goes out; the actions it
// covered are untriggered for the sub-object.
bool Fuse::UnBurn(unsigned short subObj, float t)
{
	for (auto it = burnings.begin(); it != burnings.end(); ++it)
	{
		if (it->subObj == subObj && it->start == t)
		{
			for (auto action = actions.lower_bound(it->low), last = actions.upper_bound(it->high); action != last; ++action)
			{
				FuseAction* a = action->second;
				if (a->IsTriggered())
				{
					a->UnTrigger(it->subObj);
				}
			}

			burnings.erase(it);
			return true;
		}
	}
	return false;
}

void Fuse::Load() const
{
	for (auto it = actions.begin(); it != actions.end(); ++it)
	{
		it->second->Load();
	}
}

void Fuse::UnLoad() const
{
	for (auto it = actions.begin(); it != actions.end(); ++it)
	{
		it->second->UnLoad();
	}
}

// The actions with a time range get their time (once); they are filed under
// it anew.
void Fuse::RandomizeActions()
{
	if (!randomize)
	{
		return;
	}

	for (auto it = actions.begin(); it != actions.end(); )
	{
		FuseAction* action = it->second;
		if (action->ShouldRandomize())
		{
			it = actions.erase(it);
			action->Randomize();
			actions.insert(ActionMap::value_type(action->GetTriggerTime(), action));
		}
		else
		{
			++it;
		}
	}

	randomize = false;
}

// Only while the fuse does not burn.
bool Fuse::OverrideLifetime(float time)
{
	if (IsBurning())
	{
		return false;
	}
	lifetime = time;
	return true;
}

void FuseDB::AddFuseINIFile(const char* file)
{
	m_FuseINIFiles.push_back(TString<260>(file));
}

void FuseDB::Shutdown()
{
	m_FuseINIFiles.clear();
}
