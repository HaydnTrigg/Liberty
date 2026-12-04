#pragma once

#ifndef OBJLISTINTERNAL_H
#define OBJLISTINTERNAL_H

#include <Common/AIOps.h>
#include <Common/TString.h>

#include "Directives.h"
#include "SpaceClasses.h"

/*
 * ObjListInternal.h
 *
 * What the directive files of ObjList share: the lookup of the objects a
 * directive names, the hold-back of a ship's AI events while a directive
 * starts, and the readers of the values several [ObjList] lines have in
 * common.
 */

// How long a ship's AI events are held back when a directive starts (s).
const float DIRECTIVE_EVENT_DELAY = 10.0f;

// The object of a nickname in the NPC's system (0: the NPC has no system, or
// the system has no such object).
inline unsigned int FindDirectiveObject(NpcDirectives* npc, const TString<48>& name)
{
	SystemInfo* system = npc->get_system();
	if (system == nullptr)
	{
		return 0;
	}
	return system->find_object_id(name, npc->get_controller());
}

// Whether a directive names an object (by 'name') that is not in the NPC's
// system; otherwise the object (0 without a name) is stored into 'object'.
inline bool IsNamedObjectMissing(NpcDirectives* npc, const TString<48>& name, unsigned int& object)
{
	if (name.len == 0)
	{
		return false;
	}
	object = FindDirectiveObject(npc, name);
	return IsNullID(object);
}

// An NPC ship that moves on its own has its AI events held back while the
// directive starts (the space population's ships and quiet ships do not).
inline void DelayShipEvents(NpcDirectives* npc)
{
	if (npc->is_npc_ship())
	{
		NpcShip* ship = static_cast<NpcShip*>(npc);
		if (!ship->is_space_pop() && !ship->is_quiet())
		{
			NpcShipEvents::instance.delay(ship, DIRECTIVE_EVENT_DELAY);
		}
	}
}

// The directive priority of an operation that has none: the NPC's.
inline void SetDefaultPriority(pub::AI::BaseOp& op, NpcDirectives* npc)
{
	if (op.fireWeapons == 0)
	{
		op.fireWeapons = npc->get_priority();
	}
}

// The go-to kind of a line value: "goto" (nothing set), "goto_no_cruise" or
// "goto_cruise"; any other word sets nothing either.
void ReadGotoKind(const char* kind, pub::AI::DirectiveGotoOp& op);

#endif // OBJLISTINTERNAL_H
