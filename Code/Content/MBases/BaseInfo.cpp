#include <Common/INI_Reader.h>

#include "MBases/MBases.h"

/*
 * BaseInfo.cpp
 *
 * The mission bases: a BaseInfo for every base of the universe, with the
 * values and BaseFaction sections of its mBase section in
 * missions\mBases.ini. While players are in a base (load / unload) it holds
 * the base's MVendor, GF_NPC and mRoom sections as well.
 */

namespace
{
	// The bases by id.
	std::map<unsigned int, BaseInfo> s_base_infos;

	// The weight of a BaseFaction section without "weight", and of a
	// "mission_type" without one.
	const float DEFAULT_FACTION_WEIGHT = -1.0f;
	const float DEFAULT_MISSION_WEIGHT = 1.0f;

	// Positions the reader behind the nickname of the base's MBase section
	// of missions\mBases.ini; false if there is none.
	bool FindMBase(INI_Reader& ini, unsigned int base)
	{
		if (!OpenDataIni("missions\\mBases.ini", ini))
		{
			return false;
		}

		char nickname[64];
		pub::GetBaseNickname(nickname, sizeof(nickname), base);
		while (ini.read_header())
		{
			if (!ini.is_header("MBase"))
			{
				continue;
			}

			while (ini.read_value())
			{
				if (ini.is_value("nickname") && _stricmp(nickname, ini.get_value_string()) == 0)
				{
					return true;
				}
			}
		}
		return false;
	}

	// One BaseInfo for every base of the universe, then the mBase sections of
	// missions\mBases.ini (the sections of an unknown base are skipped).
	void CreateBaseInfos()
	{
		unsigned int base = 0;
		while (pub::NextBaseID(base))
		{
			s_base_infos.try_emplace(base, base);
		}

		INI_Reader ini;
		if (OpenDataIni("missions\\mBases.ini", ini))
		{
			ini.read_header();
		}

		while (!ini.is_end() && ini.is_header("mBase"))
		{
			// The nickname is the section's first value; read_mbase reads the
			// rest up to the next mBase header.
			ini.read_value();
			if (pub::GetBaseID(base, ini.get_value_string()) == 0)
			{
				std::map<unsigned int, BaseInfo>::iterator it = s_base_infos.find(base);
				if (it != s_base_infos.end())
				{
					it->second.read_mbase(ini);
					continue;
				}
			}
			while (ini.read_header() && !ini.is_header("mBase"))
			{
			}
		}
	}

	// What pub::System::EnumerateObjects hands the objects of the base's
	// system to: the first one that docks with the base gives its nickname
	// id and position, and the enumeration stops.
	struct DockObjectFinder : public pub::System::SysObjEnumerator
	{
		DockObjectFinder(unsigned int base, Vector& position) : base(base), object(0), position(position)
		{
		}

		bool operator()(const pub::System::SysObj& obj) override
		{
			if (obj.dockWith != base)
			{
				return true;
			}
			object = pub::GetNicknameId(obj.nickname);
			position = obj.position;
			return false;
		}

		unsigned int base;
		unsigned int object;
		Vector& position;
	};
}

// ---- The bases --------------------------------------------------------------

void ClearBaseInfos()
{
	s_base_infos.clear();
}

void LoadBaseInfos(INI_Reader& ini)
{
	ClearBaseInfos();
	CreateBaseInfos();

	// The [DynBaseInfo] sections of the saved game: only their nickname is
	// looked at.
	while (ini.read_header())
	{
		if (!ini.is_header("DynBaseInfo"))
		{
			continue;
		}

		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				unsigned int base;
				pub::GetBaseID(base, ini.get_value_string());
				BaseInfo* info = FindBaseInfo(base);
				if (info != nullptr)
				{
					info->load_dyn(ini);
				}
				break;
			}
		}
	}
}

void SaveBaseInfos(FILE* file)
{
	// The bases have nothing to save.
}

BaseInfo* FindBaseInfo(const unsigned int& base)
{
	std::map<unsigned int, BaseInfo>::iterator it = s_base_infos.find(base);
	return it != s_base_infos.end() ? &it->second : nullptr;
}

// ---- BaseInfo -----------------------------------------------------------------

BaseInfo::BaseInfo(const unsigned int& base) : base(base), difficulty(10), users(0), local_faction(static_cast<unsigned int>(-1))
{
}

SystemInfo* BaseInfo::get_system() const
{
	unsigned int system;
	if (pub::GetSystem(system, base) == 0)
	{
		return GetSystemInfo(system);
	}
	return nullptr;
}

void BaseInfo::read_mbase(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("local_faction"))
		{
			pub::Reputation::GetReputationGroup(local_faction, ini.get_value_string());
		}
		else if (ini.is_value("diff"))
		{
			difficulty = ini.get_value_int(0);
		}
		else
		{
			read_comm_ini_data(ini);
		}
	}

	while (ini.read_header())
	{
		if (ini.is_header("BaseFaction"))
		{
			BaseFaction faction;
			float weight = DEFAULT_FACTION_WEIGHT;

			while (ini.read_value())
			{
				if (ini.is_value("faction"))
				{
					pub::Reputation::GetReputationGroup(faction.faction, ini.get_value_string());
				}
				else if (ini.is_value("weight"))
				{
					weight = ini.get_value_float(0);
				}
				else if (ini.is_value("mission_type"))
				{
					// Every mission type is a destroy mission (the name is not
					// read).
					NpcMission mission;
					mission.set_type("DestroyMission");
					mission.min_difficulty = ini.get_value_float(1);
					mission.max_difficulty = ini.get_value_float(2);

					const float mission_weight = !ini.is_value_empty(3) ? ini.get_value_float(3) : DEFAULT_MISSION_WEIGHT;
					if (AreMissionOffersOn())
					{
						faction.missions.push_back(std::pair<NpcMission, float>(mission, mission_weight));
					}
				}
				else if (ini.is_value("npc"))
				{
					faction.npcs.insert(CreateID(ini.get_value_string()));
				}
			}

			factions.push_back(std::pair<BaseFaction, float>(faction, weight));
		}
		else if (ini.is_header("mBase"))
		{
			break;
		}
	}
}

void BaseInfo::load(INI_Reader* ini)
{
	if (users++ != 0)
	{
		return;
	}

	INI_Reader reader;
	if (ini == nullptr)
	{
		FindMBase(reader, base);
		ini = &reader;
	}

	while (ini->read_header())
	{
		if (ini->is_header("MVendor"))
		{
			read_vendor(*ini);
		}
		else if (ini->is_header("GF_NPC"))
		{
			NpcRecord npc;
			ID_String nickname;
			ReadNpc(nickname, npc, *ini, base);
			npcs.insert(std::map<unsigned int, NpcRecord>::value_type(nickname.id, npc));
		}
		else if (ini->is_header("mRoom"))
		{
			MRoom mroom;
			while (ini->read_value())
			{
				if (ini->is_value("nickname"))
				{
					mroom.room = pub::GF::FindLocation(base, ini->get_value_string());
				}
				else if (ini->is_value("character_density"))
				{
					mroom.density = ini->get_value_int(0);
				}
				else if (ini->is_value("fixture"))
				{
					// "fixture = npc, placement, posture, type": kept when the
					// NPC and the placement are known.
					Fixture* fixture = new Fixture;
					std::map<unsigned int, NpcRecord>::iterator it = npcs.find(CreateID(ini->get_value_string(0)));
					if (it != npcs.end())
					{
						fixture->npc = &it->second;
						if (pub::GF::GetCharacterPlacementByName(mroom.room, ini->get_value_string(1), fixture->placement) == 0)
						{
							fixture->name = ini->get_value_string(2);
							fixture->type = ini->get_value_string(3);
							mroom.fixtures.add(fixture);
						}
					}
					fixture->Release();
				}
			}

			// Only a room of the base.
			if ((mroom.room & 0x3FFFFFFF) != 0)
			{
				mrooms.push_back(mroom);
			}
		}
		else if (ini->is_header("mBase"))
		{
			break;
		}
	}

	// The NPCs of a faction have its affiliation (an "npc" of a BaseFaction
	// that is no GF_NPC of the base is skipped).
	for (std::pair<BaseFaction, float>& faction : factions)
	{
		for (unsigned int npc : faction.first.npcs)
		{
			std::map<unsigned int, NpcRecord>::iterator it = npcs.find(npc);
			if (it != npcs.end())
			{
				it->second.affiliation = faction.first.faction;
			}
		}
	}
}

void BaseInfo::unload()
{
	if (--users == 0)
	{
		rooms.clear();
		mrooms.clear();
		npcs.clear();
	}
}

void BaseInfo::get_commodities_for_sale(std::vector<std::pair<unsigned int, unsigned int>>& goods) const
{
	int count;
	pub::Market::GetNumCommoditiesForSale(base, &count);
	if (count == 0)
	{
		goods.clear();
		return;
	}

	std::vector<unsigned int> list(count);
	pub::Market::GetCommoditiesForSale(base, list.data(), &count);
	goods.reserve(count);
	for (int i = 0; i < count; i++)
	{
		goods.push_back(std::pair<unsigned int, unsigned int>(list[i], 1));
	}
}

void BaseInfo::get_commodities_in_demand(std::vector<std::pair<unsigned int, unsigned int>>& goods) const
{
	int count;
	pub::Market::GetNumCommoditiesInDemand(base, &count);
	if (count == 0)
	{
		goods.clear();
		return;
	}

	// Each with its minimum inventory as the count.
	std::vector<unsigned int> list(count);
	pub::Market::GetCommoditiesInDemand(base, list.data(), &count);
	goods.reserve(count);
	for (int i = 0; i < count; i++)
	{
		int min_inventory;
		pub::Market::GetMinInventory(base, list[i], min_inventory);
		goods.push_back(std::pair<unsigned int, unsigned int>(list[i], min_inventory));
	}
}

BaseFaction* BaseInfo::find_faction(unsigned int faction)
{
	for (std::pair<BaseFaction, float>& entry : factions)
	{
		if (entry.first.faction == faction)
		{
			return &entry.first;
		}
	}
	return nullptr;
}

RoomInfo* BaseInfo::find_room(const unsigned int& location)
{
	std::map<unsigned int, RoomInfo>::iterator it = rooms.find(location);
	return it != rooms.end() ? &it->second : nullptr;
}

int BaseInfo::get_room_density(unsigned int room) const
{
	for (const MRoom& mroom : mrooms)
	{
		if (mroom.room == room)
		{
			return mroom.density;
		}
	}
	return 0;
}

unsigned int BaseInfo::find_dock_object(Vector& position) const
{
	DockObjectFinder finder(base, position);
	pub::System::EnumerateObjects(get_system()->get_id(), finder);
	return finder.object;
}
