#include <io.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
#include <time.h>
#include <wchar.h>

#include <new>
#include <string>
#include <vector>

#include <windows.h>

#include <DALib/DALib.h>
#include <ReadFile/FileSys.h>
#include <Deformable2/EulerAngles.h>
#include <Core/LegacyCrt.h>

#include <Common/Archetype.h>
#include <Common/CRemotePhysicsController.h>
#include <Common/CostumeDescriptions.h>
#include <Common/INI_Reader.h>
#include <Common/Loadout.h>
#include <Common/Reputation.h>
#include <Common/Universe.h>
#include <Common/accessory.h>
#include <Common/bodypart.h>

#include "PlayerDB/PlayerFiles.h"
#include "Space/SpaceDefs.h"

/*
 * CharacterFile.cpp
 *
 * A character's file: read into the character list (read_character), written
 * from the active character (write_save) - the multiplayer character file or
 * a single player save game - and the new game of a single player account
 * (create_restart_file).
 *
 * The [Player] section holds the character: name and description (hex), the
 * reputation, money and statistics, voice and costumes, where it is (system,
 * base, room, or position and rotation in space), ship, equipment and cargo,
 * and on a multiplayer server what the ship had at the last base, then the
 * weapon groups, visits, mission log and interface state. Single player saves
 * add the game time and the reputations of the groups ([Time] and what
 * Reputation::Save writes), and the controllers add their parts.
 */

namespace
{
	// A number as the save files write it: %g with the shipped server's
	// three-digit exponents (LegacyFormatG).
	struct SaveNumber
	{
		explicit SaveNumber(double value)
		{
			LegacyFormatG(text, sizeof(text), value);
		}

		char text[32];
	};

	// The file the last save was written to (save(strid) copies it to the
	// auto save).
	char lastSaveFile[MAX_PATH];

	// The kinds of FmtStr values a save game treats specially: a nested
	// FmtStr, and a navigation marker (16 bytes behind the pointer).
	const unsigned short FMTSTR_VAL_FMTSTR = 0x21;
	const unsigned short FMTSTR_VAL_NAV_MARKER = 0x4E;
	const size_t NAV_MARKER_SIZE = 16;

	// Radians to the degrees of a save game's rotation.
	const float DEGREES_PER_RADIAN = 180.0f / PI;

	// The body parts of a costume, as keys of a save game ("<prefix>body" ...)
	// and as CostumeDescriptions::find_bodypart's kinds.
	struct BodyPartKey
	{
		const char* key;
		unsigned int Costume::* part;
	};

	const BodyPartKey BODY_PARTS[] =
	{
		{ "body", &Costume::body },
		{ "head", &Costume::head },
		{ "lefthand", &Costume::leftHand },
		{ "righthand", &Costume::rightHand },
	};

	// Writes the body parts of a costume (the accessories are not written).
	void WriteCostume(ISave* save, const char* prefix, const Costume& costume)
	{
		for (int kind = 0; kind < static_cast<int>(_countof(BODY_PARTS)); kind++)
		{
			const unsigned int id = costume.*BODY_PARTS[kind].part;
			if (id == 0)
			{
				continue;
			}
			const bodypart* part = GetCostumeDescriptions()->find_bodypart(kind, id);
			const char* name = part != nullptr ? part->get_name() : nullptr;
			if (name != nullptr)
			{
				char key[256];
				snprintf(key, sizeof(key), "%s%s", prefix, BODY_PARTS[kind].key);
				save->write_string(key, name);
			}
		}
	}

	// Reads the keys of one costume of a character file: a body part, an
	// accessory or a costume of costumes.ini each.
	class CostumeReader
	{
	public:
		explicit CostumeReader(Costume& target) : costume(target), descriptions(GetCostumeDescriptions())
		{
		}

		// Whether the current value (behind 'prefix') is one of this costume's.
		bool read(INI_Reader& ini, const char* prefix)
		{
			const char* key = ini.get_name_ptr();
			const char* file = ini.get_file_name();
			if (prefix != nullptr)
			{
				if (strstr(key, prefix) != key)
				{
					return false;
				}
				key += strlen(prefix);
			}

			for (int kind = 0; kind < static_cast<int>(_countof(BODY_PARTS)); kind++)
			{
				if (strcmp(key, BODY_PARTS[kind].key) == 0)
				{
					costume.*BODY_PARTS[kind].part = get_bodypart(kind, ini.get_value_string(), file);
					return true;
				}
			}

			if (strcmp(key, "hair") == 0)
			{
				SERVER_WARNING("hair is no longer a valid bodypart in character (%s)\n", file);
			}
			else if (strcmp(key, "accessory") == 0)
			{
				const unsigned long id = get_accessory(ini.get_value_string(), file);
				// (Accessories beyond the eight of a costume are dropped; the
				// shipped reader wrote past them.)
				if (costume.accessories < static_cast<int>(_countof(costume.accessory)))
				{
					costume.add_accessory(id);
				}
			}
			else if (strcmp(key, "costume") == 0)
			{
				descriptions->get_costume(ini.get_value_string(), costume);
			}
			else
			{
				return false;
			}
			return true;
		}

	private:
		unsigned long get_bodypart(int kind, const char* name, const char* file)
		{
			const bodypart* part = descriptions->find_bodypart(kind, name);
			const unsigned long id = part != nullptr ? part->id : 0;
			if (id == 0)
			{
				SERVER_WARNING("invalid costume part (%s) in (%s)\n", name, file);
			}
			return id;
		}

		unsigned long get_accessory(const char* name, const char* file)
		{
			const accessory* part = descriptions->find_accessory(name);
			const unsigned long id = part != nullptr ? part->id : 0;
			if (id == 0)
			{
				SERVER_WARNING("invalid accessory (%s) in character (%s)\n", name, file);
			}
			return id;
		}

		Costume& costume;
		const CostumeDescriptions* descriptions;
	};

	// Fills a character's reputation from an affiliation: the feelings of
	// every group towards it (Reputation::enumerate calls it per group).
	struct CharacterRelationCopier : public Reputation::RepGroupCB
	{
		CharacterRelationCopier(CharacterData& target, unsigned int group) : character(target), affiliation(group)
		{
		}

		bool process(const unsigned int& group) override
		{
			Reputation::Relation relation;
			relation.group = group;
			relation.feelings = 0.0f;
			Reputation::get_feelings_towards(group, affiliation, relation.feelings);
			if (relation.feelings >= 1.0f)
			{
				relation.feelings = 0.95f;
			}
			character.relations.push_back(relation);
			return true;
		}

		CharacterData& character;
		unsigned int affiliation;
	};

	// A collision group line ("<name>, <health>") into the list of a ship's
	// groups; a group the ship does not have is reported and skipped.
	void ReadCollisionGroup(INI_Reader& ini, unsigned int ship_archetype, CollisionGroupList& groups)
	{
		const CacheString name(ini.get_value_string(0));
		if (ship_archetype == 0)
		{
			SERVER_WARNING("collision_group %s specified BEFORE ship. Skipping.", static_cast<const char*>(name));
			return;
		}

		const Archetype::Ship* ship = Archetype::GetShip(ship_archetype);
		const Archetype::CollisionGroup* group = ship != nullptr ? ship->get_group_by_name(name) : nullptr;
		if (group == nullptr)
		{
			SERVER_WARNING("collision_group(%s) not found on ship(%s). Skipping.", static_cast<const char*>(name),
				ship != nullptr ? ship->archID.get_string() : "");
			return;
		}

		for (CollisionGroupDesc& desc : groups)
		{
			if (desc.id == group->id)
			{
				desc.health = ini.get_value_float(1);
				break;
			}
		}
	}

	// The equipment and cargo lines of a list: "<cargo key> = <archetype>,
	// <count>, , [<health>], <mission>" and "<equip key> = <archetype>,
	// [<hardpoint>], <health>". Mission items are left out unless 'all'.
	void WriteEquipment(SaveGameWriter& writer, const EquipDescList& list, const char* cargo_key,
		const char* equip_key, bool all)
	{
		for (const EquipDesc& item : list.equip)
		{
			if (!all && item.get_temporary())
			{
				continue;
			}
			const Archetype::Equipment* equipment = Archetype::GetEquipment(item.get_arch_id());
			if (equipment == nullptr)
			{
				continue;
			}

			char line[1024];
			if (!item.is_equipped())
			{
				if (item.get_status() == 1.0f)
				{
					snprintf(line, sizeof(line), "%u, %d, , , %d", equipment->get_id(), item.get_count(),
						item.get_temporary());
				}
				else
				{
					snprintf(line, sizeof(line), "%u, %d, , %s, %d", equipment->get_id(), item.get_count(),
						SaveNumber(item.get_status()).text, item.get_temporary());
				}
				writer.write_string(cargo_key, line);
			}
			else
			{
				if (item.is_internal())
				{
					snprintf(line, sizeof(line), "%u, , %s", equipment->get_id(), SaveNumber(item.get_status()).text);
				}
				else
				{
					snprintf(line, sizeof(line), "%u, %s, %s", equipment->get_id(),
						static_cast<const char*>(item.get_hardpoint()), SaveNumber(item.get_status()).text);
				}
				writer.write_string(equip_key, line);
			}
		}
	}

	// The collision group lines of a list ("<key> = <name>, <health>"); with
	// 'damaged', only the groups that are not whole.
	void WriteCollisionGroups(SaveGameWriter& writer, const Archetype::Ship* ship, const CollisionGroupList& groups,
		const char* key, bool damaged)
	{
		for (const CollisionGroupDesc& desc : groups)
		{
			if (damaged && desc.health >= 1.0f)
			{
				continue;
			}
			const Archetype::CollisionGroup* group = ship != nullptr ? ship->get_group_by_id(desc.id) : nullptr;
			if (group != nullptr)
			{
				char line[1024];
				snprintf(line, sizeof(line), "%s, %s", static_cast<const char*>(group->obj), SaveNumber(desc.health).text);
				writer.write_string(key, line);
			}
		}
	}

	// printf onto the end of a string.
	void AppendFormat(std::string& text, const char* format, ...)
	{
		char buffer[256];
		va_list args;
		va_start(args, format);
		vsnprintf(buffer, sizeof(buffer), format, args);
		va_end(args);
		text += buffer;
	}
}

//-----------------------------------------------------------------------------
// Reading
//-----------------------------------------------------------------------------

bool PlayerData::read_character(const char* path, CharacterData& data)
{
	SaveGameReader file;
	if (!file.open(path))
	{
		return false;
	}

	bool found = false;
	INI_Reader ini;
	ini.open_memory(file.text(), file.size());
	while (ini.read_header())
	{
		RefreshLoadingProgress();
		if (!ini.is_header("Player"))
		{
			continue;
		}

		found = true;
		data.position.zero();
		data.orientation.set_identity();
		data.system = 0;
		data.base = 0;
		data.room = 0;
		data.description = L"";
		data.descripStrID = 0;
		data.money = 1968;
		data.interfaceState = 3;
		data.weaponGroups.clear();
		data.visits.clear();
		CostumeReader commCostume(data.commCostume);
		CostumeReader baseCostume(data.baseCostume);

		// Keys between "/*" and "*/" are commented out.
		int comment = 0;
		while (ini.read_value())
		{
			if (ini.is_value("/*"))
			{
				comment++;
			}
			else if (ini.is_value("*/"))
			{
				comment--;
			}
			if (comment > 0)
			{
				continue;
			}

			if (ini.is_value("name"))
			{
				data.name = HexToText(ini.get_value_string());
			}
			else if (ini.is_value("description"))
			{
				data.description = HexToText(ini.get_value_string());
			}
			else if (ini.is_value("descrip_strid"))
			{
				data.descripStrID = ini.get_value_int(0);
			}
			else if (ini.is_value("tstamp"))
			{
				if (ini.is_value_empty(0) || ini.is_value_empty(1))
				{
					data.timeStamp.dwHighDateTime = 0;
					data.timeStamp.dwLowDateTime = 0;
				}
				else
				{
					data.timeStamp.dwHighDateTime = ini.get_value_int(0);
					data.timeStamp.dwLowDateTime = ini.get_value_int(1);
				}
			}
			else if (ini.is_value("ship_archetype"))
			{
				// An id or a nickname. (Unsigned: ids are above INT_MAX, which
				// atoi clamps to; VC6's let them wrap.)
				data.shipArchetype = strtoul(ini.get_value_string(), nullptr, 10);
				if (data.shipArchetype == 0)
				{
					data.shipArchetype = Archetype::GetShipID(ID_String(ini.get_value_string()));
				}
				// (A ship that is not known has no groups; the shipped reader
				// expected it to be known.)
				const Archetype::Ship* ship = Archetype::GetShip(data.shipArchetype);
				if (ship != nullptr)
				{
					ship->get_undamaged_collision_group_list(data.collisionGroups);
					ship->get_undamaged_collision_group_list(data.baseCollisionGroups);
				}
			}
			else if (ini.is_value("system"))
			{
				data.system = Universe::get_system_id(ini.get_value_string());
				if (data.system == 0)
				{
					SERVER_ERROR("game (%s) has invalid system name (%s) in player file (%s)\n", ini.get_file_name(),
						ini.get_value_string(), path);
				}
			}
			else if (ini.is_value("base"))
			{
				data.base = Universe::get_base_id(ini.get_value_string());
				if (data.base == 0)
				{
					SERVER_ERROR("game (%s) has invalid base name (%s) in player file (%s)\n", ini.get_file_name(),
						ini.get_value_string(), path);
				}
			}
			else if (ini.is_value("last_base"))
			{
				data.lastBase = Universe::get_base_id(ini.get_value_string());
				if (data.lastBase == 0)
				{
					SERVER_ERROR("game (%s) has invalid last_base name (%s) in player file (%s)\n", ini.get_file_name(),
						ini.get_value_string(), path);
				}
			}
			else if (ini.is_value("location"))
			{
				data.room = ini.get_value_int(0);
			}
			else if (ini.is_value("rank"))
			{
				data.rank = ini.get_value_int(0);
			}
			else if (ini.is_value("group") || ini.is_value("initial_rep"))
			{
				// The feelings of the groups towards a faction.
				CharacterRelationCopier copier(data, Reputation::get_id(TString<16>(ini.get_value_string())));
				data.relations.clear();
				Reputation::enumerate(&copier);
			}
			else if (ini.is_value("rep_group"))
			{
				data.affiliation = Reputation::get_id(TString<16>(ini.is_value_empty(0) ? "" : ini.get_value_string(0)));
			}
			else if (ini.is_value("house"))
			{
				Reputation::Relation relation;
				relation.feelings = ini.get_value_float(0);
				relation.group = Reputation::get_id(TString<16>(ini.get_value_string(1)));
				data.relations.push_back(relation);
			}
			else if (ini.is_value("voice"))
			{
				data.voice = ini.get_value_string();
			}
			else if (commCostume.read(ini, "com_") || baseCostume.read(ini, nullptr))
			{
			}
			else if (ini.is_value("money"))
			{
				data.money = static_cast<int>(ini.get_value_float(0));
			}
			else if (ini.is_value("num_kills"))
			{
				data.numKills = static_cast<int>(ini.get_value_float(0));
			}
			else if (ini.is_value("num_misn_successes"))
			{
				data.numMissionSuccesses = static_cast<int>(ini.get_value_float(0));
			}
			else if (ini.is_value("num_misn_failures"))
			{
				data.numMissionFailures = static_cast<int>(ini.get_value_float(0));
			}
			else if (ini.is_value("pos"))
			{
				data.position.x = ini.get_value_float(0);
				data.position.y = ini.get_value_float(1);
				data.position.z = ini.get_value_float(2);
			}
			else if (ini.is_value("rotate"))
			{
				Vector angles;
				angles.x = ini.get_value_float(0);
				angles.y = ini.get_value_float(1);
				angles.z = ini.get_value_float(2);
				data.orientation = EulerMatrix(angles);
			}
			else if (ini.is_value("starting_ring"))
			{
				data.startingRing = ID_String(ini.get_value_string());
			}
			else if (ini.is_value("equip") || ini.is_value("base_equip") || ini.is_value("cargo") ||
				ini.is_value("base_cargo"))
			{
				// Equipment and cargo, now or at the base; one id maker for both.
				const bool atBase = ini.is_value("base_equip") || ini.is_value("base_cargo");
				const bool cargo = ini.is_value("cargo") || ini.is_value("base_cargo");
				EquipDescList& list = atBase ? data.baseEquipment : data.equipment;
				list.equip.push_back(EquipDesc());
				if (cargo)
				{
					Loadout::ReadCargoLine(ini, list.equip.back());
				}
				else
				{
					Loadout::ReadEquipLine(ini, list.equip.back());
				}
				list.equip.back().set_id(data.equipIdMaker.CreateEquipID());
			}
			else if (ini.is_value("collision_group"))
			{
				ReadCollisionGroup(ini, data.shipArchetype, data.collisionGroups);
			}
			else if (ini.is_value("base_collision_group"))
			{
				ReadCollisionGroup(ini, data.shipArchetype, data.baseCollisionGroups);
			}
			else if (ini.is_value("wg"))
			{
				data.weaponGroups += ini.get_line_ptr();
				data.weaponGroups += "\n";
			}
			else if (ini.is_value("hull_status"))
			{
				data.hullStatus = ini.get_value_float(0);
			}
			else if (ini.is_value("base_hull_status"))
			{
				data.baseHullStatus = ini.get_value_float(0);
			}
			else if (ini.is_value("visit"))
			{
				const unsigned int id = ini.get_value_int(0);
				const char flags = static_cast<char>(ini.get_value_int(1));
				data.visits[id] = flags;
			}
			else if (ini.is_value("interface"))
			{
				data.interfaceState = ini.get_value_int(0);
			}
			else if (ini.is_value("log"))
			{
				int index = 0;
				data.missionLog.push_back(read_fmtstr(ini, index));
			}
		}
	}

	// The room of the old second deck is the deck.
	if (MakeLocationID(data.base, "Deck2") == data.room)
	{
		data.room = MakeLocationID(data.base, "Deck");
	}
	return found;
}

FmtStr PlayerData::read_fmtstr(INI_Reader& ini, int& index, int depth)
{
	// The string id, the number of values, then kind, value and flags of
	// each; a nested string follows its value. Reading ends at the end of
	// the line's values, and at a text nested deeper than
	// FmtStr::MAX_NESTING (the rest of the line is skipped).
	const int values = static_cast<int>(ini.get_num_parameters());
	const unsigned int strid = ini.get_value_int(index++);
	const int count = ini.get_value_int(index++);

	FmtStr text;
	text.begin_mad_lib(strid);
	text.end_mad_lib();
	for (int i = count; i > 0 && index + 3 <= values; i--)
	{
		void* value = reinterpret_cast<void*>(static_cast<uintptr_t>(static_cast<unsigned int>(ini.get_value_int(index++))));
		const unsigned short type = static_cast<unsigned short>(ini.get_value_int(index++));
		const unsigned char flags = static_cast<unsigned char>(ini.get_value_int(index++));

		// The value owns what it points to and frees it with delete.
		if (type == FMTSTR_VAL_FMTSTR)
		{
			if (depth == FmtStr::MAX_NESTING)
			{
				index = values;
				break;
			}
			value = new FmtStr(read_fmtstr(ini, index, depth + 1));
		}
		else if (type == FMTSTR_VAL_NAV_MARKER)
		{
			// (The file holds the address the marker had when it was written;
			// the shipped server read it back as a pointer. It comes back
			// empty.)
			value = ::operator new(NAV_MARKER_SIZE);
			memset(value, 0, NAV_MARKER_SIZE);
		}
		text.append(new FmtStr::Val(type, value, flags));
	}
	return text;
}

void PlayerDB::ReadCharacterName(const char* file, ci_wstring& name)
{
	SaveGameReader save;
	if (save.open(file))
	{
		INI_Reader ini;
		ini.open_memory(save.text(), save.size());
		while (ini.read_header())
		{
			if (!ini.is_header("Player"))
			{
				continue;
			}
			int comment = 0;
			while (ini.read_value())
			{
				if (ini.is_value("/*"))
				{
					comment++;
				}
				else if (ini.is_value("*/"))
				{
					comment--;
				}
				if (comment <= 0 && ini.is_value("name"))
				{
					name = HexToText(ini.get_value_string()).c_str();
					return;
				}
			}
		}
	}
	name = L"";
}

//-----------------------------------------------------------------------------
// Writing
//-----------------------------------------------------------------------------

void PlayerData::write_fmtstr(std::string& line, const FmtStr& text)
{
	int count = 0;
	for (const FmtStr::Val* val = text.vals; val != nullptr; val = val->next)
	{
		count++;
	}

	AppendFormat(line, "%u, %u", text.strid, count);
	for (const FmtStr::Val* val = text.vals; val != nullptr; val = val->next)
	{
		AppendFormat(line, ", %u, %u, %u", static_cast<unsigned int>(reinterpret_cast<uintptr_t>(val->value)), val->type,
			val->flags);
		if (val->type == FMTSTR_VAL_FMTSTR)
		{
			line += ",";
			write_fmtstr(line, *static_cast<const FmtStr*>(val->value));
		}
	}
}

bool PlayerData::write_save(const char* file, const unsigned short* description, unsigned int strid)
{
	// A multiplayer cheat is reported, and the player's saves end there.
	if (!SinglePlayer())
	{
		if (cheatLatch)
		{
			return false;
		}
		const CheatReason reason = FindCheat(*this);
		if (reason != CHEAT_NONE)
		{
			report_cheat(reason);
			cheatLatch = true;
			send_null_packet();
			return false;
		}
	}

	// A ship that was destroyed is saved as it was at the base.
	if (!SinglePlayer() && relativeHealth <= 0.0f)
	{
		reload_ship_data();
	}
	flush_visits();

	// Multiplayer writes temp.fl and puts it in place of the character file
	// when it is complete.
	char path[MAX_PATH];
	char temp[MAX_PATH];
	GetAccountPath(path, AsWide(accountName));
	snprintf(temp, sizeof(temp), "%s\\temp.fl", GetAccountsPath());
	MakePath(path, path, file, IsMPServer() ? nullptr : FILE_EXTENSION);
	const char* target = SinglePlayer() ? path : temp;

	SaveGameWriter writer;
	if (!writer.open(target))
	{
		SERVER_WARNING("Failed to open %s for writing", target);
		return false;
	}
	CopyTruncated(lastSaveFile, sizeof(lastSaveFile), target);

	char buffer[1024];
	writer.write_header("Player");
	if (description != nullptr)
	{
		writer.write_string("description", TextToHex(AsWide(description)).c_str());
	}
	if (strid != 0)
	{
		writer.write_uint("descrip_strid", strid);
	}
	writer.write_line(nullptr);

	SYSTEMTIME systemTime;
	FILETIME fileTime;
	GetLocalTime(&systemTime);
	SystemTimeToFileTime(&systemTime, &fileTime);
	snprintf(buffer, sizeof(buffer), "%lu,%lu", fileTime.dwHighDateTime, fileTime.dwLowDateTime);
	writer.write_string("tstamp", buffer);

	// The name and the reputation (single player: the rank of the player).
	std::vector<Reputation::Relation> relations(Reputation::group_count() + 1);
	FmtStr firstName;
	FmtStr lastName;
	const unsigned short* name = nullptr;
	unsigned int affiliation = static_cast<unsigned int>(-1);
	unsigned int vibeRank = 0;
	unsigned char relationCount = 0;
	Reputation::Vibe::Get(reputation, affiliation, vibeRank, relationCount, relations.data(), firstName, lastName, name);
	writer.write_string("name", TextToHex(name != nullptr ? AsWide(name) : L"").c_str());
	if (SinglePlayer())
	{
		vibeRank = rank;
	}
	writer.write_uint("rank", vibeRank);
	for (unsigned int i = 0; i < relationCount; i++)
	{
		TString<16> nickname;
		Reputation::get_nickname(nickname, relations[i].group);
		snprintf(buffer, sizeof(buffer), "%s, %s", SaveNumber(relations[i].feelings).text, static_cast<const char*>(nickname));
		writer.write_string("house", buffer);
	}
	if (affiliation != static_cast<unsigned int>(-1))
	{
		TString<16> nickname;
		Reputation::get_nickname(nickname, affiliation);
		writer.write_string("rep_group", nickname);
	}

	writer.write_int("money", money);
	writer.write_int("num_kills", numKills);
	writer.write_int("num_misn_successes", numMissionSuccesses);
	writer.write_int("num_misn_failures", numMissionFailures);
	writer.write_line(nullptr);

	writer.write_string("voice", voice);
	WriteCostume(&writer, "com_", commCostume);
	WriteCostume(&writer, "", baseCostume);
	writer.write_line(nullptr);

	// Where the player is: on a base, or in space.
	const Universe::ISystem* systemInfo = Universe::get_system(system);
	if (systemInfo != nullptr)
	{
		writer.write_string("system", systemInfo->get_nickname());
	}

	if (ship == 0 && (base & ID_MASK) == 0)
	{
		base = unknown3F0;
	}

	// (The shipped server left the orientation of a docked character
	// uninitialised.)
	Vector shipPosition(0.0f, 0.0f, 0.0f);
	Matrix shipOrientation;
	shipOrientation.set_identity();

	if (const Universe::IBase* baseInfo = Universe::get_base(base); baseInfo != nullptr)
	{
		writer.write_string("base", baseInfo->get_nickname());
		writer.write_line(nullptr);

		// Multiplayer: what the ship has now is what it had at the base.
		if (!SinglePlayer())
		{
			CharacterData& data = characters[charFile];
			data.baseHullStatus = relativeHealth;
			data.baseCollisionGroups = collisionGroups;
			data.baseEquipment = equipDescList;
		}
	}
	else if (IObjRW* object = GetObjRW(ship); object != nullptr)
	{
		// Multiplayer: where the client said its ship is (nowhere if the
		// ship has no client's controller).
		if (!SinglePlayer())
		{
			const CShip* shipObject = CObjectCast<CShip>(object->cobject());
			const CRemotePhysicsController* controller =
				shipObject != nullptr ? dynamic_cast<const CRemotePhysicsController*>(shipObject->controller) : nullptr;
			if (controller != nullptr)
			{
				shipPosition = controller->sampleCount != 0 ? controller->position.samples[0] : object->get_position();
			}
		}
		else
		{
			shipPosition = object->get_position();
		}
		snprintf(buffer, sizeof(buffer), "%s,%s,%s", SaveNumber(shipPosition.x).text, SaveNumber(shipPosition.y).text,
			SaveNumber(shipPosition.z).text);
		writer.write_string("pos", buffer);

		shipOrientation = object->get_orientation();
		float x;
		float y;
		float z;
		EulerAnglesFromMatrix(x, y, z, shipOrientation);
		snprintf(buffer, sizeof(buffer), "%s,%s,%s", SaveNumber(x * DEGREES_PER_RADIAN).text,
			SaveNumber(y * DEGREES_PER_RADIAN).text, SaveNumber(z * DEGREES_PER_RADIAN).text);
		writer.write_string("rotate", buffer);
		writer.write_line(nullptr);
	}

	if (location != 0)
	{
		writer.write_uint("location", location);
	}

	// The ship, its damage, equipment and cargo (multiplayer: without the
	// mission items).
	const Archetype::Ship* shipArch = shipArchetype != 0 ? Archetype::GetShip(shipArchetype) : nullptr;
	if (shipArch != nullptr)
	{
		snprintf(buffer, sizeof(buffer), "%u", shipArch->get_id());
		writer.write_string("ship_archetype", buffer);
		if (relativeHealth < 1.0f)
		{
			writer.write_float("hull_status", relativeHealth);
		}
		WriteCollisionGroups(writer, shipArch, collisionGroups, "collision_group", true);
		writer.write_line(nullptr);
	}
	WriteEquipment(writer, equipDescList, "cargo", "equip", SinglePlayer());
	writer.write_line(nullptr);

	// Multiplayer: the ship as it was at the last base.
	const Universe::IBase* lastBase = Universe::get_base(unknown3F0);
	if (!SinglePlayer() && lastBase != nullptr)
	{
		CharacterData& data = characters[charFile];
		writer.write_string("last_base", lastBase->get_nickname());
		writer.write_line(nullptr);
		writer.write_float("base_hull_status", data.baseHullStatus);
		WriteCollisionGroups(writer, Archetype::GetShip(shipArchetype), data.baseCollisionGroups, "base_collision_group",
			false);
		writer.write_line(nullptr);
		WriteEquipment(writer, data.baseEquipment, "base_cargo", "base_equip", false);
		writer.write_line(nullptr);
	}

	// What the client keeps on the server.
	writer.write_line(weaponGroups.c_str());
	writer.write_line(nullptr);
	for (const auto& visit : visits)
	{
		snprintf(buffer, sizeof(buffer), "%u, %u", visit.first, static_cast<unsigned char>(visit.second));
		writer.write_string("visit", buffer);
	}
	writer.write_line(nullptr);
	for (const FmtStr& text : missionLog)
	{
		std::string line;
		write_fmtstr(line, text);
		writer.write_string("log", line.c_str());
	}
	writer.write_line(nullptr);
	writer.write_uint("interface", interfaceState);
	writer.write_line(nullptr);

	// The controllers' parts, and single player's game time and feelings.
	struct
	{
		unsigned int client;
		FILE* file;
	} message = { client, writer.file() };
	SendControllerMessage(CONTROLLER_MSG_WRITE_SAVE, &message);
	if (SinglePlayer())
	{
		SaveGameTime(&writer);
	}

	if (writer.failed())
	{
		SERVER_WARNING("Error writing %s\n", target);
		writer.close();
		_unlink(target);
		return false;
	}

	// The file stays the text it was written as. (The shipped server read it
	// back and wrote it again scrambled, "FLS1"; Liberty keeps saves as plain
	// text.)
	writer.close();

	if (!SinglePlayer())
	{
		_unlink(path);
		rename(temp, path);

		// The character list has the character as it was saved.
		CharacterData& data = characters[charFile];
		data.hullStatus = relativeHealth;
		data.equipment = equipDescList;
		data.equipIdMaker = equipIdMaker;
		data.collisionGroups = collisionGroups;
		data.money = money;
		data.numKills = numKills;
		data.numMissionSuccesses = numMissionSuccesses;
		data.numMissionFailures = numMissionFailures;
		data.rank = vibeRank;
		data.visits = visits;
		data.weaponGroups = weaponGroups;
		data.base = base;
		data.lastBase = unknown3F0;
		data.position = shipPosition;
		data.orientation = shipOrientation;
		data.shipArchetype = shipArchetype;
		data.room = location;
		data.system = system;
		data.missionLog = missionLog;
		data.startingRing = unknown414;
		data.commCostume = commCostume;
		data.voice = voice;
		data.baseCostume = baseCostume;
		data.interfaceState = interfaceState;
		data.relations.clear();
		for (unsigned int i = 0; i < relationCount; i++)
		{
			data.relations.push_back(relations[i]);
		}
	}
	return true;
}

//-----------------------------------------------------------------------------
// Saving
//-----------------------------------------------------------------------------

bool PlayerData::save()
{
	// Multiplayer: the active character's file, described by the time.
	if (IsMPServer())
	{
		if (!has_character() || system == 0)
		{
			return false;
		}
		auto it = characters.find(charFile);
		if (it == characters.end())
		{
			// (The shipped server wrote to a file name it did not have.)
			return false;
		}

		char date[64] = {};
		char time[64] = {};
		wchar_t text[256] = {};
		_tzset();
		_strtime(time);
		_strdate(date);
		swprintf(text, _countof(text), L"%S %S", date, time);
		return write_save(it->second.fileName, AsU16(text), 0);
	}

	// Single player: the auto save, unless the base forbids it or it is to be
	// skipped once.
	bool allowed = true;
	if ((base & ID_MASK) != 0)
	{
		const Universe::IBase* baseInfo = Universe::get_base(base);
		if (baseInfo != nullptr && baseInfo->is_autosave_forbidden())
		{
			allowed = false;
		}
	}
	if (!skipAutosave && allowed)
	{
		CHARACTER_ID name;
		CopyTruncated(name.charFilename, sizeof(name.charFilename), AUTOSAVE_NAME);
		return save_game(name, nullptr, AUTOSAVE_STRID);
	}
	skipAutosave = false;
	return false;
}

unsigned char PlayerData::save(unsigned int strid)
{
	// A save game of its own, which is also the auto save. (As shipped, the
	// result is CopyFile's, cut to a byte.)
	CHARACTER_ID name;
	unsigned char result = save_game(name, nullptr, strid);
	if (result != 0)
	{
		char path[MAX_PATH];
		char file[MAX_PATH];
		GetAccountPath(path, AsWide(accountName));
		MakePath(file, path, AUTOSAVE_NAME, FILE_EXTENSION);
		result = static_cast<unsigned char>(CopyFileA(lastSaveFile, file, FALSE));
	}
	return result;
}

bool PlayerData::save_game(const CHARACTER_ID& name, const unsigned short* description, unsigned int strid)
{
	// The given name without its extension, or a new "Save<number>".
	std::string file;
	if (name.charFilename[0] != 0)
	{
		CHARACTER_ID copy = name;
		char* dot = strchr(copy.charFilename, '.');
		if (dot != nullptr)
		{
			*dot = 0;
		}
		file = copy.charFilename;
	}
	else
	{
		char dir[MAX_PATH];
		GetAccountPath(dir, AsWide(accountName));

		// As shipped: a 16 bit number from a random start, 200 tries.
		short number = static_cast<short>(rand());
		for (int tries = 1; tries <= 200; tries++, number++)
		{
			char candidate[MAX_PATH];
			char path[MAX_PATH];
			snprintf(candidate, sizeof(candidate), "Save%04x", number);
			MakePath(path, dir, candidate, FILE_EXTENSION);
			if (GetFileAttributesA(path) == INVALID_FILE_ATTRIBUTES && GetLastError() == ERROR_FILE_NOT_FOUND)
			{
				file = candidate;
				break;
			}
		}
	}

	if (!write_save(file.c_str(), description, strid))
	{
		saveCount++;
		return false;
	}
	reload_character(file.c_str());
	return true;
}

void PlayerData::set_skip_autosave()
{
	skipAutosave = true;
}

//-----------------------------------------------------------------------------
// The new game
//-----------------------------------------------------------------------------

bool PlayerDB::create_restart_file(const char* dir)
{
	// NewPlayer.fl next to the executable (the [Player] part), then the
	// initial world of the data folder.
	char path[MAX_PATH];
	MakePath(path, dir, RESTART_NAME, FILE_EXTENSION);

	SaveGameWriter writer;
	if (!writer.open(path))
	{
		SERVER_WARNING("Failed to open '%s' for writing.\n", path);
		return false;
	}

	char file[MAX_PATH];
	char drive[_MAX_DRIVE];
	char folder[MAX_PATH];
	GetModuleFileNameA(nullptr, file, MAX_PATH);
	_splitpath(file, drive, folder, nullptr, nullptr);
	_makepath(file, drive, folder, "NewPlayer.fl", nullptr);

	SaveGameReader player;
	if (!player.open(file))
	{
		SERVER_WARNING("Failed to open '%s' for reading.\n", file);
		writer.close();
		remove(path);
		return false;
	}
	// (Written as it is; the shipped server used it as a format.)
	writer.write_text(player.text());

	DALib::Data->GetFileName(file, MAX_PATH);
	MakePath(file, file, initialWorld, nullptr);
	FILE* world = fopen(file, "rt");
	if (world == nullptr)
	{
		SERVER_WARNING("Failed to open '%s' for reading.\n", file);
		writer.close();
		remove(path);
		return false;
	}

	char buffer[512];
	size_t count;
	do
	{
		count = fread(buffer, 1, sizeof(buffer), world);
		if (count != 0)
		{
			writer.write_data(buffer, count);
		}
	}
	while (count >= sizeof(buffer));
	fclose(world);
	writer.close();
	return true;
}
