#include <string.h>

#include <Common/INI_Reader.h>
#include <x86math/Quaternion.h>

#include "Mission/Mission.h"
#include "PlayerClasses.h"

/*
 * Mission/MissionIni.cpp
 *
 * The sections of a mission's INI: [MsnLoot], [MsnSolar], [MsnShip] /
 * [MsnFormation], [MsnRandEnc], [ObjList], [MetaBehavior], [Dialog],
 * [Mission] and [NNObjective].
 */

namespace
{
	// An "orientation" line: a quaternion (w, x, y, z), normalised.
	Quaternion ReadQuaternion(INI_Reader& ini)
	{
		Quaternion q(static_cast<float>(ini.value_num(0)), static_cast<float>(ini.value_num(1)),
			static_cast<float>(ini.value_num(2)), static_cast<float>(ini.value_num(3)));
		q.normalize();
		return q;
	}

	// A "position" / "velocity" line.
	Vector ReadVector(INI_Reader& ini)
	{
		return Vector(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
	}

	// The parameters of a random encounter of an "encounter_type"
	// ("TL_Attack", "SP_Attack"; another one leaves them null, and
	// read_ini skips the encounter).
	void CreateRandomEncounter(MissionRandomEncounter& encounter, const char* type, INI_Reader& ini)
	{
		if (_stricmp(type, "TL_Attack") == 0)
		{
			CreateEncounterParams("TLParams", encounter.params);
			CreateEncounterPzr("TLPzr", encounter.pzr);
			encounter.pzr->read(encounter.params, ini);
		}
		else if (_stricmp(type, "SP_Attack") == 0)
		{
			CreateEncounterParams("SPParams", encounter.params);
			CreateEncounterPzr("SPPzr", encounter.pzr);
			encounter.pzr->read(encounter.params, ini);
		}
	}
}

void Mission::read_ini(INI_Reader& ini)
{
	ini.reset();
	mission_title.clear();
	mission_offer.clear();

	while (ini.read_header())
	{
		if (ini.is_header("MsnLoot"))
		{
			loots.push_back(MissionLoot());
			MissionLoot& loot = loots.back();

			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					loot.name = ini.get_value_string(0);
					loot.labels.push_back(CreateID(loot.name));
				}
				else if (ini.is_value("archetype"))
				{
					const TString<64> archetype = ini.get_value_string(0);
					pub::GetEquipmentID(loot.loot.archID, archetype);
				}
				else if (ini.is_value("string_id"))
				{
					loot.loot.infocard = ini.get_value_int(0);
				}
				else if (ini.is_value("position"))
				{
					loot.loot.position = ReadVector(ini);
				}
				else if (ini.is_value("rel_pos_obj"))
				{
					loot.rel_object = ini.get_value_string(0);
					loot.rel_pos = true;
				}
				else if (ini.is_value("rel_pos_offset"))
				{
					loot.rel_offset = Vector(static_cast<float>(ini.value_num(0)), static_cast<float>(ini.value_num(1)),
						static_cast<float>(ini.value_num(2)));
				}
				else if (ini.is_value("orientation"))
				{
					loot.loot.orientation = Matrix(ReadQuaternion(ini));
				}
				else if (ini.is_value("velocity"))
				{
					loot.loot.velocity = ReadVector(ini);
				}
				else if (ini.is_value("angular_velocity"))
				{
					loot.loot.angularVelocity = ReadVector(ini);
				}
				else if (ini.is_value("equip_amount"))
				{
					loot.loot.count = ini.get_value_int(0);
				}
				else if (ini.is_value("health"))
				{
					loot.loot.hitPtsPercentage = ini.get_value_float(0);
				}
				else if (ini.is_value("label"))
				{
					loot.labels.push_back(CreateID(ini.get_value_string(0)));
				}
				else if (ini.is_value("can_jettison"))
				{
					loot.mission_loot = !ini.get_value_bool(0);
				}
			}
		}
		else if (ini.is_header("MsnSolar"))
		{
			solars.push_back(MissionSolar());
			MissionSolar& solar = solars.back();

			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					solar.name = ini.get_value_string();
					solar.labels.push_back(CreateID(solar.name));
				}
				else if (ini.is_value("position"))
				{
					solar.transform.set_position(static_cast<float>(ini.value_num(0)), static_cast<float>(ini.value_num(1)),
						static_cast<float>(ini.value_num(2)));
				}
				else if (ini.is_value("orientation"))
				{
					solar.transform.set_orientation(ReadQuaternion(ini));
				}
				else if (ini.is_value("faction"))
				{
					pub::Reputation::GetReputationGroup(solar.faction, ini.get_value_string());
				}
				else if (ini.is_value("string_id"))
				{
					solar.text.begin_mad_lib(ini.get_value_int(0));
					solar.text.end_mad_lib();
				}
				else if (ini.is_value("pilot"))
				{
					if (LoadPilotPersonality(CreateID(ini.get_value_string(0)), solar.personality))
					{
						solar.has_pilot = true;
					}
				}
				else if (ini.is_value("archetype"))
				{
					solar.archetype = pub::GetNicknameId(ini.get_value_string());
				}
				else if (ini.is_value("loadout"))
				{
					pub::GetLoadoutID(solar.loadout, ini.get_value_string());
				}
				else if (ini.is_value("system"))
				{
					pub::GetSystemID(solar.system, ini.get_value_string(0));
				}
				else if (ini.is_value("base"))
				{
					pub::GetBaseID(solar.base, ini.get_value_string());
				}
				else if (ini.is_value("voice"))
				{
					pub::GetVoiceID(solar.voice, ini.get_value_string(0));
				}
				else if (ini.is_value("radius"))
				{
					solar.radius = static_cast<float>(ini.value_num(0));
				}
				else if (ini.is_value("label"))
				{
					solar.labels.push_back(CreateID(ini.get_value_string()));
				}
				else if (ini.is_value("costume"))
				{
					ReadSpaceCostume(solar.costume, ini);
				}
				else if (ini.is_value("visit"))
				{
					// The solar cannot be visited (0x80, the visit flag the
					// universe's solars have for "unknowable").
					if (_stricmp(ini.get_value_string(0), "unknowable") == 0)
					{
						solar.visit = 0x80;
					}
				}
			}
		}
		else if (ini.is_header("MsnShip") || ini.is_header("MsnFormation"))
		{
			formations.push_back(MissionFormation());
			read_ship(ini, formations.back(), formations);
		}
		else if (ini.is_header("MsnRandEnc"))
		{
			MissionRandomEncounter encounter;
			encounter.enabled = false;

			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					encounter.name = ini.get_value_string(0);
					encounter.id = ini.get_value_string(0);
				}
				else if (ini.is_value("encounter_type"))
				{
					CreateRandomEncounter(encounter, ini.get_value_string(0), ini);
					if (encounter.params != nullptr)
					{
						encounter.params->ids.push_back(encounter.id.id);
						encounter.params->ids.push_back(ID_MISSION_RANDOM_ENCOUNTER);
						encounter.params->client = id;
						encounter.params->player = owner_player;
					}
				}
			}

			// An encounter without parameters (an unknown type) is skipped.
			if (encounter.params != nullptr)
			{
				random_encounters.push_back(encounter);
			}
		}
		else if (ini.is_header("ObjList"))
		{
			RefList objects;
			ID_String nickname;
			ReadObjList(ini, objects, nickname);
			obj_lists.insert(std::map<unsigned int, RefList>::value_type(nickname.get_id(), objects));
		}
		else if (ini.is_header("MetaBehavior"))
		{
			RefList behaviors;
			ID_String nickname;
			ReadMetaBehaviorDefs(ini, behaviors, nickname);
			meta_behaviors.insert(std::map<unsigned int, RefList>::value_type(nickname.get_id(), behaviors));
		}
		else if (ini.is_header("Dialog"))
		{
			ini.read_value();
			if (ini.is_value("nickname"))
			{
				const unsigned int nickname = CreateID(ini.get_value_string(0));
				Dialog dialog(id);
				dialog.read(ini);
				g_dialogs.insert(std::map<unsigned int, Dialog>::value_type(nickname, dialog));
			}
		}
		else if (ini.is_header("Mission"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("mission_title"))
				{
					mission_title.begin_mad_lib(ini.get_value_int(0));
					mission_title.end_mad_lib();
				}
				else if (ini.is_value("mission_offer"))
				{
					mission_offer.begin_mad_lib(ini.get_value_int(0));
					mission_offer.end_mad_lib();
				}
				else if (ini.is_value("reward"))
				{
					reward = ini.get_value_int(0);
				}
				else if (ini.is_value("npc_ship_file"))
				{
					INI_Reader npc_ini;
					OpenDataIni(ini.get_value_string(0), npc_ini);
					LoadNpcShipArchs(npc_ini, npc_ship_archs);
					npc_ini.close();
				}
			}
		}
		else if (ini.is_header("NNObjective"))
		{
			ReadObjective(ini, this, first_player()->objectives);
		}
	}
}

// A [MsnShip] / [MsnFormation] section into 'ship'. Its values describe the
// formation and its last member, which the section starts with; "formation"
// drops that member (the formation's ships come from "ship" lines), and
// "ship" takes the first member of an earlier [MsnShip] (that record is
// removed from 'ships'). Member values after them go to 'dropped'.
void Mission::read_ship(INI_Reader& ini, MissionFormation& ship, std::list<MissionFormation>& ships)
{
	ship.ships.push_back(MissionShip());
	MissionShip* member = &ship.ships.back();
	MissionShip dropped;

	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			ship.nickname = ini.get_value_string();
			member->nickname = ship.nickname;
			member->labels.push_back(CreateID(ini.get_value_string()));
		}
		else if (ini.is_value("npc"))
		{
			member->npc_nickname = ini.get_value_string();
		}
		else if (ini.is_value("random_name"))
		{
			member->random_name = ini.get_bool(0);
		}
		else if (ini.is_value("label"))
		{
			member->labels.push_back(CreateID(ini.get_value_string()));
		}
		else if (ini.is_value("init_objectives"))
		{
			// Directives or a behaviour, whichever comes first.
			if (member->init_metabehavior.IsEmpty())
			{
				member->init_objectives = ini.get_value_string(0);
			}
		}
		else if (ini.is_value("init_metabehavior"))
		{
			if (member->init_objectives.IsEmpty())
			{
				member->init_metabehavior = ini.get_value_string(0);
			}
		}
		else if (ini.is_value("jumper"))
		{
			const bool jumper = ini.get_bool(0);
			member->jumper = jumper;
			member->original_jump_flag = jumper;
		}
		else if (ini.is_value("cargo"))
		{
			unsigned int good;
			if (pub::GetGoodID(good, ini.get_value_string(0)) == 0)
			{
				member->cargo.push_back(std::pair<unsigned int, unsigned int>(good,
					static_cast<unsigned int>(ini.value_num(1))));
			}
		}
		else if (ini.is_value("hit_points"))
		{
			const int hit_points = ini.get_value_int(0);
			member->hit_points = hit_points;
			member->initial_hit_points = hit_points;
		}
		else if (ini.is_value("radius"))
		{
			member->radius = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("system"))
		{
			unsigned int system;
			if (pub::GetSystemID(system, ini.get_value_string(0)) == 0)
			{
				SystemInfo* info = GetSystemInfo(system);
				if (info != nullptr)
				{
					ship.system = info;
				}
			}
		}
		else if (ini.is_value("position"))
		{
			ship.transform.set_position(static_cast<float>(ini.value_num(0)), static_cast<float>(ini.value_num(1)),
				static_cast<float>(ini.value_num(2)));
		}
		else if (ini.is_value("rel_pos"))
		{
			ship.rel_pos = true;
			ship.rel_angle = static_cast<float>(ini.value_num(0)) * MUL_DEG_TO_RAD;
			ship.rel_object = ini.get_value_string(1);
			if (!ini.is_value_empty(2))
			{
				ship.rel_distance = static_cast<float>(ini.value_num(2));
			}
		}
		else if (ini.is_value("orientation"))
		{
			ship.has_orientation = true;
			ship.transform.set_orientation(ReadQuaternion(ini));
		}
		else if (ini.is_value("arrival_obj"))
		{
			// Ships that arrive need no free place.
			for (MissionShip& arriving : ship.ships)
			{
				arriving.radius = 0.0f;
			}
			ship.arrival_object = ini.get_value_string(0);
			if (!ini.is_value_empty(1))
			{
				ship.arrival_index = ini.get_value_int(1);
			}
		}
		else if (ini.is_value("formation"))
		{
			if (member != &dropped)
			{
				ship.ships.pop_back();
				member = &dropped;
			}
			ship.formation = ini.get_value_string(0);
		}
		else if (ini.is_value("ship"))
		{
			if (member != &dropped)
			{
				ship.ships.pop_back();
				member = &dropped;
			}

			const TString<48> name = ini.get_value_string(0);
			for (std::list<MissionFormation>::iterator it = ships.begin(); it != ships.end(); ++it)
			{
				if (name == it->nickname && !it->ships.empty())
				{
					ship.ships.push_back(it->ships.front());
					ships.erase(it);
					break;
				}
			}
		}
	}
}
