#include <float.h>
#include <math.h>
#include <stdio.h>
#include <string.h>

#include <algorithm>

#include <Common/Common.h>
#include <Common/ObjectType.h>

#include "SystemInfo/SystemInfo.h"

/*
 * SystemData.cpp
 *
 * The systems of the universe (one SystemInfo each, by id) and what a
 * SystemInfo reads of its system: the NPC objects of the system file, and -
 * counted, while the system is used - its local faction, jump gates and holes,
 * trade lane rings, zones with their patrol paths and the zones' encounters.
 */

namespace
{
	// The systems by id.
	std::map<unsigned int, SystemInfo> systems;

	// One SystemInfo for every system of the universe.
	void CreateSystemInfos()
	{
		unsigned int system = 0;
		while (pub::NextSystemID(system))
		{
			systems.insert(std::map<unsigned int, SystemInfo>::value_type(system, SystemInfo(system)));
		}
	}
}

// ---- The systems ----------------------------------------------------------------

std::map<unsigned int, SystemInfo>& GetSystemInfos()
{
	return systems;
}

SystemInfo* GetSystemInfo(const unsigned int& system)
{
	std::map<unsigned int, SystemInfo>::iterator it = systems.find(system);
	return it != systems.end() ? &it->second : nullptr;
}

void ClearSystemInfos()
{
	systems.clear();
}

void LoadSystemData(INI_Reader& ini)
{
	ClearSystemInfos();
	CreateSystemInfos();

	while (ini.read_header())
	{
		if (!ini.is_header("DynSysInfo"))
		{
			continue;
		}

		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				unsigned int system;
				pub::GetSystemID(system, ini.get_value_string());

				SystemInfo* info = GetSystemInfo(system);
				if (info != nullptr)
				{
					info->load_dyn(ini);
				}
				break;
			}
		}
	}
}

// The systems have nothing to save.
void SaveSystemData(FILE*)
{
}

// ---- SystemInfo -------------------------------------------------------------------

SystemInfo::SystemInfo(const unsigned int& id) : system_id(id), use_count(0), local_faction(0), rpop_solar_detection(true),
	encounter_params(nullptr)
{
}

SystemInfo::~SystemInfo()
{
}

SystemZone* SystemInfo::find_zone(unsigned int zone)
{
	std::map<unsigned int, SystemZone*>::iterator it = zones.find(zone);
	return it != zones.end() ? it->second : nullptr;
}

// The smallest zone of the system that 'position' is in (null if none).
SystemZone* SystemInfo::find_smallest_zone(const Vector& position)
{
	SystemZone* smallest = nullptr;
	float smallest_radius = FLT_MAX;
	unsigned int found[8];
	unsigned int count;

	pub::System::InZones(system_id, position, 0.0f, found, 8, count);
	for (unsigned int i = 0; i < count; i++)
	{
		SystemZone* zone = find_zone(found[i]);
		if (zone != nullptr)
		{
			float radius = zone->get_radius();
			if (radius < smallest_radius)
			{
				smallest_radius = radius;
				smallest = zone;
			}
		}
	}
	return smallest;
}

// The NPC objects of the system file's "Object" blocks - those with a
// nickname and something to do: a state graph, a base, a docking target, a
// reputation or a comm prefix - and the [SystemInfo] section's
// "rpop_solar_detection".
void SystemInfo::read_objects(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (ini.is_header("Object"))
		{
			NpcPersonalityInfo info;
			info.system = this;
			while (ini.read_value())
			{
				NpcPersonality::read_value(ini, info);
			}

			bool dockable;
			if (info.nickname.len && !info.base)
			{
				unsigned int dock;
				pub::SpaceObj::GetDockingTarget(pub::GetNicknameId(info.nickname), dock);
				dockable = dock != 0;
			}
			else
			{
				dockable = info.base != nullptr;
			}

			if (info.nickname.len && (info.state_graph != -1 || info.base || dockable || info.rep_group != -1 ||
				info.msgIdPrefix.len))
			{
				objects.push_back(NpcPersonality(&info));
			}
		}
		else if (ini.is_header("SystemInfo"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("rpop_solar_detection"))
				{
					rpop_solar_detection = ini.get_value_bool(0);
				}
			}
		}
	}

	ini.reset();
}

// The system's data is used. The first use reads the system file ('ini', or
// a reader of the system's own): the local faction, the jump gates / holes,
// the trade lane rings, the zones with their path points and - 'full' - the
// encounters of the zones.
void SystemInfo::load(INI_Reader* ini, bool full)
{
	if (use_count++ != 0)
	{
		return;
	}

	INI_Reader system_ini;
	if (ini == nullptr)
	{
		ini = &system_ini;
		pub::BuildSystemReader(system_ini, system_id);
	}

	local_faction = 0;

	std::map<unsigned int, TradeLaneRingInfo> rings;

	if (full)
	{
		encounter_params = new SystemEncounters;
	}

	while (ini->read_header())
	{
		if (ini->is_header("System") || ini->is_header("SystemInfo"))
		{
			while (ini->read_value())
			{
				if (ini->is_value("local_faction"))
				{
					pub::Reputation::GetReputationGroup(local_faction, ini->get_value_string());
				}
			}
		}
		else if (full && ini->is_header("EncounterParameters"))
		{
			// "nickname", then "filename".
			ini->read_value();
			ID_String nickname(ini->get_value_string());
			ini->read_value();
			TString<260> file;
			file = ini->get_value_string();

			INI_Reader encounter_ini;
			if (OpenDataIni(file, encounter_ini))
			{
				encounter_params->encounters[nickname.get_id()] = new Encounter(encounter_ini, nickname, system_id);
			}
		}
		else if (ini->is_header("Object"))
		{
			TradeLaneRingInfo ring;
			bool is_ring = false;
			bool is_gate = false;
			bool is_hole = false;
			unsigned int goto_system = 0;
			unsigned int goto_object = 0;

			while (ini->read_value())
			{
				if (ini->is_value("nickname"))
				{
					ring.ring = pub::GetNicknameId(ini->get_value_string(0));
				}
				else if (ini->is_value("pos"))
				{
					ring.position = Vector(ini->get_value_float(0), ini->get_value_float(1), ini->get_value_float(2));
				}
				else if (ini->is_value("rotate"))
				{
					ring.transform = EulerMatrix(Vector(ini->get_value_float(0), ini->get_value_float(1),
						ini->get_value_float(2)));
				}
				else if (ini->is_value("archetype"))
				{
					// Only rings, gates and holes are of interest: the rest of
					// any other object's values is skipped.
					const char* archetype = ini->get_value_string(0);
					if (!_stricmp("Trade_Lane_Ring", archetype))
					{
						is_ring = true;
					}
					else if (!_stricmp("jumpgate", archetype))
					{
						is_gate = true;
					}
					else if (!_stricmp("jumphole", archetype))
					{
						is_hole = true;
					}
					else
					{
						break;
					}
				}
				else if (ini->is_value("prev_ring"))
				{
					ring.prev_ring = pub::GetNicknameId(ini->get_value_string(0));
				}
				else if (ini->is_value("next_ring"))
				{
					ring.next_ring = pub::GetNicknameId(ini->get_value_string(0));
				}
				else if (ini->is_value("goto"))
				{
					pub::GetSystemID(goto_system, ini->get_value_string(0));
					goto_object = pub::GetNicknameId(ini->get_value_string(1));
				}
				else if (ini->is_value("reputation"))
				{
					pub::Reputation::GetReputationGroup(ring.reputation, ini->get_value_string(0));
				}
			}

			if (is_ring)
			{
				rings.insert(std::map<unsigned int, TradeLaneRingInfo>::value_type(ring.ring, ring));
			}

			if (is_gate || is_hole)
			{
				SystemConnection connection;
				connection.object = ring.ring;
				connection.type = is_gate ? 1 : 2;
				connection.position = ring.position;
				connection.system = goto_system;
				connection.destination = goto_object;
				connections.push_back(connection);
			}
		}
	}

	// The zones read the encounters of encounter_params (ZonePopulation::read).
	std::vector<SystemPathLabel> points;
	SystemZoneReader reader(this, full, &zone_list, &points);

	pub::System::EnumerateZones(system_id, reader);
	if (full)
	{
		delete encounter_params;
		encounter_params = nullptr;
	}

	zones.clear();
	for (SystemZone& zone : zone_list)
	{
		zones[zone.zone] = &zone;
	}

	build_paths(points);
	build_trade_lanes(rings);
	if (full)
	{
		for (SystemZone& zone : zone_list)
		{
			if (zone.population.populated)
			{
				zone.population.update_encounters();
			}
		}
	}
}

void SystemInfo::load(bool full)
{
	load(nullptr, full);
}

// A use of the system's data ends; the last one drops the zones and the jump
// connections.
void SystemInfo::unload()
{
	use_count--;
	if (use_count == 0)
	{
		connections.clear();
		zones.clear();
		zone_list.clear();
	}
}

// The system becomes active (a player is in it): its NPC objects, its data,
// the state graphs.
void SystemInfo::activate()
{
	INI_Reader ini;

	pub::BuildSystemReader(ini, system_id);
	read_objects(ini);
	if (pub::SinglePlayer())
	{
		SetRpopSolarDetection(rpop_solar_detection);
	}
	ini.reset();
	load(&ini, true);
	load_trade_lanes();
	for (NpcPersonality& object : objects)
	{
		object.submit_state(true);
	}
}

// The system becomes inactive: its NPC ships and solars go, its NPC objects
// too.
void SystemInfo::deactivate()
{
	despawn_all();
	for (NpcPersonality& object : objects)
	{
		object.submit_state(false);
		object.delete_rep();
	}

	objects.clear();
	solars.clear();
	far_solars.clear();
	if (pub::SinglePlayer())
	{
		SetRpopSolarDetection(true);
	}
	unload();
}

// The zone encounter of an id (it must be known; only while load reads the
// zones).
void SystemInfo::get_zone_encounter(unsigned int id, Encounter& encounter)
{
	encounter = encounter_params->get(id);
}

// The patrol paths of the zones' path points (one per path label, its zones
// in label order), the paths of the zones, and the solars near the paths;
// the number of paths.
int SystemInfo::build_paths(std::vector<SystemPathLabel>& points)
{
	std::sort(points.begin(), points.end(), SystemPathLabelLess());
	patrol_paths.clear();
	while (!points.empty())
	{
		std::vector<SystemPathLabel>::iterator first = points.begin();
		std::vector<SystemPathLabel>::iterator last = first;
		unsigned int label = first->label.get_id();
		while (last != points.end() && last->label.get_id() == label)
		{
			++last;
		}

		SystemPathLabel* const begin = &*first;
		SystemPathLabel* const end = begin + (last - first);
		patrol_paths.push_back(SystemPatrolPath(begin, end, this));
		points.erase(first, last);
	}

	for (SystemPatrolPath& path : patrol_paths)
	{
		std::vector<unsigned int> path_zones;
		path.get_zones(path_zones);
		for (unsigned int zone : path_zones)
		{
			find_zone(zone)->set_path(&path);
		}
	}

	unsigned int objects[32];
	unsigned int count;
	pub::System::ScanObjects(system_id, objects, 32, Vector(0.0f, 0.0f, 0.0f), -1.0f,
		OBJ_DOCKING_RING | OBJ_STATION | OBJ_GATES | OBJ_CAPITAL | OBJ_MINING, count);

	float range = sqrtf(PATH_OBJECT_RANGE_SQUARED);
	for (unsigned int i = 0; i < count; i++)
	{
		Vector position;
		Matrix orientation;
		unsigned int zone_ids[75];
		unsigned int zone_count;

		pub::SpaceObj::GetLocation(objects[i], position, orientation);
		pub::System::InZones(system_id, position, range, zone_ids, 75, zone_count);

		VectorSet<SystemPatrolPath*> paths;
		for (unsigned int j = 0; j < zone_count; j++)
		{
			SystemZone* zone = find_zone(zone_ids[j]);
			if (zone != nullptr && zone->path != nullptr)
			{
				paths.insert(zone->get_path());
			}
		}

		for (SystemPatrolPath* path : paths)
		{
			path->add_object(objects[i], position);
		}
	}

	return static_cast<int>(patrol_paths.size());
}
