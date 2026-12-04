#include <stdlib.h>
#include <string.h>

#include <Common/ObjectType.h>

#include "MetaBehavior/MetaBehavior.h"

/*
 * Descriptions.cpp
 *
 * What the meta behaviours are made from: the "behavior" names, the
 * descriptions (MetaBehaviorParams for the route behaviours, the
 * [MB_GOTOGUIDE] / [MB_DOCKGUIDE] sections for the guides) and the factory.
 */

// The type of a "behavior" value; an unknown name is "nothing".
int GetMetaBehaviorType(const char* name)
{
	if (!strcmp(name, "trade"))
	{
		return MB_TRADE;
	}
	if (!strcmp(name, "patrol_path"))
	{
		return MB_PATROL_PATH;
	}
	if (!strcmp(name, "nothing"))
	{
		return MB_NOTHING;
	}
	if (!strcmp(name, "wander"))
	{
		return MB_WANDER;
	}
	if (!strcmp(name, "goto_guide"))
	{
		return MB_GOTO_GUIDE;
	}
	if (!strcmp(name, "dock_guide"))
	{
		return MB_DOCK_GUIDE;
	}
	if (!strcmp(name, "patrol_guide"))
	{
		return MB_PATROL_GUIDE;
	}
	if (!strcmp(name, ""))
	{
		return MB_NONE;
	}
	return MB_NOTHING;
}

// The behaviour of a description by its type (none for MB_NONE and
// MB_PATROL_GUIDE). 'behavior' holds the only reference.
bool CreateMetaBehavior(const MetaBehaviorInfo* info, COMPTR<MetaBehavior>& behavior)
{
	MetaBehavior* created = nullptr;

	switch (info->type)
	{
	case MB_NOTHING:
		created = new NothingBehavior(static_cast<const MetaBehaviorParams*>(info));
		break;

	case MB_TRADE:
		created = new TradeBehavior(static_cast<const MetaBehaviorParams*>(info));
		break;

	case MB_PATROL_PATH:
		created = new PatrolBehavior(static_cast<const MetaBehaviorParams*>(info));
		break;

	case MB_WANDER:
		created = new WanderBehavior(static_cast<const MetaBehaviorParams*>(info));
		break;

	case MB_GOTO_GUIDE:
		created = new GotoGuideBehavior(static_cast<const GotoGuideDef*>(info));
		break;

	case MB_DOCK_GUIDE:
		created = new DockGuideBehavior(static_cast<const DockGuideDef*>(info));
		break;
	}

	behavior = created;
	if (behavior)
	{
		behavior->Release();
	}
	return behavior != nullptr;
}

MetaBehavior::MetaBehavior(const MetaBehaviorInfo* info) : owner(info->owner), type(info->type), done(false)
{
}

// ---- MetaBehaviorParams -----------------------------------------------------

MetaBehaviorParams::MetaBehaviorParams() : MetaBehaviorInfo(MB_NONE, nullptr), zone(nullptr), good(0), wanted_good(0),
	home(0), destination(0), home_base(nullptr), destination_base(nullptr)
{
}

MetaBehaviorParams::MetaBehaviorParams(int type, NpcShip* owner) : MetaBehaviorInfo(type, owner), zone(nullptr),
	good(0), wanted_good(0), home(0), destination(0), home_base(nullptr), destination_base(nullptr)
{
}

void MetaBehaviorParams::set_route(const unsigned int& home, const unsigned int& destination,
	const std::vector<unsigned int>& bases, const int& rep)
{
	this->home = home;
	this->destination = destination;
	home_base = find_base(home, bases, rep);
	destination_base = find_base(destination, bases, rep);
}

// As shipped: the destination base is only handed out with the home base.
void MetaBehaviorParams::get_route(unsigned int& home, unsigned int& destination, BaseInfo** home_base,
	BaseInfo** destination_base) const
{
	home = this->home;
	destination = this->destination;
	if (home_base != nullptr)
	{
		*home_base = this->home_base;
		if (destination_base != nullptr)
		{
			*destination_base = this->destination_base;
		}
	}
}

BaseInfo* MetaBehaviorParams::find_base(const unsigned int& object, std::vector<unsigned int> bases, const int& rep)
{
	unsigned int base = 0;
	unsigned int type;

	pub::SpaceObj::GetType(object, type);
	if (type & OBJ_JUMP_GATE)
	{
		unsigned int system;
		unsigned int gate;
		pub::SpaceObj::GetJumpTarget(object, system, gate);

		unsigned int ids[20];
		unsigned int count = 0;
		pub::GetBases(system, ids, 20, count);

		std::vector<unsigned int> candidates(ids, ids + count);
		while (!candidates.empty() && !base)
		{
			int size = static_cast<int>(candidates.size());
			std::vector<unsigned int>::iterator it = candidates.begin() + size * rand() / 0x8000;
			if (BaseHasFaction(rep, *it))
			{
				base = *it;
			}
			else
			{
				candidates.erase(it);
			}
		}
	}
	else
	{
		pub::SpaceObj::GetDockingTarget(object, base);
	}

	return FindBaseInfo(base);
}

// ---- The INI definitions --------------------------------------------------------

MetaBehaviorDef::MetaBehaviorDef(int type, NpcShip* owner) : MetaBehaviorInfo(type, owner)
{
}

// (offset / destination were not initialised: DockGuideDef reads no
// destination, and the goto guide's constructor plans its waypoints to it.)
GotoGuideDef::GotoGuideDef() : MetaBehaviorDef(MB_GOTO_GUIDE, nullptr), priority(0), offset(0.0f, 0.0f, 0.0f),
	destination(0.0f, 0.0f, 0.0f), radius(0), cruise(false), no_cruise(false), lead(true)
{
}

void GotoGuideDef::read(INI_Reader& ini)
{
	target = ini.get_value_string(0);
	offset = Vector(ini.get_value_float(1), ini.get_value_float(2), ini.get_value_float(3));
	destination = Vector(ini.get_value_float(4), ini.get_value_float(5), ini.get_value_float(6));
	radius = static_cast<float>(ini.get_value_int(7));
	if (!ini.is_value_empty(8))
	{
		lead = ini.get_value_bool(8);
	}
	if (!ini.is_value_empty(9))
	{
		if (!_stricmp(ini.get_value_string(9), "NORMAL"))
		{
			priority = 1;
		}
		else if (!_stricmp(ini.get_value_string(9), "ALWAYS_EXECUTE"))
		{
			priority = 0;
		}
	}
}

void DockGuideDef::read(INI_Reader& ini)
{
	target = ini.get_value_string(0);
	offset = Vector(ini.value_num(1), ini.value_num(2), ini.value_num(3));
	dock_target = pub::GetNicknameId(ini.get_value_string(4));
	radius = ini.get_value_float(5);
}

// The [MB_GOTOGUIDE] / [MB_DOCKGUIDE] lines of a block and its "nickname"
// ("system" is skipped).
void ReadMetaBehaviorDefs(INI_Reader& ini, RefList& defs, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname = ini.get_value_string();
		}
		else if (!ini.is_value("system"))
		{
			COMPTR<MetaBehaviorDef> def;
			if (!_stricmp(ini.get_name_ptr(), "MB_GOTOGUIDE"))
			{
				def = new GotoGuideDef;
				def->type = MB_GOTO_GUIDE;
			}
			else if (!_stricmp(ini.get_name_ptr(), "MB_DOCKGUIDE"))
			{
				def = new DockGuideDef;
				def->type = MB_DOCK_GUIDE;
			}
			else
			{
				continue;
			}

			// The new object's own reference goes once the list holds one.
			def->read_section(ini);
			defs.add(def);
			def->Release();
		}
	}
}
