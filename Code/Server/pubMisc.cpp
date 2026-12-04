#include <stdlib.h>
#include <string.h>

#include <list>

#include <windows.h>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <ReadFile/FileSys.h>

#include <Common/Archetype.h>
#include <Common/BaseDataList.h>
#include <Common/CostumeDescriptions.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <Common/Loadout.h>
#include <Common/RoomData.h>
#include <Common/TString.h>
#include <Common/Universe.h>

#include "ServerInternal.h"

/*
 * pubMisc.cpp
 *
 * The pub:: functions that look things up for the content: archetypes,
 * goods, loadouts, systems, bases and their rooms, the game time; the
 * timers of the controllers, the music and sounds of a client, and saving a
 * single player game.
 */

namespace
{
	// A timer of pub::SetTimer: when its time runs out, the controller gets
	// the caller's data.
	struct Timer
	{
		unsigned int controller;
		pub::Controller::TimerExpired expired;
		float time;								// seconds left
	};

	std::list<Timer> timers;

	// How many timers may fire in one frame; the others wait for the next.
	const unsigned int MAX_FIRED_TIMERS = 128;
}

void UpdateTimers(float delta)
{
	std::list<Timer>::iterator fired[MAX_FIRED_TIMERS];
	unsigned int count = 0;

	for (std::list<Timer>::iterator it = timers.begin(); it != timers.end(); ++it)
	{
		it->time -= delta;
		if (count < MAX_FIRED_TIMERS && it->time < 0.0f)
		{
			fired[count++] = it;
			if (count == MAX_FIRED_TIMERS)
			{
				// As shipped: the text says 64, the limit is 128.
				TString<256> text;
				text.format("%x timers are trying to fire on the same frame.  Only 64 will fire now.  The next ones will "
					"fire on the next frame.", static_cast<unsigned int>(timers.size()));
				SERVER_WARNING("%s", text.data);
			}
		}
	}

	for (unsigned int i = 0; i < count; i++)
	{
		pub::Controller::_SendMessage(fired[i]->controller, CONTROLLER_MSG_TIMER_EXPIRED, &fired[i]->expired);
		timers.erase(fired[i]);
	}
}

int pub::TranslateGoodToMsgIdPrefix(unsigned int good, TString<64>& prefix)
{
	const GoodInfo* info = GoodList::find_by_id(good);
	if (info == nullptr)
	{
		return -4;
	}
	prefix = info->GetMsgIdPrefix().data;
	return 0;
}

int pub::TranslateShipToMsgIdPrefix(unsigned int arch_id, TString<64>& prefix)
{
	const Archetype::Ship* ship = Archetype::GetShip(arch_id);
	if (ship == nullptr)
	{
		return -4;
	}
	prefix = ship->GetMsgIdPrefix().data;
	return 0;
}

int pub::TranslateSystemToMsgIdPrefix(unsigned int system, TString<64>& prefix)
{
	const Universe::ISystem* info = Universe::get_system(system);
	if (info == nullptr)
	{
		return -4;
	}
	prefix = info->GetMsgIdPrefix().data;
	return 0;
}

bool pub::SinglePlayer()
{
	return ::SinglePlayer();
}

int pub::GetFullHealth(const unsigned int& arch_id, unsigned int& hit_pts)
{
	if ((arch_id & 0x3FFFFFFF) == 0)
	{
		return -4;
	}
	const Archetype::Ship* ship = Archetype::GetShip(arch_id);
	if (ship == nullptr)
	{
		return -2;
	}
	hit_pts = static_cast<unsigned int>(ship->hitPoints);
	return 0;
}

int pub::GetShipArchSTRID(const unsigned int& arch_id, unsigned int& name)
{
	if ((arch_id & 0x3FFFFFFF) == 0)
	{
		return -4;
	}

	// (An unknown archetype is not found; the original read through a null
	// pointer.)
	const Archetype::Ship* ship = Archetype::GetShip(arch_id);
	if (ship == nullptr)
	{
		return -2;
	}
	name = ship->idsName;
	return (name & 0x3FFFFFFF) != 0 ? 0 : -2;
}

int pub::FindHardpoint(const char* name, unsigned int arch_id, Vector& position, Matrix& orientation)
{
	// (An unknown archetype is not found; the original read through a null
	// pointer.)
	const Archetype::Ship* ship = Archetype::GetShip(arch_id);
	if (ship == nullptr)
	{
		return -2;
	}

	ARCHETYPE_INDEX archetype;
	if (!Archetype::Load(ship->archName, &archetype, nullptr))
	{
		return -2;
	}

	const int result = HardpointPositionA(archetype, name, &position, &orientation) ? 0 : -3;
	DALib::Engine->release_archetype(archetype);
	return result;
}

int pub::GetShipID(unsigned int& arch_id, const char* nickname)
{
	if (nickname == nullptr || *nickname == 0)
	{
		return -4;
	}
	arch_id = Archetype::GetShipID(ID_String(nickname));
	return (arch_id & 0x3FFFFFFF) != 0 ? 0 : -2;
}

int pub::GetType(const unsigned int& arch_id, unsigned int& type)
{
	if ((arch_id & 0x3FFFFFFF) == 0)
	{
		return -4;
	}
	const Archetype::Ship* ship = Archetype::GetShip(arch_id);
	if (ship == nullptr)
	{
		return -2;
	}
	type = ship->type;
	return 0;
}

int pub::GetSolarType(const unsigned int& arch_id, unsigned int& type)
{
	if ((arch_id & 0x3FFFFFFF) == 0)
	{
		return -4;
	}
	const Archetype::Solar* solar = Archetype::GetSolar(arch_id);
	if (solar == nullptr)
	{
		return -2;
	}
	type = solar->type;
	return 0;
}

int pub::GetMaxHitPoints(const unsigned int& arch_id, int& hit_pts)
{
	if ((arch_id & 0x3FFFFFFF) == 0)
	{
		return -4;
	}
	const Archetype::Solar* solar = Archetype::GetSolar(arch_id);
	if (solar == nullptr)
	{
		return -2;
	}
	hit_pts = static_cast<int>(solar->hitPoints);
	return 0;
}

int pub::GetGoodProperties(const unsigned int& good, float& volume, float& price)
{
	if ((good & 0x3FFFFFFF) == 0)
	{
		return -4;
	}

	// As shipped: 'price' gets the equipment's mass.
	const Archetype::Equipment* equipment = Archetype::GetEquipment(Good2Arch(good));
	if (equipment == nullptr)
	{
		return -2;
	}
	volume = equipment->volume;
	price = equipment->mass;
	return 0;
}

int pub::IsCommodity(const unsigned int& good, bool& commodity)
{
	const GoodInfo* info = GoodList::find_by_id(good);
	if (info == nullptr)
	{
		return -4;
	}
	commodity = info->type == 0;
	return 0;
}

int pub::GetCargoHoldSize(const unsigned int& arch_id, unsigned int& volume)
{
	volume = 0;
	if ((arch_id & 0x3FFFFFFF) == 0)
	{
		return -4;
	}
	const Archetype::Ship* ship = Archetype::GetShip(arch_id);
	if (ship == nullptr)
	{
		return -2;
	}
	volume = static_cast<unsigned int>(ship->holdSize);
	return 0;
}

int pub::GetLoadoutName(const unsigned int& loadout, char* name, int size)
{
	// As shipped: the buffer must already hold a non-empty string.
	if (name == nullptr || *name == 0)
	{
		return -2;
	}

	const Loadout::Map* map = Loadout::Get(loadout);
	if (map == nullptr)
	{
		return -2;
	}
	const char* nickname = map->nickname.get_string();
	if (nickname == nullptr)
	{
		return -2;
	}

	// (Cut to fit and terminated; the original left a nickname that fills
	// the buffer unterminated.)
	CopyTruncated(name, size, nickname);
	return 0;
}

int pub::GetLoadoutID(unsigned int& loadout, const char* nickname)
{
	if (nickname == nullptr || *nickname == 0)
	{
		return -4;
	}
	const unsigned int id = Loadout::GetID(nickname);
	if (id == 0)
	{
		return -2;
	}
	loadout = id;
	return 0;
}

int pub::GetLoadout(EquipDescVector& equipment, const unsigned int& loadout)
{
	if (loadout == 0)
	{
		return -4;
	}
	const Loadout::Map* map = Loadout::Get(loadout);
	if (map == nullptr)
	{
		return -2;
	}
	equipment = map->equipment;
	return 0;
}

int pub::GetEquipmentID(unsigned int& arch_id, const char* nickname)
{
	if (nickname == nullptr || *nickname == 0)
	{
		return -4;
	}
	arch_id = Archetype::GetEquipmentID(ID_String(nickname));
	return (arch_id & 0x3FFFFFFF) != 0 ? 0 : -2;
}

int pub::GetGoodID(unsigned int& good, const char* nickname)
{
	if (nickname == nullptr || *nickname == 0)
	{
		return -4;
	}
	const GoodInfo* info = GoodList::find_by_nickname(nickname);
	if (info == nullptr)
	{
		return -2;
	}
	good = info->goodID;
	return (good & 0x3FFFFFFF) != 0 ? 0 : -2;
}

int pub::TranslateArchToGood(const unsigned int& arch_id, unsigned int& good)
{
	if (arch_id == 0)
	{
		return -4;
	}
	good = Arch2Good(arch_id);
	return (good & 0x3FFFFFFF) != 0 ? 0 : -2;
}

int pub::GetVoiceID(unsigned int& voice, const char* nickname)
{
	if (nickname == nullptr || *nickname == 0)
	{
		return -4;
	}
	voice = CreateID(nickname);
	return 0;
}

int pub::GetCostumeID(int& costume_id, const char* nickname)
{
	if (nickname == nullptr || *nickname == 0)
	{
		return -4;
	}
	const costume* found = GetCostumeDescriptions()->find_costume(nickname);
	costume_id = found != nullptr ? found->id : 0;
	return costume_id != 0 ? 0 : -2;
}

IFileSystem* pub::GetDataPath()
{
	return DALib::Data;
}

int pub::GetTime(double& seconds)
{
	// In game days.
	seconds = GetGameTime() * DaysPerSecond;
	return 0;
}

int pub::GetRwTime(double& seconds)
{
	seconds = GetGameTime();
	return 0;
}

bool pub::NextSystemID(unsigned int& system)
{
	// The system after 'system' (0: the first one).
	Universe::ISystem* info = Universe::GetFirstSystem();
	if (system != 0)
	{
		while (info != nullptr)
		{
			const bool found = info->get_id() == system;
			info = Universe::GetNextSystem();
			if (found)
			{
				break;
			}
		}
	}

	if (info == nullptr)
	{
		return false;
	}
	system = info->get_id();
	return true;
}

bool pub::NextBaseID(unsigned int& base)
{
	// The base after 'base' (0: the first one).
	Universe::IBase* info = Universe::GetFirstBase();
	if (base != 0)
	{
		while (info != nullptr)
		{
			const bool found = info->get_id() == base;
			info = Universe::GetNextBase();
			if (found)
			{
				break;
			}
		}
	}

	if (info == nullptr)
	{
		return false;
	}
	base = info->get_id();
	return true;
}

int pub::GetSystemID(unsigned int& system, const char* nickname)
{
	if (nickname == nullptr || *nickname == 0)
	{
		return -4;
	}
	const unsigned int id = Universe::get_system_id(nickname);
	if ((id & 0x3FFFFFFF) == 0)
	{
		return -2;
	}
	system = id;
	return 0;
}

int pub::GetSystemGateConnection(const unsigned int& gate, unsigned int& system)
{
	system = Universe::get_gate_system(gate);
	return (system & 0x3FFFFFFF) != 0 ? 0 : -2;
}

int pub::GetBaseID(unsigned int& base, const char* nickname)
{
	base = 0;
	if (nickname == nullptr || *nickname == 0)
	{
		return -4;
	}

	// As shipped: an unknown nickname answers -4, not -2.
	const unsigned int id = Universe::get_base_id(nickname);
	if ((id & 0x3FFFFFFF) == 0)
	{
		return -4;
	}
	base = id;
	return 0;
}

int pub::BuildSystemReader(INI_Reader& ini, const unsigned int& system)
{
	ini.close();

	const Universe::ISystem* info = Universe::get_system(system);
	if (info == nullptr)
	{
		return -2;
	}

	char path[MAX_PATH];
	Universe::get_filename(path, info->get_file());
	if (!ini.open(path, false))
	{
		SERVER_ERROR("missing System file '%s'", path);
		return -2;
	}
	return 0;
}

int pub::BuildBaseReader(INI_Reader& ini, const unsigned int& base)
{
	ini.close();

	Universe::IBase* info = Universe::get_base(base);
	if (info == nullptr)
	{
		return -2;
	}

	char directory[MAX_PATH];
	char path[MAX_PATH];
	DALib::Data->GetFileName(directory, sizeof(directory));
	_makepath(path, nullptr, directory, info->get_file(), nullptr);
	return ini.open(path, false) ? 0 : -2;
}

unsigned int pub::GetSystemNickname(char* nickname, unsigned int size, const unsigned int& system)
{
	// 0 when copied (or no such system), else the size needed.
	const Universe::ISystem* info = Universe::get_system(system);
	if (info == nullptr)
	{
		return 0;
	}
	const char* text = info->get_nickname();
	const unsigned int needed = static_cast<unsigned int>(strlen(text)) + 1;
	if (size < needed)
	{
		return needed;
	}
	strcpy(nickname, text);
	return 0;
}

unsigned int pub::GetBaseNickname(char* nickname, unsigned int size, const unsigned int& base)
{
	// 0 when copied (or no such base), else the size needed.
	Universe::IBase* info = Universe::get_base(base);
	if (info == nullptr)
	{
		return 0;
	}
	const char* text = info->get_nickname();
	const unsigned int needed = static_cast<unsigned int>(strlen(text)) + 1;
	if (size < needed)
	{
		return needed;
	}
	strcpy(nickname, text);
	return 0;
}

int pub::GetBaseStridName(unsigned int& name, const unsigned int& base)
{
	Universe::IBase* info = Universe::get_base(base);
	if (info == nullptr)
	{
		return -2;
	}
	name = info->get_name();
	return 0;
}

int pub::GetLocations(const unsigned int& base, unsigned int* const locations, unsigned int max_locations,
	unsigned int& count)
{
	// The rooms a base can have.
	static const char* const rooms[] = { "Bar", "Deck", "Trader", "Equipment", "Cityscape", "ShipDealer", "Planetside" };

	unsigned int found = 0;
	if (BaseDataList_get()->get_base_data(base) != nullptr)
	{
		for (const char* room : rooms)
		{
			const unsigned int location = MakeLocationID(base, room);
			if (BaseDataList_get()->get_room_data(location) != nullptr && found < max_locations)
			{
				locations[found++] = location;
			}
		}
	}
	count = found;
	return 0;
}

unsigned int pub::GetLocationNickname(char* nickname, unsigned int size, const unsigned int& location)
{
	// 0 when copied (or no such room), else the size needed. (An unknown room
	// is no such room; the original read through a null pointer.)
	const RoomData* room = BaseDataList_get()->get_room_data(location);
	if (room == nullptr)
	{
		return 0;
	}
	const char* text = room->nickname;
	const unsigned int needed = static_cast<unsigned int>(strlen(text)) + 1;
	if (size < needed)
	{
		return needed;
	}
	strcpy(nickname, text);
	return 0;
}

int pub::GetBases(const unsigned int& system, unsigned int* const bases, unsigned int max_bases, unsigned int& count)
{
	unsigned int found = 0;
	for (Universe::IBase* base = Universe::GetFirstBase(); base != nullptr; base = Universe::GetNextBase())
	{
		if (base->get_system() == system && found < max_bases)
		{
			bases[found++] = base->get_id();
		}
	}
	count = found;
	return 0;
}

int pub::GetSystem(unsigned int& system, const unsigned int& base)
{
	system = 0;
	Universe::IBase* info = Universe::get_base(base);
	if (info == nullptr)
	{
		return -2;
	}
	system = info->get_system();
	return 0;
}

int pub::SetTimer(const unsigned int& controller, const Controller::TimerExpired& expired, float seconds)
{
	if (seconds < 0.0f)
	{
		return -4;
	}

	Timer timer;
	timer.controller = controller;
	timer.expired = expired;
	timer.time = seconds;
	timers.push_back(timer);
	return 0;
}

unsigned int pub::GetNicknameId(const char* nickname)
{
	return CreateID(nickname);
}

unsigned short pub::MakeId(const char* name)
{
	return ::MakeId(name);
}

int pub::Audio::SetMusic(unsigned int client, const Tryptich& music)
{
	pClient->Send_FLPACKET_SERVER_SET_MUSIC(client, music.spaceMusic, music.dangerMusic, music.battleMusic, music.overrideMusic,
		music.playOnce, music.crossFadeDuration);
	return 0;
}

int pub::Audio::CancelMusic(unsigned int client)
{
	pClient->Send_FLPACKET_SERVER_CANCEL_MUSIC(client);
	return 0;
}

int pub::Audio::PlaySoundEffect(unsigned int client, unsigned int sound)
{
	pClient->Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(client, sound);
	return 0;
}

void pub::DebugPrint(const char* text, int level)
{
	switch (level)
	{
	case 1:
		SERVER_WARNING("pub: %s", text);
		break;

	case 2:
		SERVER_ERROR("pub: %s", text);
		break;
	}
}

int pub::Save(unsigned int client, unsigned int slot)
{
	// Single player only; slot 1 is the auto save. (A client that is not
	// logged in is ignored; the original indexed the player table with it.)
	if (::SinglePlayer() && Players.is_valid(client))
	{
		if (slot == 1)
		{
			Players[client].save();
		}
		else
		{
			Players[client].save(slot);
		}
	}
	return 0;
}

int pub::GetNavMapScale(unsigned int system, float& scale)
{
	scale = 0.0f;
	const Universe::ISystem* info = Universe::get_system(system);
	if (info == nullptr)
	{
		return -1;
	}
	scale = info->get_nav_map_scale();
	return 0;
}
