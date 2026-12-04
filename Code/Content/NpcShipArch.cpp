#include <stdint.h>

#include <Common/ObjectType.h>
#include <Common/StateGraph.h>

#include "ContentInternal.h"

/*
 * NpcShipArch.cpp
 *
 * What the NPCs of the missions and encounters are made of: the space NPC
 * records ([NPC] sections), an NPC's generated name and the reputation
 * instance allocated with it (NpcRep, which gives the names back to the
 * faction's tables when it goes), the [NPCShipArch] records
 * (missions\npcships.ini) and the GF / bar NPC records (NpcCharacter).
 *
 * An NPC's name is two mad libs (FmtStr) of the faction's name tables: the
 * name proper - a ship's faction, rank, formation designation and number, or
 * a person's faction, designation and number - and the call sign - a rank
 * designation with a first and a last name, or the archetype and name of a
 * large ship. The Get* functions below read the parts back out of them.
 */

namespace
{
	// The string resources of the name mad libs; their values in the order
	// they are appended.
	enum NameMadLib : unsigned int
	{
		NAME_FIGHTER = 0x3F17,				// short name, rank text, designation, number (a fighter, kind 1)
		CALLSIGN_FIGHTER = 0x3F18,			// rank designation, first, last (a fighter, kind 1)
		NAME_LARGE_SHIP = 0x3F19,			// as NAME_FIGHTER (a large ship, kind 1)
		CALLSIGN_LARGE_SHIP = 0x3F1A,		// archetype name, large ship designation, ship name (kind 1)
		NAME_LARGE_SHIP_WING = 0x3F1B,		// as NAME_FIGHTER (a large ship of another kind)
		CALLSIGN_LARGE_SHIP_WING = 0x3F1C,	// as CALLSIGN_LARGE_SHIP (another kind)
		NAME_FIGHTER_NUMBERED = 0x3F1D,		// as NAME_FIGHTER (another kind, with a number)
		CALLSIGN_FIGHTER_NUMBERED = 0x3F1E,	// NUMBER_TEXT, number, rank designation, last
		NUMBER_TEXT = 0x3F1F,
		NAME_FIGHTER_WING = 0x3F20,			// as NAME_FIGHTER (another kind, without a number)
		CALLSIGN_FIGHTER_WING = 0x3F21,		// as CALLSIGN_FIGHTER (another kind, without a number)
		CALLSIGN_RANKED = 0x3F22,			// rank designation, first, last (no rank, a level)
		CALLSIGN_PLAIN = 0x3F23,			// first, last (no rank, no level)
		NAME_PERSONAL = 0x3F24,				// short name, designation, number (no rank, personal)
	};

	// The int / string id a mad lib value holds in its value field.
	int ValueOf(const FmtStr::Val* val)
	{
		return static_cast<int>(reinterpret_cast<intptr_t>(val->value));
	}

	// The faction designation and number of a name into its mad lib: the
	// given ones (counted as used) or a free pair of the faction's.
	void AppendFormation(FmtStr& name, FactionNames* names, const NpcNameInfo& info)
	{
		unsigned int designation = info.first_name;
		int number = info.last_name;
		if (designation != 0)
		{
			names->use_formation(designation, number);
		}
		else
		{
			names->pick_formation(designation, number, true);
		}
		name.append_string(designation);
		name.append_int(number);
	}
}

int NpcRep::count = 0;

std::map<unsigned int, NpcShipArch> g_npc_ship_archs;
std::map<unsigned int, NpcCharacter> g_npc_characters;

// ---- Space NPCs -------------------------------------------------------------

// "head, body[, accessory ...]" (at most eight accessories); true when the
// costume has a head and a body.
bool ReadSpaceCostume(Costume& costume, INI_Reader& ini)
{
	costume.head = pub::GF::GetBodyPart(ini.get_value_string(0), 1);
	costume.body = pub::GF::GetBodyPart(ini.get_value_string(1), 0);
	for (unsigned int i = 2; !ini.is_value_empty(i) && costume.accessories < 8; i++)
	{
		costume.accessory[costume.accessories] = pub::GF::GetAccessory(ini.get_value_string(i));
		costume.accessories++;
	}
	return costume.head != 0 && costume.body != 0;
}

SpaceNpc::SpaceNpc() : affiliation(static_cast<unsigned int>(-1)), individual_name(0), voice(0)
{
}

// The values of a space NPC's section; true if it has a nickname.
bool ReadSpaceNpc(ID_String& nickname, SpaceNpc& npc, INI_Reader& ini)
{
	npc.voice = 0;
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
			npc.nickname = nickname;
		}
		else if (ini.is_value("space_costume"))
		{
			ReadSpaceCostume(npc.costume, ini);
		}
		else if (ini.is_value("voice"))
		{
			pub::GetVoiceID(npc.voice, ini.get_value_string());
		}
		else if (ini.is_value("npc_ship_arch"))
		{
			npc.npc_ship_arch.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("affiliation"))
		{
			pub::Reputation::GetReputationGroup(npc.affiliation, ini.get_value_string());
		}
		else if (ini.is_value("individual_name"))
		{
			npc.individual_name = ini.get_value_int(0);
		}
	}
	return !nickname.IsEmpty();
}

// ---- Names ------------------------------------------------------------------

NpcNameInfo::NpcNameInfo() : rank(0), first_name(0), last_name(0), kind(1), number(0), unknown14(false), level(0),
	ship_arch(0)
{
}

// (As shipped: unknown14, level and ship_arch are not set.)
NpcNameInfo::NpcNameInfo(unsigned int rank, int kind, unsigned int number, unsigned int first_name,
	unsigned int last_name) : rank(rank), first_name(first_name), last_name(last_name), kind(kind), number(number)
{
}

NpcRep::NpcRep(const NpcRepInfo& info) : RepInstance(&info)
{
	pub::Reputation::Alloc(rep, info.name, info.call_sign);
	pub::Reputation::SetAffiliation(rep, info.affiliation);
	count++;
}

// The names go back to the faction's tables (in 30 s), then the reputation is
// freed.
NpcRep::~NpcRep()
{
	int letter;
	int number;
	int ship_name;
	int first;
	int last;
	int wing_number;
	{
		FmtStr name;
		FmtStr call_sign;
		pub::Reputation::GetName(rep, name, call_sign);
		GetCallSign(name, call_sign, letter, number);
		GetLargeShipName(name, call_sign, ship_name);
		GetFirstName(name, call_sign, first);
		GetLastName(name, call_sign, last);
		GetWingNumber(name, call_sign, wing_number);
	}

	FactionNames* names = FindFactionNames(get_affiliation());
	if (letter != 1 || number != 1)
	{
		names->release_name(letter, number, false);
	}
	if (ship_name != 1)
	{
		names->release_large_ship_name(ship_name, false);
	}
	if (first != 1)
	{
		names->release_formation(first, last, false);
	}

	if (rep != -1)
	{
		pub::Reputation::Free(rep);
	}
	count--;
}

bool CreateNpcRep(const NpcRepInfo& info, RepInstance** rep)
{
	*rep = new NpcRep(info);
	return *rep != nullptr;
}

// A space NPC's reputation instance: its call sign is the individual name.
bool CreateNpcRep(const SpaceNpc& npc, RepInstance** rep)
{
	NpcRepInfo info;
	info.call_sign.begin_mad_lib(npc.individual_name);
	info.call_sign.end_mad_lib();
	info.affiliation = npc.affiliation;

	*rep = new NpcRep(info);
	return *rep != nullptr;
}

bool PickNpcGender(unsigned int faction, NpcRepInfo& info)
{
	const FactionProps* props = FindFactionProps(faction);
	return props != nullptr && props->pick_gender(info.gender);
}

// The two mad libs of an NPC's name. With a rank: the name with the faction,
// the rank's text and a formation designation; the call sign of a fighter or
// freighter with a rank designation and a person's name (or a number), of a
// large ship with its archetype and a ship name. Without a rank: the person
// (if 'personal') and a call sign with a person's name.
bool CreateNpcName(unsigned int faction, const NpcNameInfo& name, NpcRepInfo& info, bool personal)
{
	info.affiliation = faction;
	FactionNames* names = FindFactionNames(faction);

	if (name.rank == 0)
	{
		if (personal)
		{
			info.name.begin_mad_lib(NAME_PERSONAL);
			info.name.append_string(names->get_short_name());
			AppendFormation(info.name, names, name);
			info.name.end_mad_lib();
		}

		if (name.level != 0)
		{
			info.call_sign.begin_mad_lib(CALLSIGN_RANKED);
			info.call_sign.append_string(names->get_rank_desig(name.level));
		}
		else
		{
			info.call_sign.begin_mad_lib(CALLSIGN_PLAIN);
		}

		unsigned int first = 0;
		unsigned int last = 0;
		names->pick_name(&first, &last, info.gender, true);
		info.call_sign.append_string(first);
		info.call_sign.append_string(last);
		info.call_sign.end_mad_lib();
		return true;
	}

	unsigned int type;
	pub::GetType(name.ship_arch, type);
	const bool fighter = (type & (OBJ_FIGHTER | OBJ_FREIGHTER)) != 0;

	if (name.kind == 1)
	{
		info.name.begin_mad_lib(fighter ? NAME_FIGHTER : NAME_LARGE_SHIP);
	}
	else if (fighter)
	{
		info.name.begin_mad_lib(name.number == 0 ? NAME_FIGHTER_WING : NAME_FIGHTER_NUMBERED);
	}
	else
	{
		info.name.begin_mad_lib(NAME_LARGE_SHIP_WING);
	}
	info.name.append_string(names->get_short_name());
	info.name.append_string(names->get_text(name.rank));
	AppendFormation(info.name, names, name);
	info.name.end_mad_lib();

	FmtStr& call_sign = info.call_sign;
	if (fighter)
	{
		if (name.kind == 1)
		{
			call_sign.begin_mad_lib(CALLSIGN_FIGHTER);
		}
		else
		{
			call_sign.begin_mad_lib(name.number == 0 ? CALLSIGN_FIGHTER_WING : CALLSIGN_FIGHTER_NUMBERED);
		}

		unsigned int first = 0;
		unsigned int last = 0;
		if (call_sign.strid != CALLSIGN_FIGHTER_NUMBERED)
		{
			call_sign.append_string(names->get_rank_desig(name.level));
			names->pick_name(&first, &last, info.gender, true);
			call_sign.append_string(first);
			call_sign.append_string(last);
		}
		else
		{
			call_sign.append_string(NUMBER_TEXT);
			call_sign.append_int(name.number);
			call_sign.append_string(names->get_rank_desig(name.level));
			names->pick_name(nullptr, &last, info.gender, true);
			call_sign.append_string(last);
		}
		call_sign.end_mad_lib();
		return true;
	}

	call_sign.begin_mad_lib(name.kind == 1 ? CALLSIGN_LARGE_SHIP : CALLSIGN_LARGE_SHIP_WING);
	unsigned int strid;
	pub::GetShipArchSTRID(name.ship_arch, strid);
	call_sign.append_string(strid);
	call_sign.append_string(names->get_large_ship_desig());
	unsigned int ship_name;
	names->pick_large_ship_name(ship_name, true);
	call_sign.append_string(ship_name);
	call_sign.end_mad_lib();
	return true;
}

bool NpcRep::get_first_name(int& first) const
{
	FmtStr name;
	FmtStr call_sign;
	pub::Reputation::GetName(rep, name, call_sign);
	return GetFirstName(name, call_sign, first);
}

bool NpcRep::get_last_name(int& last) const
{
	FmtStr name;
	FmtStr call_sign;
	pub::Reputation::GetName(rep, name, call_sign);
	return GetLastName(name, call_sign, last);
}

bool NpcRep::get_wing_number(int& value) const
{
	FmtStr name;
	FmtStr call_sign;
	pub::Reputation::GetName(rep, name, call_sign);
	return GetWingNumber(name, call_sign, value);
}

// The first and the last name of the call sign ('letter' / 'number'; 1 when
// it has none; a numbered call sign has only its number).
bool GetCallSign(const FmtStr& name, const FmtStr& call_sign, int& letter, int& number)
{
	number = 1;
	letter = 1;

	switch (call_sign.strid)
	{
	case CALLSIGN_FIGHTER:
	case CALLSIGN_FIGHTER_WING:
	case CALLSIGN_RANKED:
		letter = ValueOf(call_sign.vals->next);
		number = ValueOf(call_sign.vals->next->next);
		return true;

	case CALLSIGN_PLAIN:
		letter = ValueOf(call_sign.vals);
		number = ValueOf(call_sign.vals->next);
		return true;

	case CALLSIGN_FIGHTER_NUMBERED:
		number = ValueOf(call_sign.vals->next->next->next);
		return true;
	}
	return false;
}

// The name of a large ship (1 if the call sign is not a large ship's).
bool GetLargeShipName(const FmtStr& name, const FmtStr& call_sign, int& ship_name)
{
	ship_name = 1;

	switch (call_sign.strid)
	{
	case CALLSIGN_LARGE_SHIP:
	case CALLSIGN_LARGE_SHIP_WING:
		ship_name = ValueOf(call_sign.vals->next->next);
		return true;
	}
	return false;
}

// The formation designation of the name (1 if it has none).
bool GetFirstName(const FmtStr& name, const FmtStr& call_sign, int& first)
{
	first = 1;

	switch (name.strid)
	{
	case NAME_FIGHTER:
	case NAME_LARGE_SHIP:
	case NAME_LARGE_SHIP_WING:
	case NAME_FIGHTER_NUMBERED:
	case NAME_FIGHTER_WING:
		first = ValueOf(name.vals->next->next);
		return true;

	case NAME_PERSONAL:
		first = ValueOf(name.vals->next);
		return true;
	}
	return false;
}

// The formation number of the name (-1 if it has none).
bool GetLastName(const FmtStr& name, const FmtStr& call_sign, int& last)
{
	last = -1;

	switch (name.strid)
	{
	case NAME_FIGHTER:
	case NAME_LARGE_SHIP:
	case NAME_LARGE_SHIP_WING:
	case NAME_FIGHTER_NUMBERED:
	case NAME_FIGHTER_WING:
		last = ValueOf(name.vals->next->next->next);
		return true;

	case NAME_PERSONAL:
		last = ValueOf(name.vals->next->next);
		return true;
	}
	return false;
}

// A random number 1 - 5 (the names are not looked at); false.
bool GetWingNumber(const FmtStr& name, const FmtStr& call_sign, int& value)
{
	value = RandomIndex(5) + 1;
	return false;
}

// ---- [NPCShipArch] ------------------------------------------------------------

const NpcShipArch* FindNpcShipArch(const unsigned int& nickname, const std::map<unsigned int, NpcShipArch>& archs)
{
	std::map<unsigned int, NpcShipArch>::const_iterator it = archs.find(nickname);
	if (it != archs.end())
	{
		return &it->second;
	}
	return nullptr;
}

// The first record (by nickname id) of a ship archetype.
const NpcShipArch* FindNpcShipArchByShip(unsigned int ship_arch, const std::map<unsigned int, NpcShipArch>& archs)
{
	for (std::map<unsigned int, NpcShipArch>::const_iterator it = archs.begin(); it != archs.end(); ++it)
	{
		if (it->second.ship_arch == ship_arch)
		{
			return &it->second;
		}
	}
	return nullptr;
}

// The [NPCShipArch] sections of a file (the first record of a nickname
// wins).
void LoadNpcShipArchs(INI_Reader& ini, std::map<unsigned int, NpcShipArch>& archs)
{
	while (ini.read_header())
	{
		if (!ini.is_header("NPCShipArch"))
		{
			continue;
		}

		NpcShipArch arch;
		ID_String nickname;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				nickname = ID_String(ini.get_value_string(0));
				arch.nickname = nickname;
			}
			else if (ini.is_value("ship_archetype"))
			{
				pub::GetShipID(arch.ship_arch, ini.get_value_string(0));
			}
			else if (ini.is_value("pilot"))
			{
				arch.pilot = ID_String(ini.get_value_string(0));
			}
			else if (ini.is_value("loadout"))
			{
				pub::GetLoadoutID(arch.loadout, ini.get_value_string(0));
			}
			else if (ini.is_value("state_graph"))
			{
				arch.state_graph = pub::StateGraph::get_state_graph(ini.get_value_string(0),
					static_cast<pub::StateGraph::Type>(0));
			}
			else if (ini.is_value("npc_class"))
			{
				for (unsigned int i = 0; !ini.is_value_empty(i); i++)
				{
					arch.npc_class.insert(CreateID(ini.get_value_string(i)));
				}
			}
			else if (ini.is_value("level"))
			{
				// The digits of the value ("d5" is 5).
				const char* level = ini.get_value_string(0);
				while (*level != 0 && (*level < '0' || *level > '9'))
				{
					level++;
				}
				arch.level = atoi(level);
			}
		}
		archs.insert(std::map<unsigned int, NpcShipArch>::value_type(nickname.get_id(), arch));
	}
}

void ClearNpcShipArchs()
{
	g_npc_ship_archs.clear();
}

int NpcShipArch::get_level() const
{
	return level;
}

// ---- GF / bar NPCs ------------------------------------------------------------

NpcCharacter::NpcCharacter() : voice(0), individual_name(0), affiliation(static_cast<unsigned int>(-1))
{
}

// One value of an NPC's section (false: not one of these). Accessories past
// the eighth are ignored.
bool NpcCharacter::read_value(INI_Reader& ini, ID_String& nickname)
{
	if (ini.is_value("base_appr"))
	{
		int id;
		if (pub::GetCostumeID(id, ini.get_value_string()) == 0)
		{
			pub::GF::GetCostumeByID(id, costume);
		}
	}
	else if (ini.is_value("head"))
	{
		costume.head = pub::GF::GetBodyPart(ini.get_value_string(), 1);
	}
	else if (ini.is_value("body"))
	{
		costume.body = pub::GF::GetBodyPart(ini.get_value_string(), 0);
	}
	else if (ini.is_value("lefthand"))
	{
		costume.leftHand = pub::GF::GetBodyPart(ini.get_value_string(), 2);
	}
	else if (ini.is_value("righthand"))
	{
		costume.rightHand = pub::GF::GetBodyPart(ini.get_value_string(), 3);
	}
	else if (ini.is_value("accessory"))
	{
		if (costume.accessories < 8)
		{
			costume.accessory[costume.accessories] = pub::GF::GetAccessory(ini.get_value_string());
			costume.accessories++;
		}
	}
	else if (ini.is_value("nickname"))
	{
		nickname = ini.get_value_string();
		this->nickname = nickname;
	}
	else if (ini.is_value("voice"))
	{
		pub::GetVoiceID(voice, ini.get_value_string());
	}
	else if (ini.is_value("individual_name"))
	{
		individual_name = ini.get_value_int(0);
	}
	else if (ini.is_value("affiliation"))
	{
		pub::Reputation::GetReputationGroup(affiliation, ini.get_value_string());
	}
	else
	{
		return false;
	}
	return true;
}

bool NpcCharacter::is_valid() const
{
	return costume.body != 0 && voice != 0 && individual_name != 0;
}

bool ReadNpcCharacter(ID_String& nickname, NpcCharacter& npc, INI_Reader& ini)
{
	while (ini.read_value())
	{
		npc.read_value(ini, nickname);
	}
	return !nickname.IsEmpty() && npc.is_valid();
}
