#include <stdio.h>
#include <string.h>

#include <algorithm>

#include <Common/INI_Reader.h>

#include "Mission/Mission.h"
#include "PlayerClasses.h"

/*
 * Mission/MissionSave.cpp
 *
 * A mission in the save game. Before the game is saved (and when the
 * player's ship is lost or docks) the mission's NPC ships, random encounter
 * ships and solars in the player's system are stored as records
 * (store_objects): [MsnShipSave] / [MsnWingSave] for the wings,
 * [MsnRandEncSave] for the random encounters, [MsnSolarSave] for the solars,
 * each ship with the [MetaBehavior] or [MObjective] it had. Loading reads
 * them back; when the player launches the records are made into ships again
 * (restore_objects). The marks, invulnerables, decloaked objects, vibes and
 * the first player's objectives are saved as well; [RandomEncounter] holds
 * the state of the mission's random encounters.
 */

namespace
{
	// "orientation = ..." of a transform.
	void WriteOrientation(FILE* file, const Transform& transform)
	{
		const Matrix& orientation = transform;
		fprintf(file, "orientation = %f,%f,%f, %f,%f,%f, %f,%f,%f\n",
			orientation.d[0][0], orientation.d[0][1], orientation.d[0][2],
			orientation.d[1][0], orientation.d[1][1], orientation.d[1][2],
			orientation.d[2][0], orientation.d[2][1], orientation.d[2][2]);
	}

	// The nine values of an "orientation" line.
	Matrix ReadOrientation(INI_Reader& ini)
	{
		Matrix orientation;
		for (int row = 0; row < 3; row++)
		{
			for (int column = 0; column < 3; column++)
			{
				orientation.d[row][column] = static_cast<float>(ini.value_num(row * 3 + column));
			}
		}
		return orientation;
	}

	// The directives a ship had when it was stored: its behaviour's line, or
	// its [MObjective] directives.
	void WriteDirectives(FILE* file, RefCounted* behavior, RefList& objectives)
	{
		if (behavior != nullptr)
		{
			fprintf(file, "\n[MetaBehavior]\n");
			fputs(static_cast<const char*>(static_cast<GuideBehavior*>(behavior)->line), file);
		}
		else if (!objectives.items.empty())
		{
			fprintf(file, "\n[MObjective]\n");
			for (RefCounted* directive : objectives.items)
			{
				static_cast<NpcDirective*>(directive)->dump(file);
			}
		}
	}

	// The stored record of an NPC ship's state: its place (in the player's
	// system), its behaviour or directives.
	void StoreShip(MissionShip& record, NpcShip* npc)
	{
		if (npc->behavior)
		{
			record.behavior = static_cast<MetaBehavior*>(npc->behavior);
			npc->behavior->set_owner(nullptr);
		}
		else
		{
			record.init_objectives.id = ID_LOCAL_OBJECTIVE;
			AssignDirectives(record.objectives, npc->get_directives());
		}
	}

	// A ship's hit points, as a whole number.
	int GetHitPoints(NpcShip* npc)
	{
		float health = 0.0f;
		float max_health = 0.0f;
		pub::SpaceObj::GetHealth(npc->get_id(), health, max_health);
		return static_cast<int>(health);
	}

	// The order of a stored formation's ships: by their formation position;
	// a record without a ship in space is not less than any.
	struct FormationPositionLess
	{
		bool operator()(const MissionShip& a, const MissionShip& b) const
		{
			NpcShip* first = mission->find_ship(a.nickname);
			NpcShip* second = mission->find_ship(b.nickname);
			if (first == nullptr || second == nullptr)
			{
				return false;
			}
			return first->get_formation_position() < second->get_formation_position();
		}

		Mission* mission;
	};
}

// ---- The save game -------------------------------------------------------------

void Mission::save(FILE* file)
{
	for (MissionFormation& wing : stored_formations)
	{
		for (MissionShip& ship : wing.ships)
		{
			WriteDirectives(file, ship.behavior.object, ship.objectives);

			fprintf(file, "\n[MsnShipSave]\n");
			fprintf(file, "nickname = %s\n", static_cast<const char*>(ship.nickname));
			fprintf(file, "npc = %u\n", ship.npc_nickname.id);
			fprintf(file, "random_name = %d\n", ship.random_name ? 1 : 0);
			fprintf(file, "ol_priority = %d\n", ship.ol_priority);
			fprintf(file, "jumper = %d\n", ship.jumper ? 1 : 0);
			fprintf(file, "original_jump_flag = %d\n", ship.original_jump_flag ? 1 : 0);
			fprintf(file, "hit_pts = %d\n", ship.hit_points);
			fprintf(file, "radius = %f\n", ship.radius);
			for (unsigned int label : ship.labels)
			{
				fprintf(file, "label = %u\n", label);
			}
		}

		fprintf(file, "\n[MsnWingSave]\n");
		fprintf(file, "nickname = %s\n", static_cast<const char*>(wing.nickname));
		if (IsNullID(wing.arrival_obj))
		{
			fprintf(file, "position = %f, %f, %f\n", wing.transform.translation.x, wing.transform.translation.y,
				wing.transform.translation.z);
			WriteOrientation(file, wing.transform);
		}
		else
		{
			fprintf(file, "arrival_obj = %u\n", wing.arrival_obj);
		}
		fprintf(file, "formation = %u\n", wing.formation.id);

		for (const MissionShip& ship : wing.ships)
		{
			fprintf(file, "ship = %s\n", static_cast<const char*>(ship.nickname));
		}
	}

	for (MissionStoredEncounter& encounter : stored_encounters)
	{
		WriteDirectives(file, encounter.behavior, encounter.objectives);

		fprintf(file, "\n[MsnRandEncSave]\n");
		fprintf(file, "rand_enc_owner = %u\n", encounter.owner.id);
		fprintf(file, "position = %f, %f, %f\n", encounter.transform.translation.x, encounter.transform.translation.y,
			encounter.transform.translation.z);
		WriteOrientation(file, encounter.transform);
		fprintf(file, "num_ships = %d\n", encounter.num_ships);
		fprintf(file, "ol_priority = %d\n", encounter.ol_priority);
		fprintf(file, "hit_pts = %d\n", encounter.hit_pts);

		for (const MissionStoredEncounter::ShipType& type : encounter.ship_types)
		{
			fprintf(file, "ship_type = ");
			for (unsigned int ship_class : type.first)
			{
				fprintf(file, "%u, ", ship_class);
			}
			fprintf(file, "END\n");
		}

		fprintf(file, "names = ");
		for (const TString<48>& name : encounter.names)
		{
			fprintf(file, "%s, ", static_cast<const char*>(name));
		}
		fprintf(file, "END\n");
	}

	if (!stored_solars.empty())
	{
		fprintf(file, "\n[MsnSolarSave]\n");
	}
	for (const TString<48>& solar : stored_solars)
	{
		fprintf(file, "solar_name = %s\n", static_cast<const char*>(solar));
	}

	if (!marked_objects.empty())
	{
		fprintf(file, "\n[MarkObj]\n");
	}
	for (const TString<48>& mark : marked_objects)
	{
		fprintf(file, "name = %s\n", static_cast<const char*>(mark));
	}

	if (!invulnerables.empty())
	{
		fprintf(file, "\n[Invulnerables]\n");
	}
	for (const MissionInvulnerable& invulnerable : invulnerables)
	{
		fprintf(file, "invulnerable = %s, %f, %d\n", static_cast<const char*>(invulnerable.name), invulnerable.max_hp_loss,
			invulnerable.allow_player_damage ? 1 : 0);
	}

	if (!decloaked_objects.empty())
	{
		fprintf(file, "\n[Decloaked]\n");
	}
	for (const TString<48>& decloaked : decloaked_objects)
	{
		fprintf(file, "decloaked= %s\n", static_cast<const char*>(decloaked));
	}

	if (!vibes.empty())
	{
		fprintf(file, "\n[MsnVibeInfo]\n");
		for (const MissionVibe& vibe : vibes)
		{
			const char* to = vibe.to.len != 0 ? static_cast<const char*>(vibe.to) : "empty";
			const char* from = vibe.from.len != 0 ? static_cast<const char*>(vibe.from) : "empty";
			fprintf(file, "vibe = %s, %s, %u, %u, %f\n", from, to, vibe.from_rep, vibe.to_rep, vibe.attitude);
		}
	}

	WriteObjectives(file, first_player()->objectives);
}

// The sections save wrote. A ship's [MetaBehavior] / [MObjective] comes
// before its [MsnShipSave], the ships of a wing before its [MsnWingSave].
void Mission::load(INI_Reader& ini)
{
	ini.reset();

	std::vector<MissionShip> ships;
	RefList objectives;
	RefList behaviors;

	while (ini.read_header())
	{
		if (ini.is_header("RandomEncounter"))
		{
			read_random_encounter(ini);
		}
		else if (ini.is_header("MObjective"))
		{
			ID_String nickname;
			ReadObjList(ini, objectives, nickname);
		}
		else if (ini.is_header("MetaBehavior"))
		{
			ID_String nickname;
			ReadMetaBehaviorDefs(ini, behaviors, nickname);
		}
		else if (ini.is_header("MsnShipSave"))
		{
			MissionShip ship;

			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					ship.nickname = ini.get_value_string(0);
				}
				else if (ini.is_value("npc"))
				{
					ship.npc_nickname.id = ini.get_value_int(0);
				}
				else if (ini.is_value("random_name"))
				{
					ship.random_name = ini.get_value_bool(0);
				}
				else if (ini.is_value("jumper"))
				{
					ship.jumper = ini.get_value_bool(0);
				}
				else if (ini.is_value("original_jump_flag"))
				{
					ship.original_jump_flag = ini.get_value_bool(0);
				}
				else if (ini.is_value("label"))
				{
					ship.labels.push_back(ini.get_value_int(0));
				}
				else if (ini.is_value("ol_priority"))
				{
					ship.ol_priority = ini.get_value_int(0);
				}
				else if (ini.is_value("hit_pts"))
				{
					ship.hit_points = ini.get_value_int(0);
				}
				else if (ini.is_value("radius"))
				{
					ship.radius = static_cast<float>(ini.value_num(0));
				}
			}

			ship.init_objectives.id = ID_LOCAL_OBJECTIVE;
			ship.objectives = objectives;
			if (!behaviors.items.empty())
			{
				ship.objectives.release_all();
				ship.init_metabehavior.id = ID_LOCAL_OBJECTIVE;

				COMPTR<MetaBehavior> behavior;
				CreateMetaBehavior(static_cast<const MetaBehaviorInfo*>(behaviors.items.front()), behavior);
				ship.behavior = static_cast<MetaBehavior*>(behavior);
			}
			ships.push_back(ship);
			objectives.release_all();
		}
		else if (ini.is_header("MsnRandEncSave"))
		{
			MissionStoredEncounter encounter;

			while (ini.read_value())
			{
				if (ini.is_value("rand_enc_owner"))
				{
					encounter.owner.id = ini.get_value_int(0);
				}
				else if (ini.is_value("position"))
				{
					encounter.transform.translation = Vector(static_cast<float>(ini.value_num(0)),
						static_cast<float>(ini.value_num(1)), static_cast<float>(ini.value_num(2)));
				}
				else if (ini.is_value("ol_priority"))
				{
					encounter.ol_priority = ini.get_value_int(0);
				}
				else if (ini.is_value("orientation"))
				{
					encounter.transform.set_orientation(ReadOrientation(ini));
				}
				else if (ini.is_value("hit_pts"))
				{
					encounter.hit_pts = ini.get_value_int(0);
				}
				else if (ini.is_value("num_ships"))
				{
					encounter.num_ships = ini.get_value_int(0);
				}
				else if (ini.is_value("ship_type"))
				{
					VectorSet<unsigned int> classes;
					for (int i = 0; i < 32 && strcmp(ini.get_value_string(i), "END") != 0; i++)
					{
						classes.insert(ini.get_value_int(i));
					}
					encounter.ship_types.push_back(MissionStoredEncounter::ShipType(classes, 1.0f));
				}
				else if (ini.is_value("names"))
				{
					for (int i = 0; i < 32 && strcmp(ini.get_value_string(i), "END") != 0; i++)
					{
						encounter.names.push_back(TString<48>(ini.get_value_string(i)));
					}
				}
			}

			encounter.objectives = objectives;
			stored_encounters.push_back(encounter);
			objectives.release_all();
		}
		else if (ini.is_header("MsnWingSave"))
		{
			MissionFormation wing;

			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					wing.nickname = ini.get_value_string(0);
				}
				else if (ini.is_value("position"))
				{
					wing.transform.translation = Vector(static_cast<float>(ini.value_num(0)),
						static_cast<float>(ini.value_num(1)), static_cast<float>(ini.value_num(2)));
				}
				else if (ini.is_value("orientation"))
				{
					wing.transform.set_orientation(ReadOrientation(ini));
				}
				else if (ini.is_value("arrival_obj"))
				{
					wing.arrival_obj = ini.get_value_int(0);
				}
				else if (ini.is_value("formation"))
				{
					wing.formation.id = ini.get_value_int(0);
				}
			}

			wing.ships = ships;
			ships.clear();
			stored_formations.push_back(wing);
		}
		else if (ini.is_header("MsnSolarSave"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("solar_name"))
				{
					stored_solars.push_back(TString<48>(ini.get_value_string(0)));
				}
			}
		}
		else if (ini.is_header("MarkObj"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("name"))
				{
					marked_objects.push_back(TString<48>(ini.get_value_string(0)));
				}
			}
		}
		else if (ini.is_header("Invulnerables"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("invulnerable"))
				{
					const bool flag = ini.get_value_bool(2);
					const float value = static_cast<float>(ini.value_num(1));
					invulnerables.push_back(MissionInvulnerable(TString<48>(ini.get_indexed_value(0)), value, flag));
				}
			}
		}
		else if (ini.is_header("Decloaked"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("decloaked"))
				{
					decloaked_objects.push_back(TString<48>(ini.get_value_string(0)));
				}
			}
		}
		else if (ini.is_header("MsnVibeInfo"))
		{
			read_vibe_info(ini);
		}
	}
}

// A [RandomEncounter] section: "enabled" switches the random encounter of
// the nickname on or off (off: the ships it already counted); the one
// named "RandomMission" adds an encounter of an "encounter_type" instead.
void Mission::read_random_encounter(INI_Reader& ini)
{
	char nickname[32];

	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			strncpy(nickname, ini.get_value_string(0), sizeof(nickname));
		}
		else if (ini.is_value("enabled"))
		{
			if (_stricmp(nickname, "RandomMission") == 0)
			{
				continue;
			}

			for (MissionRandomEncounter& encounter : random_encounters)
			{
				if (_stricmp(encounter.name, nickname) == 0)
				{
					encounter.enabled = ini.get_value_bool(0);
					if (encounter.enabled)
					{
						encounter.ships_joined = 0;
					}
					else if (!ini.is_value_empty(1))
					{
						encounter.ships_joined = ini.get_value_int(1);
					}
				}
			}
		}
		else if (ini.is_value("encounter_type") && _stricmp(nickname, "RandomMission") == 0)
		{
			const char* type = ini.get_value_string(0);
			MissionRandomEncounter encounter;
			encounter.name = nickname;
			encounter.enabled = false;

			if (strcmp(type, "TL_Attack") == 0)
			{
				CreateEncounterParams("TLParams", encounter.params);
				CreateEncounterPzr("TLPzr", encounter.pzr);
				encounter.pzr->read(encounter.params, ini);
			}
			else if (strcmp(type, "SP_Attack") == 0)
			{
				CreateEncounterParams("SPParams", encounter.params);
				CreateEncounterPzr("SPPzr", encounter.pzr);
				encounter.pzr->read(encounter.params, ini);
			}

			// Another type makes no parameters: the encounter is skipped.
			if (encounter.params != nullptr)
			{
				encounter.params->client = id;
				encounter.params->player = owner_player;
				random_encounters.push_back(encounter);
			}
		}
	}
}

void Mission::save_random_encounters(FILE* file)
{
	for (MissionRandomEncounter& encounter : random_encounters)
	{
		fprintf(file, "[RandomEncounter]\n");
		fprintf(file, "nickname = %s\n", static_cast<const char*>(encounter.name));
		fprintf(file, "enabled = %d, %d\n", encounter.enabled ? 1 : 0, encounter.ships_joined);
		encounter.params->dump(file);
		fprintf(file, "\n");
	}
}

// ---- Storing and restoring the mission's objects ---------------------------------

// The NPC ships of the mission into the save records: a random encounter's
// ships into its encounter's record (stored_encounters, one per group leader), a
// ship without a leader into a copy of its formation's record (stored_formations),
// the ships of a group into one record per leader (in the order of their
// formation positions); the solars in the player's system by name
// (stored_solars). Then the vibes.
void Mission::store_objects()
{
	stored_formations.clear();
	stored_encounters.clear();
	stored_solars.clear();

	std::multimap<int, NpcShip*> followers;
	std::list<int> leaders;

	SystemInfo* system = nullptr;
	if (FindPlayer(owner_client))
	{
		system = owner_player->get_system();
	}

	for (std::map<unsigned int, NpcShip*>::iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
	{
		NpcShip* npc = it->second;

		if (npc->has_label(ID_MISSION_RANDOM_ENCOUNTER))
		{
			for (MissionRandomEncounter& wing : random_encounters)
			{
				if (!npc->has_label(wing.id.id))
				{
					continue;
				}

				// One record per group; the leader's (or a lone ship's)
				// place, health and directives are the record's.
				std::list<MissionStoredEncounter>::iterator record = stored_encounters.begin();
				bool found = false;
				for (; record != stored_encounters.end(); ++record)
				{
					if (record->leader == npc->get_leader_id())
					{
						found = true;
						break;
					}
				}
				if (!found)
				{
					stored_encounters.push_back(MissionStoredEncounter());
					record = std::prev(stored_encounters.end());
					record->owner = wing.id;
					record->leader = npc->get_leader_id();
					record->ol_priority = npc->get_priority();
					record->num_ships = 1;
				}
				else
				{
					record->num_ships++;
				}

				VectorSet<unsigned int> classes;
				classes.assign(npc->members.begin(), npc->members.end());
				record->ship_types.push_back(MissionStoredEncounter::ShipType(classes, 1.0f));
				record->names.push_back(npc->nickname);

				if (npc->formation_position == 0 || npc->leader == -1)
				{
					record->transform.translation = npc->get_position();
					record->transform.set_orientation(npc->get_orientation());
					if (found)
					{
						record->ol_priority = npc->get_priority();
					}
					record->hit_pts = GetHitPoints(npc);

					if (npc->behavior)
					{
						record->behavior = npc->behavior;
						record->behavior->set_owner(nullptr);
					}
					else
					{
						AssignDirectives(record->objectives, npc->get_directives());
					}
				}
				break;
			}
		}
		else if (npc->despawn_time == NPC_UNSET)
		{
			const int leader = npc->leader;
			if (leader != -1)
			{
				followers.insert(std::multimap<int, NpcShip*>::value_type(leader, npc));
				if (std::find(leaders.begin(), leaders.end(), leader) == leaders.end())
				{
					leaders.push_back(leader);
				}
				continue;
			}

			MissionFormation* source = find_formation(npc->nickname);
			if (source == nullptr)
			{
				continue;
			}

			stored_formations.push_back(*source);
			MissionFormation& formation = stored_formations.back();

			const Formation* shape = reinterpret_cast<const Formation*>(npc->formation);
			if (shape)
			{
				formation.formation = shape->id;
			}

			// As shipped: a formation's ship always has a record.
			MissionShip* record = find_msn_ship(npc->nickname);
			record->ol_priority = npc->get_priority();
			record->hit_points = GetHitPoints(npc);

			SystemInfo* ship_system = npc->get_system();
			if (ship_system)
			{
				if (system && ship_system->get_id() == system->get_id())
				{
					formation.transform.translation = npc->get_position();
					formation.transform.set_orientation(npc->get_orientation());
				}
			}
			else if (record->jumper)
			{
				formation.arrival_obj = jump_gate;
			}

			formation.ships.clear();
			record->hit_points = GetHitPoints(npc);
			formation.ships.push_back(*record);
			StoreShip(formation.ships.front(), npc);
		}
	}

	for (int leader : leaders)
	{
		stored_formations.push_back(MissionFormation());
		MissionFormation& formation = stored_formations.back();

		MissionFormation* source = nullptr;
		std::vector<MissionShip> ships;

		std::multimap<int, NpcShip*>::iterator last = followers.upper_bound(leader);
		for (std::multimap<int, NpcShip*>::iterator follower = followers.lower_bound(leader); follower != last;
			++follower)
		{
			NpcShip* npc = follower->second;
			if (npc->has_label(ID_MISSION_RANDOM_ENCOUNTER))
			{
				break;
			}

			MissionShip* record = find_msn_ship(npc->nickname);
			if (!record)
			{
				continue;
			}

			record->ol_priority = npc->get_priority();
			record->hit_points = GetHitPoints(npc);

			if (npc->formation_position != 0 && npc->leader != -1)
			{
				ships.push_back(*record);
				continue;
			}

			// The group's leader: the formation is its.
			source = find_formation(npc->nickname);
			if (!source)
			{
				break;
			}
			formation = *source;

			const Formation* shape = reinterpret_cast<const Formation*>(npc->formation);
			if (shape)
			{
				formation.formation = shape->id;
			}

			SystemInfo* ship_system = npc->get_system();
			if (ship_system)
			{
				if (system && ship_system->get_id() == system->get_id())
				{
					formation.transform.translation = npc->get_position();
					formation.transform.set_orientation(npc->get_orientation());
				}
			}
			else if (record->jumper)
			{
				formation.arrival_obj = jump_gate;
			}

			ships.insert(ships.begin(), *record);
			StoreShip(ships.front(), npc);
		}

		if (source)
		{
			formation.ships = ships;
		}

		std::sort(formation.ships.begin(), formation.ships.end(), FormationPositionLess{ this });
	}

	for (const MissionSolar& solar : solars)
	{
		if (system && system->get_id() == solar.system && solar.state == 1)
		{
			stored_solars.push_back(solar.name);
		}
	}

	make_vibes();
}

// The stored records made into objects again (the player launches): the
// wings with their hit points (or full ones, 'keep_hit_points' false), the
// random encounters' ships; the leader of each wing gets its behaviour or
// directives back.
void Mission::restore_objects(bool keep_hit_points)
{
	for (MissionFormation& wing : stored_formations)
	{
		if (!keep_hit_points)
		{
			for (MissionShip& ship : wing.ships)
			{
				ship.hit_points = -1;
			}
		}
		spawn_formation(wing);
	}

	for (MissionStoredEncounter& encounter : stored_encounters)
	{
		for (MissionRandomEncounter& wing : random_encounters)
		{
			if (encounter.owner.id == wing.id.id)
			{
				wing.params->create_ships(encounter.transform, encounter.num_ships,
					ToDirectiveList(encounter.objectives), &encounter.ship_types, &encounter.names,
					static_cast<pub::AI::DirectivePriority>(encounter.ol_priority), 0);
				break;
			}
		}
	}

	for (MissionFormation& wing : stored_formations)
	{
		if (wing.ships.empty())
		{
			continue;
		}

		MissionShip& leader = wing.ships.front();
		NpcShip* ship = find_ship(leader.nickname);
		if (ship == nullptr)
		{
			continue;
		}

		if (leader.behavior.object)
		{
			ship->set_behavior(static_cast<MetaBehavior*>(leader.behavior.object), true, true);
		}
		else
		{
			ship->set_directives(ToDirectiveList(leader.objectives), ship->get_priority());
		}
	}

	stored_formations.clear();
	stored_encounters.clear();
}
