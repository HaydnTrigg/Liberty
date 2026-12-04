#include <stdlib.h>

#include <algorithm>

#include <Common/TString.h>

#include "ContentInternal.h"
#include "GcsClasses.h"
#include "PlayerClasses.h"
#include "SpaceClasses.h"

/*
 * EncounterSpawn.cpp
 *
 * A zone's encounter at work: it picks the factions of its formations (those
 * that fly the formation's ships, with the zone's weights, and that feel the
 * right way about the other formations' factions), every 'period' seconds a
 * permutation, and spawns the permutation's formations for a player's ship
 * when the player's reputation, his peace and the zone's density restrictions
 * allow it.
 */

namespace
{
	// The (value, weight) pairs of 'weights' whose value is in 'keys',
	// appended to 'out'.
	void SelectWeights(weighted_vector<unsigned int>& out, const weighted_vector<unsigned int>& weights,
		const VectorSet<unsigned int>& keys)
	{
		for (const std::pair<unsigned int, float>& entry : weights)
		{
			if (keys.contains(entry.first))
			{
				out.push_back(entry);
			}
		}
	}

	// The factions of 'factions' with the feeling 'feeling' (GetAttitude's
	// flags; 8: the faction itself) about the faction 'other', into 'out'.
	void SelectFactions(weighted_vector<unsigned int>& out, const weighted_vector<unsigned int>& factions, int feeling,
		unsigned int other)
	{
		out.clear();
		for (const std::pair<unsigned int, float>& entry : factions)
		{
			const bool match = feeling == 8 ? entry.first == other : (GetAttitude(entry.first, other) & feeling) != 0;
			if (match)
			{
				out.push_back(entry);
			}
		}
	}

	// The names of the ships of a formation: one series of names and call
	// signs, with the leader's first and last name for the rest.
	void NameShips(std::list<NpcShipInfo>& ships, const EncounterFormation& formation)
	{
		std::list<NpcShipInfo>::iterator it = ships.begin();
		NpcNameInfo name(it->behavior ? it->behavior->type : 0, static_cast<int>(ships.size()), 0, 0, 0);

		for (; it != ships.end(); ++it)
		{
			name.level = it->level;
			name.ship_arch = it->get_ship_arch();

			NpcRepInfo rep;
			PickNpcGender(formation.faction, rep);
			if (CreateNpcName(formation.faction, name, rep, true))
			{
				PickNpcLooks(formation.faction, rep.gender, *it);
				CreateNpcRep(rep, it->rep);
			}
			if (it == ships.begin())
			{
				GetFirstName(rep.name, rep.call_sign, reinterpret_cast<int&>(name.first_name));
				GetLastName(rep.name, rep.call_sign, reinterpret_cast<int&>(name.last_name));
			}
			name.number++;
		}
	}
}

// The factions that can make the formation - those with ships of every class
// line and every NPC arch line - with the encounter's weights; false if there
// is none.
bool Encounter::update_factions(EncounterFormation& formation)
{
	formation.factions.clear();

	VectorSet<unsigned int> class_factions;
	VectorSet<unsigned int> both;
	VectorSet<unsigned int> archs;
	bool have_arch = false;
	bool have_class = false;

	for (FormationShip& ship : formation.ships)
	{
		if (ship.npc_ship_arch.id != 0)
		{
			have_arch = true;
			archs.push_back(ship.npc_ship_arch.id);
		}
		else
		{
			VectorSet<unsigned int> factions;
			GetFactionsWithClasses(ship.classes, factions);
			if (!have_class)
			{
				class_factions = factions;
				have_class = true;
			}
			else
			{
				class_factions = Intersection(class_factions, factions);
			}
		}
	}

	if (have_arch)
	{
		VectorSet<unsigned int> arch_factions;
		GetFactionsWithShips(archs, arch_factions);
		both = have_class ? Intersection(class_factions, arch_factions) : arch_factions;
	}
	else
	{
		both = class_factions;
	}

	if (both.empty())
	{
		return false;
	}

	formation.factions.reserve(std::min<size_t>(both.size(), factions.size()));
	SelectWeights(formation.factions, factions, both);
	return !formation.factions.empty();
}

// Picks the formation's faction by weight; with a feeling to another
// formation, among the factions with that feeling about that formation's
// faction.
bool Encounter::pick_faction(EncounterFormation& formation)
{
	if (formation.factions.empty())
	{
		return false;
	}

	if (formation.feeling_type == 1)
	{
		weighted_vector<unsigned int> choices;
		SelectFactions(choices, formation.factions, formation.feeling, formations[formation.target].faction);
		if (choices.empty())
		{
			return false;
		}

		const weighted_vector<unsigned int>::iterator choice = choices.Pick();
		if (choice != choices.end())
		{
			formation.faction = choice->first;
			return true;
		}
	}
	else
	{
		const weighted_vector<unsigned int>::iterator choice = formation.factions.Pick();
		if (choice != formation.factions.end())
		{
			formation.faction = choice->first;
			return true;
		}
	}

	return false;
}

// The ship records of the formation (a random number of each line); the
// leader (the first ship) gets the route behaviour, the formation's
// "behavior" in the zone.
void Encounter::make_ships(EncounterFormation& formation, std::list<NpcShipInfo>& ships, SystemZone* zone,
	unsigned int controller)
{
	int index = 0;
	for (std::vector<FormationShip>::iterator ship = formation.ships.begin(); ship != formation.ships.end();
		++ship, ++index)
	{
		NpcShipInfo info;
		info.controller = controller;

		MetaBehaviorParams* behavior = new MetaBehaviorParams;
		info.behavior = behavior;
		behavior->Release();
		info.level = ship->arch->level;
		if (index == 0)
		{
			behavior->zone = &zone->zone;
			behavior->type = formation.behavior;
		}
		else
		{
			info.behavior.free();
		}

		info.despawn_time = static_cast<float>(formation.longevity);
		info.despawn_timer = info.despawn_time + info.despawn_time;

		const int count = static_cast<int>(RandomRange(ship->lowest, ship->highest));
		for (int i = 0; i < count; i++)
		{
			ApplyNpcShipArch(info, ship->arch, nullptr, ship->pilot.IsEmpty() ? nullptr : &ship->pilot);
			if (i > 0)
			{
				info.behavior.free();
			}
			for (unsigned int member : ship->make_class)
			{
				info.members.insert(member);
			}
			ships.push_back(info);
		}
	}
}

// The ships of a formation, placed (the arrival), named, with cargo for the
// escorts of a trader and in the formation's formation; an empty list if
// there is no place for them.
void Encounter::create_ships(SpawnLocation& spawn, MetaBehaviorRoute& placement, EncounterFormation& formation,
	std::list<NpcShipInfo>& ships)
{
	SystemInfo* sys = GetSystemInfo(system);
	SystemZone* zone = sys->find_zone(this->zone);

	make_ships(formation, ships, zone, spawn.controller);
	if (pub::SinglePlayer() && spawn.flag && !ships.empty())
	{
		ships.front().despawn_timer = 76.0f;
	}

	if (!ArriveEncounter(spawn, sys, zone, formation.creation_distance, formation.arrival, placement, formation.faction,
		ships))
	{
		ships.clear();
		return;
	}

	NameShips(ships, formation);
	SetNpcRoute(sys, &placement, &ships.front());
	if (ships.front().behavior)
	{
		static_cast<MetaBehaviorParams*>(ships.front().behavior.ptr)->route = placement;
		if (ships.front().behavior->type == 2)
		{
			// A trader: the escorts that are freighters or transports carry
			// one of each of its goods.
			static const unsigned int CLASS_FREIGHTER = CreateID("class_freighter");
			static const unsigned int CLASS_TRANSPORT = CreateID("class_transport");

			weighted_vector<std::pair<unsigned int, unsigned int>> cargo;
			PickCargo(sys, ships.front(), cargo);
			if (!cargo.empty())
			{
				for (std::list<NpcShipInfo>::iterator it = ++ships.begin(); it != ships.end(); ++it)
				{
					if (it->members.contains(CLASS_FREIGHTER) || it->members.contains(CLASS_TRANSPORT))
					{
						cargo.begin()->first.second = 1;
						FitCargo(it->ship_arch, cargo);
						for (const std::pair<std::pair<unsigned int, unsigned int>, float>& good : cargo)
						{
							it->cargo.push_back(good.first);
						}
					}
				}
			}
		}
	}

	const Transform start(ships.front().orientation, ships.front().position);
	ID_String id;
	if (!formation.formation_by_class.IsEmpty())
	{
		FindFactionProps(formation.faction)->get_formation(formation.formation_by_class.id, id.id);
	}
	else if (!formation.formation.IsEmpty())
	{
		id = formation.formation;
	}

	if (!id.IsEmpty() && ships.size() > 1)
	{
		FormUpShips(ships, FindFormation(id.id), start);
	}

	for (NpcShipInfo& info : ships)
	{
		AddEncounterShip(static_cast<PlayerShip*>(spawn.object), &info);
	}
}

// The encounter's update: the ships of its formations that are gone, the
// factions (at the first update and at a reroll), a new permutation every
// 'period' seconds; false if a formation found no faction.
bool Encounter::update(float time)
{
	const bool first = last_time == -1.0f;
	const bool reroll = first || time - last_time >= period;

	SystemInfo* sys = GetSystemInfo(system);

	if (first)
	{
		for (EncounterFormation& formation : formations)
		{
			update_factions(formation);
		}
	}

	// Whether a formation picks its faction now (its "group_reroll_frequency").
	auto repicks = [&](const EncounterFormation& formation)
	{
		switch (formation.reroll)
		{
		case 0:
			return first;
		case 1:
			return reroll;
		case 2:
			return true;
		}
		return false;
	};

	// The formations without a feeling to another one pick first, ...
	for (EncounterFormation& formation : formations)
	{
		std::vector<unsigned int>::iterator it = formation.spawned.begin();
		while (it != formation.spawned.end())
		{
			if (sys->find_ship(*it) == nullptr)
			{
				it = formation.spawned.erase(it);
			}
			else
			{
				++it;
			}
		}
		if (reroll)
		{
			formation.created = 0;
		}
		if (formation.feeling_type != 1 && repicks(formation) && !pick_faction(formation))
		{
			return false;
		}
	}

	// ... then those that pick by their feeling to another one's faction.
	for (EncounterFormation& formation : formations)
	{
		if (formation.feeling_type == 1 && repicks(formation) && !pick_faction(formation))
		{
			return false;
		}
	}

	if (reroll)
	{
		permutation = permutations.Pick();
	}
	last_time = time;
	return true;
}

// Spawns the formations of the permutation (those whose '*' mark is
// 'forced') that the player's reputation and state and the zone allow; the
// number of ships (the first formation that spawns ends it unless 'forced').
int Encounter::spawn(SpawnLocation& spawn, bool& forced, const std::list<EncounterDensity>& density)
{
	PlayerShip* ship = static_cast<PlayerShip*>(spawn.object);
	int count = 0;

	for (const EncounterFormationRef& ref : permutation->first)
	{
		EncounterFormation& formation = formations[ref.formation];
		float attitude;
		pub::Reputation::GetReputation(ship->rep->get_rep(), formation.faction, attitude);
		if (pub::SinglePlayer() && attitude <= REP_HOSTILE && !GetHostileClamp())
		{
			continue;
		}

		// The player's flags: 1 no hostile formations, 2 no others.
		const unsigned int flags = FindPlayerByShip(ship->get_id())->get_flags();
		if ((flags & 1) != 0 && attitude <= REP_HOSTILE)
		{
			continue;
		}
		if ((flags & 2) != 0 && attitude > REP_HOSTILE)
		{
			continue;
		}

		if (ship->is_in_combat())
		{
			// In a battle: not beyond the zone's battle size.
			const SystemZone* zone_info = GetSystemInfo(system)->find_zone(zone);
			if (static_cast<unsigned int>(ship->get_threat_count()) >=
				static_cast<unsigned int>(zone_info->population.max_battle_size))
			{
				continue;
			}
		}
		else
		{
			// In peace: not before the zone's relief time is over.
			const double peace_time = ship->get_peace_time();
			const float peace = peace_time == -1.0 ? -1.0f : static_cast<float>(GetGameTime() - peace_time);
			if (peace > 0.0f)
			{
				if (peace < GetSystemInfo(system)->find_zone(zone)->population.relief_time)
				{
					continue;
				}
			}
			else if (peace_time != -1.0)
			{
				continue;
			}
		}

		if (ref.forced == forced && (formation.allow_simultaneous || formation.spawned.empty()) &&
			(formation.times_to_create == -1 || formation.created < formation.times_to_create) &&
			formation.faction != static_cast<unsigned int>(-1))
		{
			bool found = false;
			for (FormationShip& formation_ship : formation.ships)
			{
				if (formation_ship.npc_ship_arch.id == 0)
				{
					formation_ship.arch = PickNpcShipArch(formation.faction, formation_ship.classes, -1);
				}
				else
				{
					formation_ship.arch = FindNpcShipArch(formation_ship.npc_ship_arch.id, g_npc_ship_archs);
				}
				found = formation_ship.arch != nullptr;
				if (!found)
				{
					break;
				}
			}

			if (found)
			{
				formation.created++;
				if (forced || check_density(spawn.transform, density, formation))
				{
					std::list<NpcShipInfo> ships;
					std::list<NpcShip*> created;
					MetaBehaviorRoute placement;

					create_ships(spawn, placement, formation, ships);
					if (!ships.empty())
					{
						SystemInfo* sys = GetSystemInfo(system);
						if (placement.type == 2)
						{
							sys->create_ships(ships, placement.home, &created);
						}
						else
						{
							sys->create_ships(ships, 0, &created);
							if (spawn.flag)
							{
								// The formation hails the player soon.
								GcsPhantomHandler* handler = static_cast<GcsPhantomHandler*>(GetGcsHandler(0));
								for (NpcShip* npc : created)
								{
									handler->add(npc->get_id(), ALL_OBJECTS, 30);
								}
							}
						}

						for (NpcShip* npc : created)
						{
							npc->encounter = nickname;
							formation.spawned.push_back(npc->get_id());
						}
					}
					count = static_cast<int>(ships.size());
				}
			}
		}

		if (count != 0 && !forced)
		{
			break;
		}
	}

	return count;
}

// Whether the zone's density restrictions allow the formation: for each
// class, the ships of the formation with it plus the ships near 'position'
// with it at most the restriction's number.
bool Encounter::check_density(const Transform& position, const std::list<EncounterDensity>& density,
	EncounterFormation& formation)
{
	for (const EncounterDensity& restriction : density)
	{
		const unsigned int ship_class = restriction.ship_class.id;
		int count = 0;

		for (const FormationShip& ship : formation.ships)
		{
			if (ship.classes.contains(ship_class) || ship.make_class.contains(ship_class))
			{
				count++;
			}
			else if (ship.npc_ship_arch.id != 0)
			{
				const NpcShipArch* arch = FindNpcShipArch(ship.npc_ship_arch.id, g_npc_ship_archs);
				if (arch->npc_class.contains(ship_class))
				{
					count++;
				}
			}
		}

		const int near_count = CountShipsInView(GetSystemInfo(system), position, g_density_range, g_density_range2,
			&ship_class);
		if (count >= 1 && near_count + count > restriction.most)
		{
			return false;
		}
	}

	return true;
}
