#include <stdlib.h>
#include <string.h>

#include <iterator>

#include "ContentInternal.h"
#include "PlayerClasses.h"

/*
 * RandomEncounterParams.cpp
 *
 * The base of the parameters of a mission's random encounters - an attack
 * on the player's ship in space (SPParams, RandomEncounterSave.cpp) or in a
 * trade lane (TLParams, TradelaneAttack.cpp) - with the factories of the
 * parameters and of their parameterisers by name and type, and the creation
 * of an encounter's ships around the target ship.
 */

RandomEncounterParams::RandomEncounterParams()
	: system(nullptr), client(0), player(nullptr), faction(-1), ships_created(0), encounters(0), min_forms(0),
	max_forms(0), target(0), target_ship(0), flags(0), spawn_angle(PI / 2.0f), spawn_distance(2500.0f),
	empty_radius(7), ship_counter(0)
{
}

bool CreateEncounterParams(const char* type, RandomEncounterParams** params)
{
	RandomEncounterParams* created = nullptr;
	if (_stricmp(type, TLParams::NAME) == 0)
	{
		created = new TLParams;
	}
	else if (_stricmp(type, SPParams::NAME) == 0)
	{
		created = new SPParams;
	}

	*params = created;
	return created != nullptr;
}

bool CreateEncounterParams(int type, RandomEncounterParams** params)
{
	*params = nullptr;
	switch (type)
	{
	case 3:
		*params = new TLParams;
		break;
	case 2:
		*params = new SPParams;
		break;
	}
	return *params != nullptr;
}

bool CreateEncounterPzr(const char* type, RandomEncounterPzr** pzr)
{
	RandomEncounterPzr* created = nullptr;
	if (_stricmp(type, TLPzr::NAME) == 0)
	{
		created = new TLPzr;
	}
	else if (_stricmp(type, SPPzr::NAME) == 0)
	{
		created = new SPPzr;
	}

	*pzr = created;
	return created != nullptr;
}

// Creates the ships of a group (picked by weight) at 'spawn': 'count' ships
// (-1: a random number between the group's minimum and maximum), named from
// 'names' or "rand_enc_ship_%d", of the classes 'classes' gives for each ship
// (null: a choice of the group, picked by weight); the first one gets the
// directives. They fly in the group's formation and launch from the object
// 'flags' (0: they appear in space). False if the player has no system, no
// group could be picked or no ship archetype fits.
bool RandomEncounterParams::create_ships(const Transform& spawn, int count, const DirectiveList& directives,
	const std::list<std::pair<VectorSet<unsigned int>, float>>* classes, std::list<TString<48>>* names,
	pub::AI::DirectivePriority priority, unsigned int flags)
{
	SystemInfo* system = player->get_system();
	if (system == nullptr)
	{
		return false;
	}

	weighted_list<ShipGroup>::iterator group = groups.Pick();
	if (group == groups.end())
	{
		return false;
	}

	ShipGroup& ship_group = group->first;
	if (count == -1)
	{
		ship_group.num_ships = static_cast<int>(RandomRange(ship_group.min_ships, ship_group.max_ships));
	}
	else
	{
		ship_group.num_ships = count;
	}

	std::list<NpcShipInfo> ships;
	ships_created += ship_group.num_ships;

	for (int i = 0; i < ship_group.num_ships; i++)
	{
		NpcShipInfo info;
		get_ship_name(info.nickname, names);
		info.controller = client;
		info.position = spawn.translation;
		info.orientation = spawn;
		info.despawn_time = (flags & 0x3FFFFFFF) == 0 ? NPC_IN_WING : NPC_UNSET;
		info.priority = priority;
		for (unsigned int id : ids)
		{
			info.labels.push_back(id);
		}

		VectorSet<unsigned int> choice;
		if (classes == nullptr)
		{
			// A group without choices (or all weights 0) creates nothing (as
			// shipped, it was not checked for).
			weighted_list<VectorSet<unsigned int>>::iterator picked = ship_group.choices.Pick();
			if (picked == ship_group.choices.end())
			{
				return false;
			}
			choice = picked->first;
		}
		else
		{
			std::list<std::pair<VectorSet<unsigned int>, float>>::const_iterator it = classes->begin();
			std::advance(it, i);
			choice = it->first;
		}

		// The faction's NPC ship of the class the choice makes, else of the
		// choice's classes.
		ID_String ship_class;
		PickShipClass(ship_class, choice);

		VectorSet<unsigned int> archs;
		archs.insert(ship_class.id);

		const NpcShipArch* ship_arch = PickNpcShipArch(faction, archs, -1);
		if (ship_arch == nullptr)
		{
			ship_arch = PickNpcShipArch(faction, choice, -1);
		}
		if (ship_arch == nullptr)
		{
			return false;
		}

		NpcRepInfo rep;
		PickNpcGender(faction, rep);
		if (CreateNpcName(faction, NpcNameInfo(), rep, true))
		{
			PickNpcLooks(faction, rep.gender, info);
			ApplyNpcShipArch(info, ship_arch, nullptr, nullptr);
			CreateNpcRep(rep, info.rep);
		}
		info.level = ship_arch->level;

		if (i == 0)
		{
			info.directives = directives;
		}
		ships.push_back(info);
	}

	FormUpShips(ships, ship_group.formation, spawn);
	system->create_ships(ships, flags, nullptr);
	return true;
}

// Creates 'encounters' encounters around the target ship, each at a random
// place (a spawn picked by weight, at spawn_distance within spawn_angle of
// the target's heading, moved to a free place of empty_radius), heading the
// other way, with a go-to directive to the target.
void RandomEncounterParams::spawn(bool)
{
	Vector position;
	Matrix orientation;

	ship_counter = 0;
	ships_created = 0;
	pub::SpaceObj::GetLocation(target_ship, position, orientation);

	weighted_list<Spawn> choices(spawns);
	Matrix turn;
	turn.set_y_rotation(PI);

	DirectiveList directives;
	COMPTR<NpcGotoDirective> directive;
	CreateDirective(NPC_DIRECTIVE_GOTO_SHIP, directive);
	directive->set_target(target, 200.0f, -1.0f);
	directive->op.forceCruise = false;
	directive->op.keepMoving = true;
	directives.add(directive);

	for (int i = 0; i < encounters; i++)
	{
		// As shipped: the place picked is not used, it only goes out of the
		// choices (the placement is relative to the target alone).
		weighted_list<Spawn>::iterator it = choices.Pick();

		Transform origin;
		origin.translation = position;
		origin.set_orientation(orientation);

		Transform placement;
		GetRandomPlacement(origin, spawn_angle, spawn_distance, placement);

		SystemInfo* system = player->get_system();
		if (system != nullptr && empty_radius > 0)
		{
			const float radius = static_cast<float>(empty_radius);
			bool empty = true;
			pub::SpaceObj::IsPosEmpty(system->get_id(), placement.translation, radius, empty);
			if (!empty)
			{
				pub::SpaceObj::GetEmptyPos(system->get_id(), placement, radius, radius,
					static_cast<pub::SpaceObj::PosSelectionType>(3), placement.translation);
			}
		}

		// (As shipped: end() - more encounters than places, or all weights 0 -
		// was erased too.)
		Transform spawn_at = placement;
		if (it != choices.end())
		{
			choices.erase(it);
		}
		spawn_at.set_orientation(turn * orientation);
		create_ships(spawn_at, -1, directives, nullptr, nullptr, static_cast<pub::AI::DirectivePriority>(0), flags);
	}

	encounters = 0;
}
