#include <algorithm>
#include <io.h>
#include <stdio.h>
#include <string.h>
#include <wchar.h>

#include <string>

#include <windows.h>

#include <Common/Archetype.h>
#include <Common/INI_Reader.h>
#include <Common/Loadout.h>
#include <Common/NewChar.h>
#include <Common/Reputation.h>
#include <Common/Universe.h>

#include "CAccount.h"
#include "PlayerDB/PlayerFiles.h"
#include "Space/SpaceDefs.h"

/*
 * PlayerData.cpp
 *
 * A slot of the player database: the account's characters (read at login,
 * listed, made, deleted, selected), and the active character's ship,
 * equipment, cargo, money, visits, mission log and trades. Reading and
 * writing the character files is CharacterFile.cpp's, the multiplayer
 * server's checks CheatChecks.cpp's.
 */

namespace
{
	// The flag set_visit adds to a visit flush_visits takes in.
	const unsigned char VISIT_FLUSHED = 0x08;

	// The order of the character list: the new game first, then the auto save,
	// then the newest.
	bool CompareCharacters(const CCharacterSet::CharacterInfo* a, const CCharacterSet::CharacterInfo* b)
	{
		if (a->unknown200 != b->unknown200)
		{
			return a->unknown200;
		}
		if (a->unknown201 != b->unknown201)
		{
			return a->unknown201;
		}
		FILETIME timeA = { a->unknown228, a->unknown22C };
		FILETIME timeB = { b->unknown228, b->unknown22C };
		return CompareFileTime(&timeA, &timeB) == 1;
	}

	// The file name of a single player save game ("Restart.fl", "AutoSave.fl").
	std::string SaveFileName(const char* name)
	{
		return std::string(name) + "." + FILE_EXTENSION;
	}

	// Whether a character file is the single player file of that name.
	bool IsSaveFile(const char* file, const char* name)
	{
		return _stricmp(SaveFileName(name).c_str(), file) == 0;
	}
}

//-----------------------------------------------------------------------------
// CharacterData
//-----------------------------------------------------------------------------

CharacterData::CharacterData() : descripStrID(0), shipArchetype(0), money(0), numKills(0), numMissionSuccesses(0),
	numMissionFailures(0), hullStatus(1.0f), baseHullStatus(1.0f), base(0), lastBase(0), room(0), system(0), rank(0),
	affiliation(static_cast<unsigned int>(-1)), interfaceState(0)
{
	fileName[0] = 0;
	timeStamp.dwLowDateTime = 0;
	timeStamp.dwHighDateTime = 0;
	position.zero();
	orientation.set_identity();
}

CharacterData::~CharacterData()
{
}

//-----------------------------------------------------------------------------
// The slot
//-----------------------------------------------------------------------------

PlayerData::PlayerData() : shipArchetype(0), relativeHealth(0.0f), rank(0), moneyNeededToNextRank(0), reputation(-1),
	money(0), worth(0), shipArchetypeWhenLanding(0), numKills(0), numMissionSuccesses(0), numMissionFailures(0),
	skipAutosave(false), saveCount(0), client(0), cheatLatch(false), interfaceState(0), damageScale(1.0f),
	tradeOffer(nullptr), tradePartner(0), system(0), ship(0), createdShip(0), base(0), unknown3F0(0), enteredBase(0),
	location(0), unknown3FC(0), account(nullptr), group(nullptr), missionID(0), missionSetBy(0), unknown410(0)
{
	// (The shipped constructor left the account name, money, statistics and
	// places uninitialised.)
	accountName[0] = 0;
	position.zero();
	orientation.set_identity();
}

bool PlayerData::has_character() const
{
	// A single player game always has one.
	if (IsMPServer())
	{
		return charFile.is_valid();
	}
	return true;
}

void PlayerData::clear()
{
	// The trade we asked for ends, and those we were asked for.
	stop_trade_request(true);
	for (unsigned int requester : tradeRequests)
	{
		PlayerData& other = Players[requester];
		if (other.tradePartner != 0)
		{
			pClient->PlayerStopTradeRequest(other.tradePartner, Players[other.client].ship);
			other.tradePartner = 0;
		}
	}
	tradeRequests.clear();

	if (reputation != -1)
	{
		Reputation::Vibe::Free(reputation);
		reputation = -1;
	}

	// (The shipped server filled the account name and the costumes with 0xCD.)
	accountName[0] = 0;
	characters.clear();
	shipArchetype = 0;
	relativeHealth = 0.0f;
	equipDescList.equip.clear();
	collisionGroups.clear();
	commCostume = Costume();
	voice = TString<32>();
	baseCostume = Costume();
	position.zero();
	orientation.set_identity();
	money = 666;
	numKills = 0;
	numMissionSuccesses = 0;
	numMissionFailures = 0;
	skipAutosave = false;
	saveCount = 0;
	if (account != nullptr)
	{
		std::vector<unsigned int>& clients = account->clients;
		clients.erase(std::remove(clients.begin(), clients.end(), client), clients.end());
	}
	client = 0;
	cheatLatch = false;

	equipIdMaker.Reset();
	system = 0;
	ship = 0;
	createdShip = 0;
	base = 0;
	enteredBase = 0;
	unknown3F0 = 0;
	location = 0;
	unknown3FC = 0;
	unknown410 = 0;
	unknown414 = ID_String("NO WHERE");
	charFile.invalidate();
	group = nullptr;
	missionSetBy = 0;
	visits.clear();
}

//-----------------------------------------------------------------------------
// The characters of the account
//-----------------------------------------------------------------------------

unsigned char PlayerData::load(const char* account_path, const SLoginInfo& info, unsigned int client_id)
{
	ci_wstring accountID(AsWide(info.account));

	account = Players.FindAccountFromName(accountID);
	if (account != nullptr)
	{
		if (account->locked)
		{
			return LOGIN_LOCKED;
		}
		if (!account->enabled)
		{
			return LOGIN_BANNED;
		}
	}

	client = client_id;
	if (account != nullptr)
	{
		account->clients.push_back(client_id);
	}

	// (Cut to the slot; the shipped server copied the login's 80 characters
	// into the 40 of the slot.)
	wcsncpy(reinterpret_cast<wchar_t*>(accountName), accountID.c_str(), _countof(accountName) - 1);
	accountName[_countof(accountName) - 1] = 0;

	unsigned char result = LOGIN_NO_FOLDER;
	if (_access(account_path, 6) == 0)
	{
		// Every character file of the folder.
		const std::string restartFile = SaveFileName(RESTART_NAME);
		bool restart = false;
		for (const std::string& file : ListFolder(account_path, "*", FILE_EXTENSION, LIST_ALL))
		{
			if (load_character(account_path, file.c_str()))
			{
				result = LOGIN_OK;
				if (!restart && _stricmp(file.c_str(), restartFile.c_str()) == 0)
				{
					restart = true;
				}
			}
		}

		if (SinglePlayer())
		{
			// A single player account always has its new game.
			if (!restart && Players.create_restart_file(account_path) && load_character(account_path, restartFile.c_str()))
			{
				result = LOGIN_OK;
			}
		}
		else
		{
			result = LOGIN_OK;
			SERVER_LOG("Login on account %S (\"%s\")\n", accountID.c_str(), account_path);

			// (The shipped server expected the account to be known here.)
			if (account != nullptr)
			{
				account->id = account_path;
			}
		}
	}

	system = 0;
	ship = 0;
	createdShip = 0;
	base = 0;
	enteredBase = 0;
	unknown3F0 = 0;
	location = 0;
	unknown3FC = 0;
	account = Players.FindAccountFromName(accountID);
	unknown410 = 0;
	return result;
}

bool PlayerData::load_character(const char* dir, const char* file)
{
	CHARACTER_ID id;
	CopyTruncated(id.charFilename, sizeof(id.charFilename), file);
	CharacterData& data = characters[id];

	char path[MAX_PATH];
	MakePath(path, dir, file, nullptr);
	if (read_character(path, data))
	{
		CopyTruncated(data.fileName, sizeof(data.fileName), file);
		return true;
	}

	// A file that cannot be read is no character.
	SERVER_WARNING("Failed to load saved game %s", path);
	characters.erase(id);
	return false;
}

void PlayerData::reload_character(const char* file)
{
	// Single player names its save games without the extension.
	char name[MAX_PATH];
	MakePath(name, nullptr, file, IsMPServer() ? nullptr : FILE_EXTENSION);

	char path[MAX_PATH];
	GetAccountPath(path, AsWide(accountName));
	MakePath(path, path, name, nullptr);

	// As shipped: a character already in the list is read over its old data
	// (the equipment and mission log lines add to the old ones).
	CHARACTER_ID id;
	CopyTruncated(id.charFilename, sizeof(id.charFilename), name);
	CharacterData& data = characters[id];
	if (read_character(path, data))
	{
		CopyTruncated(data.fileName, sizeof(data.fileName), name);
		return;
	}
	characters.erase(id);
}

void PlayerData::get_character_list(FLPACKET_CHARACTERINFO& info)
{
	// A multiplayer character in the game is saved and leaves space first.
	if (IsMPServer() && has_character())
	{
		save();
		Players.cleanup(client);
	}

	for (auto& entry : characters)
	{
		const CharacterData& data = entry.second;
		CCharacterSet::CharacterInfo* character = new CCharacterSet::CharacterInfo;

		character->id = entry.first;
		character->unknown200 = IsSaveFile(data.fileName, RESTART_NAME);
		character->unknown201 = IsSaveFile(data.fileName, AUTOSAVE_NAME);
		character->inUse = played_by_other_client(entry.first);
		character->name = data.name;
		character->description = data.description;
		character->unknown224 = data.descripStrID;
		character->unknown228 = data.timeStamp.dwLowDateTime;
		character->unknown22C = data.timeStamp.dwHighDateTime;
		if (character->unknown201)
		{
			// The auto save is described by a string resource.
			character->description = L"";
			character->unknown224 = AUTOSAVE_STRID;
		}
		character->unknown230 = data.shipArchetype;
		character->unknown234 = data.money;
		character->unknown238 = data.numKills;
		character->unknown23C = data.numMissionSuccesses;
		character->unknown240 = data.numMissionFailures;
		character->unknown244 = data.hullStatus;
		character->equipment = data.equipment;
		character->collisionGroups = data.collisionGroups;
		character->unknown260 = data.system;
		character->unknown264 = data.base;
		character->unknown268 = data.room;
		character->unknown26C = CreateID(data.voice);
		character->unknown270 = data.rank;
		character->costume = data.commCostume;
		character->commCostume = data.baseCostume;

		// Into the list in its order.
		MetaNode<CCharacterSet::CharacterInfo>* prev = nullptr;
		MetaNode<CCharacterSet::CharacterInfo>* node = nullptr;
		while (info.characters.traverse(node))
		{
			if (CompareCharacters(character, node->data))
			{
				break;
			}
			prev = node;
		}
		if (node != nullptr)
		{
			info.characters.insert_after(prev, character);
		}
		else
		{
			info.characters.append(character);
		}
	}

	// The saves that failed since the last list.
	info.unknown14 = saveCount;
	saveCount = 0;
}

bool PlayerData::played_by_other_client(const CHARACTER_ID& id) const
{
	if (account == nullptr)
	{
		return false;
	}
	for (unsigned int other : account->clients)
	{
		if (other != client && Players[other].charFile == id)
		{
			return true;
		}
	}
	return false;
}

bool PlayerData::destroy_character(const CHARACTER_ID& id, unsigned int client_id)
{
	// Not one another client of the account plays.
	if (played_by_other_client(id))
	{
		return false;
	}

	if (charFile == id)
	{
		deselect_character(client_id);
	}

	auto it = characters.find(id);
	if (it == characters.end())
	{
		return false;
	}

	// The new game stays.
	char* file = it->second.fileName;
	if (IsSaveFile(file, RESTART_NAME))
	{
		return false;
	}

	char path[MAX_PATH];
	GetAccountPath(path, AsWide(accountName));
	MakePath(path, path, file, nullptr);
	_strlwr(file);

	ci_string fileName(file);
	Players.DeleteCharacterFromID(fileName);
	_unlink(path);
	characters.erase(it);

	if (!SinglePlayer())
	{
		SERVER_LOG("Delete character on account %S (\"%s\")\n", AsWide(accountName), path);
	}
	return true;
}

void PlayerData::deselect_character(unsigned int client_id)
{
	if (SinglePlayer() || !charFile.is_valid())
	{
		return;
	}

	// The character leaves the game; the account stays logged in.
	PlayerData& player = Players[client_id];
	Players.cleanup(client_id);
	SendControllerMessage(CONTROLLER_MSG_LOGOUT, &client_id);
	if (player.group != nullptr)
	{
		player.group->HandleClientLogout(client_id);
	}
	for (unsigned int i = 1; i <= Players.maxPlayers; i++)
	{
		if (Players.is_valid(i) && i != client_id)
		{
			pClient->PlayerIsLeavingServer(i, client_id);
		}
	}
	SendControllerMessage(CONTROLLER_MSG_LOGIN, &client_id);
	charFile.invalidate();
}

bool PlayerData::select_character(const CHARACTER_ID& id, unsigned int client_id)
{
	PlayerData& player = Players[client_id];
	auto it = characters.find(id);
	if (it == characters.end() || played_by_other_client(id))
	{
		return false;
	}
	CharacterData& data = it->second;

	if (!SinglePlayer())
	{
		unsigned int groupID = Players.GetGroupID(client_id);

		// A character played before leaves the game.
		if (charFile.is_valid())
		{
			Players.cleanup(client_id);
			if (id != charFile)
			{
				SendControllerMessage(CONTROLLER_MSG_LOGOUT, &client_id);
				if (player.group != nullptr)
				{
					player.group->HandleClientLogout(client_id);
					groupID = 0;
				}
				for (unsigned int i = 1; i <= Players.maxPlayers; i++)
				{
					if (Players.is_valid(i) && i != client_id)
					{
						pClient->PlayerIsLeavingServer(i, client_id);
					}
				}
				SendControllerMessage(CONTROLLER_MSG_LOGIN, &client_id);
			}
		}

		// The players learn of each other.
		charFile = id;
		pClient->Send_FLPACKET_SERVER_PLAYERLIST_2(client_id);

		const unsigned short* name = AsU16(data.name.c_str());
		const unsigned int maxPlayers = Players.maxPlayers;
		for (unsigned int i = 1; i <= maxPlayers; i++)
		{
			if (!Players.is_valid(i))
			{
				continue;
			}
			PlayerData& other = Players[i];
			if (!other.has_character())
			{
				continue;
			}

			unsigned int otherRank = 0;
			Reputation::Vibe::GetRank(other.get_reputation(), otherRank);
			const unsigned int otherGroupID = Players.GetGroupID(i);
			if (i != client_id)
			{
				pClient->Send_FLPACKET_SERVER_PLAYERLIST(client_id, other.get_character_name(), i, 1);
				pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_4(client_id, i, otherGroupID);
				pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_3(client_id, i, otherRank);
				pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_5(client_id, i, other.system);
			}
			pClient->Send_FLPACKET_SERVER_PLAYERLIST(i, name, client_id, 0);
			pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_4(i, client_id, groupID);
			pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_3(i, client_id, data.rank);
			pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_5(i, client_id, data.system);
		}
	}

	// The file, for the game time (single player) and the controllers.
	char path[MAX_PATH];
	GetAccountPath(path, AsWide(accountName));
	MakePath(path, path, data.fileName, nullptr);
	SaveGameReader file;
	file.open(path);
	INI_Reader ini;
	ini.open_memory(file.text(), file.size());
	if (SinglePlayer())
	{
		LoadGameTime(ini);
	}

	base = data.base;
	unknown3F0 = data.lastBase;
	location = data.room;
	if ((base & ID_MASK) != 0)
	{
		unknown3F0 = base;
		const Universe::IBase* baseInfo = Universe::get_base(base);
		system = baseInfo != nullptr ? baseInfo->get_system() : data.system;
	}
	else
	{
		system = data.system;
	}

	// A reputation of its own.
	if (reputation != -1)
	{
		Reputation::Vibe::Free(reputation);
		reputation = -1;
	}
	AllocReputationID(reputation);
	Reputation::Vibe::Alloc(reputation);
	Reputation::Vibe::SetClientID(reputation, client_id);
	const FmtStr empty;
	Reputation::Vibe::Set(reputation, data.affiliation, data.rank, static_cast<unsigned char>(data.relations.size()),
		data.relations.data(), empty, empty, AsU16(data.name.c_str()));

	commCostume = data.commCostume;
	voice = data.voice;
	baseCostume = data.baseCostume;
	position = data.position;
	orientation = data.orientation;
	shipArchetype = data.shipArchetype;
	relativeHealth = data.hullStatus;
	equipDescList.equip = data.equipment.equip;
	collisionGroups = data.collisionGroups;
	money = data.money;
	equipIdMaker = data.equipIdMaker;
	numKills = data.numKills;
	numMissionSuccesses = data.numMissionSuccesses;
	numMissionFailures = data.numMissionFailures;
	saveCount = 0;
	location = 0;
	unknown3FC = 0;
	ship = 0;
	createdShip = 0;
	unknown410 = 0;
	skipAutosave = false;
	unknown414 = data.startingRing;
	rank = data.rank;
	weaponGroups = data.weaponGroups;
	visits = data.visits;
	missionLog = data.missionLog;
	interfaceState = data.interfaceState;

	// What the client keeps for the player.
	send_visits(client_id);
	pClient->Send_FLPACKET_COMMON_SET_WEAPON_GROUP(client_id, weaponGroups);
	send_mission_log(client_id);
	pClient->Send_FLPACKET_COMMON_SET_INTERFACE_STATE(client_id, interfaceState);

	struct
	{
		unsigned int client;
		INI_Reader* ini;
	} message = { client_id, &ini };
	SendControllerMessage(CONTROLLER_MSG_CHARACTER_LOADED, &message);
	return true;
}

bool PlayerData::create_character(const SCreateCharacterInfo& info)
{
	// The character's file in the account's folder.
	const std::wstring name = NewCharacterName(info);
	char path[MAX_PATH];
	char encoded[MAX_PATH];
	GetAccountPath(path, AsWide(accountName));
	EncodeName(encoded, name.c_str());
	const std::string fileName = std::string(encoded) + "." + FILE_EXTENSION;
	MakePath(path, path, encoded, FILE_EXTENSION);

	// The choices of the new character screen.
	const NewChar::Faction* faction = NewChar::TheDB->find_faction(info.nickName);
	const NewChar::Package* package = NewChar::TheDB->find_package(info.package);
	const NewChar::Base* base = NewChar::TheDB->find_base(info.base);
	const NewChar::Pilot* pilot = NewChar::TheDB->find_pilot(info.pilot);
	if (faction == nullptr && package == nullptr && base == nullptr && pilot == nullptr)
	{
		return false;
	}

	// The template next to the executable, with the choices filled in. (As
	// shipped, a choice that is not known leaves an empty file.)
	bool created = false;
	SaveGameWriter writer;
	if (writer.open(path))
	{
		char exe[MAX_PATH];
		char drive[_MAX_DRIVE];
		char dir[MAX_PATH];
		GetModuleFileNameA(nullptr, exe, MAX_PATH);
		_splitpath(exe, drive, dir, nullptr, nullptr);
		_makepath(exe, drive, dir, SinglePlayer() ? "NewCharacter.fl" : "MPNewCharacter.fl", nullptr);

		SaveGameReader templ;
		INI_Reader ini;
		if (templ.open(exe))
		{
			ini.open_memory(templ.text(), templ.size());
			if (faction != nullptr && package != nullptr && base != nullptr && pilot != nullptr)
			{
				while (ini.read_header())
				{
					writer.write_header(ini.get_header_ptr());
					while (ini.read_value())
					{
						const char* key = ini.get_name_ptr();
						if (_stricmp(key, "%%Package%%") == 0)
						{
							// The ship and its loadout.
							writer.write_string("ship_archetype", package->ship.c_str());
							const Loadout::Map* loadout = Loadout::Get(Loadout::GetID(package->loadout.c_str()));
							if (loadout == nullptr)
							{
								// (The shipped server expected the loadout to exist.)
								continue;
							}
							for (const EquipDesc& item : loadout->equipment.equip)
							{
								const Archetype::Equipment* equipment = Archetype::GetEquipment(item.get_arch_id());
								if (equipment == nullptr)
								{
									continue;
								}
								char line[256];
								if (item.is_equipped())
								{
									snprintf(line, sizeof(line), "%u, %s", equipment->get_id(),
										static_cast<const char*>(item.get_hardpoint()));
									writer.write_string("equip", line);
								}
								else
								{
									snprintf(line, sizeof(line), "%u, %d", equipment->get_id(), item.get_count());
									writer.write_string("cargo", line);
								}
							}
							continue;
						}

						// The values, the %%...%% ones replaced.
						std::string line;
						const unsigned int count = ini.get_num_parameters();
						for (unsigned int i = 0; i < count; i++)
						{
							if (i != 0)
							{
								line += ", ";
							}

							const char* value = ini.get_value_string(i);
							std::string replaced;
							if (value[0] == '%')
							{
								if (_stricmp(value, "%%Name%%") == 0)
								{
									replaced = TextToHex(name.c_str());
									value = replaced.c_str();
								}
								else if (_stricmp(value, "%%Faction%%") == 0)
								{
									value = faction->nickname.c_str();
								}
								else if (_stricmp(value, "%%Money%%") == 0)
								{
									replaced = std::to_string(package->money);
									value = replaced.c_str();
								}
								else if (_stricmp(value, "%%Base_Costume%%") == 0)
								{
									value = pilot->baseCostume.c_str();
								}
								else if (_stricmp(value, "%%Comm_Costume%%") == 0)
								{
									value = pilot->commCostume.c_str();
								}
								else if (_stricmp(value, "%%Voice%%") == 0)
								{
									value = pilot->voice.c_str();
								}
								else if (_stricmp(value, "%%Home_System%%") == 0)
								{
									const Universe::IBase* home = Universe::get_base(base->id);
									if (home != nullptr)
									{
										const Universe::ISystem* homeSystem = Universe::get_system(home->get_system());
										if (homeSystem != nullptr)
										{
											value = homeSystem->get_nickname();
										}
									}
								}
								else if (_stricmp(value, "%%Home_Base%%") == 0)
								{
									value = base->nickname.c_str();
								}
							}
							line += value;
						}
						writer.write_string(key, line.c_str());
					}
					writer.write_line(nullptr);
				}
				created = true;
			}
			ini.close();
		}
		writer.close();
	}

	if (created)
	{
		reload_character(fileName.c_str());
		if (!SinglePlayer())
		{
			SERVER_LOG("Create character on account %S (\"%s\")\n", AsWide(accountName), path);
		}
	}
	return created;
}

void PlayerData::reload_ship_data()
{
	if (!IsMPServer())
	{
		SERVER_ERROR("reload_ship_data() is not valid in singleplayer\n");
	}

	base = unknown3F0;
	CharacterData& data = characters[charFile];
	relativeHealth = data.baseHullStatus;
	collisionGroups = data.baseCollisionGroups;

	// The equipment mounted at the base, and the consumables of the cargo now.
	EquipDescList equipment;
	for (const EquipDesc& item : data.baseEquipment.equip)
	{
		if (item.is_equipped())
		{
			equipment.equip.push_back(item);
		}
	}
	for (const EquipDesc& item : equipDescList.equip)
	{
		if (item.is_equipped())
		{
			continue;
		}
		// (Equipment that is not known is left out; the shipped server
		// expected it to be.)
		const Archetype::Equipment* archetype = Archetype::GetEquipment(item.get_arch_id());
		if (archetype == nullptr)
		{
			continue;
		}
		const Archetype::AClassType type = archetype->get_class_type();
		if (type == Archetype::SHIELD_BATTERY || type == Archetype::REPAIR_KIT || type == Archetype::MUNITION ||
			type == Archetype::MINE || type == Archetype::COUNTER_MEASURE)
		{
			equipment.equip.push_back(item);
		}
	}

	equipDescList.equip = equipment.equip;
	data.baseEquipment.equip = equipDescList.equip;
	data.equipment.equip = equipDescList.equip;
}

//-----------------------------------------------------------------------------
// The ship, its equipment and cargo
//-----------------------------------------------------------------------------

void PlayerData::set_difficulty_scale(float scale)
{
	damageScale = scale > 0.0f ? scale : 0.0f;
	damageScale = damageScale < 2.0f ? damageScale : 2.0f;
}

unsigned int PlayerData::get_ship_archetype()
{
	return shipArchetype;
}

void PlayerData::set_ship_archetype(unsigned int arch_id)
{
	// An archetype that is not known is ignored.
	if (arch_id != 0 && Archetype::GetShip(arch_id) == nullptr)
	{
		return;
	}

	if (shipArchetype != arch_id)
	{
		collisionGroups.clear();
		if ((arch_id & ID_MASK) != 0)
		{
			const Archetype::Ship* archetype = Archetype::GetShip(arch_id);
			if (archetype != nullptr)
			{
				archetype->get_undamaged_collision_group_list(collisionGroups);
			}
			else
			{
				SERVER_ERROR("Error retrieving ship type %u", arch_id);
			}
		}
	}

	shipArchetype = arch_id;
	pClient->Send_FLPACKET_SERVER_SETSHIPARCH(client, arch_id);
	SendControllerMessage(CONTROLLER_MSG_SHIP_CHANGED, &client);
}

float PlayerData::get_relative_health()
{
	return relativeHealth;
}

void PlayerData::set_hull_status(float status, bool notify)
{
	relativeHealth = status;
	if (notify)
	{
		pClient->Send_FLPACKET_SERVER_SETHULLSTATUS(client, status);
	}
}

const Vector& PlayerData::get_position()
{
	return position;
}

const Matrix& PlayerData::get_orientation()
{
	return orientation;
}

EquipDescList& PlayerData::get_equip_desc_list()
{
	return equipDescList;
}

void PlayerData::set_equipment(const EquipDescList& list)
{
	if (!has_character())
	{
		return;
	}

	// New items get ids.
	equipDescList = list;
	for (EquipDesc& item : equipDescList.equip)
	{
		if (item.get_id() == SUBOBJ_ID_NONE)
		{
			item.set_id(equipIdMaker.CreateEquipID());
		}
	}

	EquipDescVector equipment(equipDescList);
	pClient->Send_FLPACKET_SERVER_SETEQUIPMENT(client, equipment);
	SendControllerMessage(CONTROLLER_MSG_PLAYER_CHANGED, &client);
}

CollisionGroupList& PlayerData::get_collision_groups()
{
	return collisionGroups;
}

void PlayerData::set_collision_groups(const CollisionGroupList& groups)
{
	collisionGroups = groups;
	pClient->Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(client, collisionGroups);
}

void PlayerData::set_group_health(unsigned short id, float health)
{
	for (CollisionGroupDesc& group : collisionGroups)
	{
		if (group.id == id)
		{
			group.health = health;
			return;
		}
	}
}

unsigned short PlayerData::add_item(unsigned int arch_id, const CacheString& hardpoint, int count, float status,
	bool equipped, bool mission, bool notify)
{
	if (!has_character())
	{
		return SUBOBJ_ID_NONE;
	}

	// Cargo that stacks joins an undamaged stack of its kind (and its id);
	// mission cargo never does.
	const bool combine = arch_is_combinable(arch_id) && !mission;
	const EquipDesc* stack = combine ? equipDescList.find_matching_cargo(arch_id, 0, 1.0f) : nullptr;
	const unsigned short id = stack != nullptr ? stack->get_id() : equipIdMaker.CreateEquipID();

	EquipDesc item;
	item.set_arch_id(arch_id);
	item.set_id(id);
	item.set_hardpoint(hardpoint);
	item.set_count(count);
	item.set_status(status);
	item.set_equipped(equipped);
	item.set_temporary(mission);
	const int result = equipDescList.add_equipment_item(item, combine);

	if (notify)
	{
		pClient->Send_FLPACKET_SERVER_SETADDITEM(client, result, item);
	}
	SendControllerMessage(CONTROLLER_MSG_PLAYER_CHANGED, &client);
	return id;
}

void PlayerData::modify_item(unsigned short id, const CacheString& hardpoint, int count, float status, bool equipped,
	bool)
{
	if (!has_character())
	{
		return;
	}

	EquipDesc* item = equipDescList.find_equipment_item(id);
	if (item == nullptr)
	{
		SERVER_ERROR("PlayerData::modify_item(): CLI(%d) ID(0x%X) NEW_STATUS(%f). "
			"Couldn't find item, expect strange inventory behavior", client, id, status);
		return;
	}

	item->set_hardpoint(hardpoint);
	item->set_count(count);
	item->set_status(status);
	item->set_equipped(equipped);
	SendControllerMessage(CONTROLLER_MSG_PLAYER_CHANGED, &client);
}

void PlayerData::remove_item(unsigned short id, int count, bool notify)
{
	if (!has_character())
	{
		return;
	}

	const int result = equipDescList.remove_equipment_item(id, count);
	if (notify)
	{
		pClient->Send_FLPACKET_SERVER_SETREMOVEITEM(client, result, id, count);
	}
	SendControllerMessage(CONTROLLER_MSG_PLAYER_CHANGED, &client);
}

unsigned short PlayerData::add_cargo(unsigned int arch_id, int count, float status, bool mission, bool notify)
{
	return add_item(arch_id, EquipDesc::CARGO_BAY_HP_NAME, count, status, false, mission, notify);
}

void PlayerData::remove_cargo(unsigned int good, int count, float health, bool notify)
{
	const EquipDesc* cargo = equipDescList.find_matching_cargo(good, count, health);
	if (cargo != nullptr)
	{
		remove_item(cargo->get_id(), count, notify);
	}
	else
	{
		SERVER_WARNING("Tried to remove cargo player doesn't have!");
	}
}

void PlayerData::prepare_launch()
{
	// Nothing to do in this build.
}

//-----------------------------------------------------------------------------
// Money and rank
//-----------------------------------------------------------------------------

int PlayerData::get_money()
{
	if (money < 0)
	{
		return 0;
	}
	return money > MAX_MONEY ? MAX_MONEY : money;
}

void PlayerData::set_money(int amount)
{
	if (!has_character())
	{
		return;
	}

	if (amount < 0)
	{
		amount = 0;
	}
	else if (amount > MAX_MONEY)
	{
		amount = MAX_MONEY;
	}
	money = amount;
	pClient->Send_FLPACKET_SERVER_SETCASH(client, amount);
	SendControllerMessage(CONTROLLER_MSG_PLAYER_CHANGED, &client);
}

void PlayerData::adjust_cash(int amount, bool earned)
{
	// Money the server gives is part of what the player is worth.
	if (earned)
	{
		worth += amount;
	}

	int cash = money + amount;
	if (!has_character())
	{
		return;
	}

	if (cash < 0)
	{
		cash = 0;
	}
	else if (cash > MAX_MONEY)
	{
		cash = MAX_MONEY;
	}
	money = cash;
	pClient->Send_FLPACKET_SERVER_SETCASH(client, cash);
	SendControllerMessage(CONTROLLER_MSG_PLAYER_CHANGED, &client);
}

int PlayerData::get_rank()
{
	return rank;
}

const unsigned short* PlayerData::get_character_name()
{
	static const wchar_t BAD_NAME[] = L">>>BAD   NAME<<<";

	FmtStr first;
	FmtStr second;
	const unsigned short* name = AsU16(BAD_NAME);
	if (Reputation::Vibe::GetName(reputation, first, second, name) == -2)
	{
		name = AsU16(BAD_NAME);
	}
	return name;
}

//-----------------------------------------------------------------------------
// Visits
//-----------------------------------------------------------------------------

void PlayerData::add_visit(unsigned int id, unsigned char flags)
{
	newVisits.push_back(VisitEntry{ id, flags });
}

void PlayerData::set_visit(unsigned int id, unsigned char flags)
{
	auto it = visits.find(id);
	if (it != visits.end())
	{
		flags |= it->second;
	}
	visits[id] = flags;
}

bool PlayerData::visit_allowed(unsigned int id, unsigned char flags)
{
	// Not when the flags, with those noted, have both 0x10 and the flushed bit.
	auto it = visits.find(id);
	if (it != visits.end())
	{
		flags |= it->second;
	}
	return !((flags & 0x10) != 0 && (flags & VISIT_FLUSHED) != 0);
}

void PlayerData::flush_visits()
{
	for (const VisitEntry& visit : newVisits)
	{
		set_visit(visit.id, visit.flags | VISIT_FLUSHED);
	}
	newVisits.clear();
}

void PlayerData::send_visits(unsigned int to)
{
	std::vector<VisitEntry> list;
	list.reserve(visits.size());
	for (const auto& visit : visits)
	{
		list.push_back(VisitEntry{ visit.first, static_cast<unsigned char>(visit.second) });
	}
	pClient->Send_FLPACKET_COMMON_SET_VISITED_STATE(to, list);
}

//-----------------------------------------------------------------------------
// What the client keeps on the server
//-----------------------------------------------------------------------------

void PlayerData::set_weapon_groups(const char* groups)
{
	weaponGroups = groups;
}

void PlayerData::set_mission_log(const MissionLogData& log)
{
	// 0: empty; 1: the entries put at the head.
	if (log.type == 0)
	{
		missionLog.clear();
	}
	else if (log.type == 1)
	{
		for (const FmtStr& text : log.entries)
		{
			missionLog.push_front(text);
		}
	}
}

void PlayerData::send_mission_log(unsigned int to)
{
	MissionLogData log;
	log.type = 1;
	log.entries = missionLog;
	pClient->Send_FLPACKET_COMMON_SET_MISSION_LOG(to, log);
}

//-----------------------------------------------------------------------------
// Trade between players
//-----------------------------------------------------------------------------

void PlayerData::request_trade(unsigned int other)
{
	stop_trade_request(true);

	PlayerData& partner = Players[other];
	if (partner.client != 0)
	{
		partner.tradeRequests.push_back(client);
		tradePartner = other;
		pClient->PlayerRequestTrade(other, ship);
	}
}

void PlayerData::stop_trade_request(bool remove)
{
	if (tradePartner == 0)
	{
		return;
	}

	pClient->PlayerStopTradeRequest(tradePartner, Players[client].ship);
	if (remove)
	{
		Players[tradePartner].tradeRequests.remove(client);
	}
	tradePartner = 0;
}

void PlayerData::terminate_trade()
{
	if (tradeOffer != nullptr)
	{
		Server.TerminateTrade(client, 0);
	}
}
