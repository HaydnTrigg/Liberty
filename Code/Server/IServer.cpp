#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#include <bitset>

#include <windows.h>
#include <mmsystem.h>

#include <DALib/DALib.h>
#include <ReadFile/FileSys.h>

#include <Common/CHARACTER_ID.h>
#include <Common/DataConfig.h>
#include <Common/INI_Reader.h>
#include <Common/ISave.h>
#include <Common/Reputation.h>
#include <Common/Timing.h>
#include <Common/Universe.h>

#include "ServerInternal.h"
#include "Space/SpaceMessages.h"			// SystemEnterMessage

/*
 * IServer.cpp
 *
 * The server object and the IServerImpl functions that are neither space
 * (Space/IServerS.cpp) nor base (gf/IServerGF.cpp) business: start-up and
 * shutdown, the frame, login and the characters, the messages to the
 * controllers. Also the game clock (the time the game started at - the
 * "Time" of a save game - and the time elapsed since), the server's
 * counters and the reputation ids.
 */

IServerImpl Server;

IClient* pClient = nullptr;
IChatClient* pChatClient = nullptr;
ServerStats serverStats;
char initialWorld[MAX_PATH];

namespace
{
	// The section of the startup ini with the initial world, and the name the
	// server's id is made of: Liberty.ini's "[Liberty]" (the original's
	// "Freelancer").
	const char GAME_NAME[] = "Liberty";

	// The game clock.
	Timing::Delta gameClock;
	double startTime = 0.0;
	double elapsedTime = 0.0;

	// The reputation ids in use, and the last one handed out.
	const unsigned int REPUTATION_ID_COUNT = 4096;
	std::bitset<REPUTATION_ID_COUNT> reputationIDs;
	unsigned int lastReputationID = 0;

	// Finds the initial world in the startup ini.
	void ReadInitialWorld(const char* ini_file)
	{
		INI_Reader ini;
		if (!ini.open(ini_file, false))
		{
			return;
		}

		bool found = false;
		while (!found && ini.read_header())
		{
			if (!ini.is_header(GAME_NAME))
			{
				continue;
			}
			while (!found && ini.read_value())
			{
				if (ini.is_value("initial_world"))
				{
					CopyTruncated(initialWorld, sizeof(initialWorld), ini.get_value_string());
					found = true;
				}
			}
		}
	}

	// The game time and the feelings of the initial world (multiplayer).
	void LoadInitialWorld()
	{
		// (The data directory and the path are separate buffers; the original
		// built the path into its own source.)
		char directory[MAX_PATH];
		char path[MAX_PATH];
		DALib::Data->GetFileName(directory, MAX_PATH);
		_makepath(path, nullptr, directory, initialWorld, nullptr);

		INI_Reader ini;
		ini.open(path, false);
		LoadGameTime(ini);
	}

}

double GetGameTime()
{
	return startTime + elapsedTime;
}

void SaveGameTime(ISave* save)
{
	save->write_header("Time");
	save->write_float("seconds", static_cast<float>(GetGameTime()));
	Reputation::Save(save);
	SendControllerMessage(CONTROLLER_MSG_SAVE_GAME, save->get_handle());
}

void LoadGameTime(INI_Reader& ini)
{
	// The time of the save game, from wherever the reader is.
	INI_Reader::State state;
	ini.get_state(state);
	double seconds = 0.0;
	while (ini.read_header())
	{
		if (ini.is_header("Time"))
		{
			ini.read_value();
			seconds = ini.get_value_float(0);
			break;
		}
	}
	ini.set_state(state);

	startTime = seconds;
	gameClock.start();

	Reputation::FreeFeelings();
	Reputation::LoadFeelings(ini);

	SendControllerMessage(CONTROLLER_MSG_LOAD_GAME, &ini);
}

void AllocReputationID(int& id)
{
	// The first free id after the last one handed out, round the end.
	unsigned int i = lastReputationID + 1;
	if (i >= REPUTATION_ID_COUNT)
	{
		i = 0;
	}

	// (The search ends where it began; the original searched for ever when
	// all ids were taken and the last one was 0.)
	bool searching = true;
	while (reputationIDs.test(i))
	{
		if (!searching)
		{
			break;
		}
		if (++i >= REPUTATION_ID_COUNT)
		{
			i = 0;
		}
		if (i == lastReputationID)
		{
			searching = false;
		}
	}

	if (!searching)
	{
		id = -1;
		return;
	}
	reputationIDs.set(i);
	lastReputationID = i;
	id = static_cast<int>(i);
}

void FreeReputationID(const int& id)
{
	// (An id out of range is ignored; std::bitset::reset would throw.)
	if (id >= 0 && static_cast<unsigned int>(id) < REPUTATION_ID_COUNT)
	{
		reputationIDs.reset(static_cast<unsigned int>(id));
	}
}

extern "C" IServer* GetServerInterface()
{
	return &Server;
}

extern "C" IChatServer* GetChatServerInterface()
{
	return &Server;
}

bool IServerImpl::Startup(const SStartupInfo& info)
{
	startTime = 0.0;
	gameClock.start();
	srand(timeGetTime());

	RefreshLoadingProgress();
	if (CreateID(GAME_NAME) == 0)
	{
		return false;
	}
	Players.init(info.maxPlayers, info.allowNewPlayers, info.multipleCharacters);

	RefreshLoadingProgress();
	LoadClient(info.clientDll);
	pClient = GetClient();
	pChatClient = GetChatClient();
	if (pClient == nullptr)
	{
		// (Fails; the original called through the missing interface.)
		SERVER_ERROR("cannot load the client interface '%s'\n", info.clientDll);
		return false;
	}

	RefreshLoadingProgress();
	memset(&serverStats, 0, sizeof(serverStats));

	const bool result = DataConfig::startup(info.iniPath, nullptr, nullptr) == 0;
	if (result)
	{
		ReadInitialWorld(info.iniPath);
		LoadControllers(info.iniPath);

		RefreshLoadingProgress();
		if (!SinglePlayer())
		{
			LoadInitialWorld();
		}

		RefreshLoadingProgress();
		StartupBases(info.maxPlayers);

		RefreshLoadingProgress();
		StartupSpace(info.maxPlayers, info.allowPvp);

		RefreshLoadingProgress();
	}

	pClient->Startup(info.maxPlayers, info.port);

	RefreshLoadingProgress();
	return result;
}

void IServerImpl::Shutdown()
{
	Players.logout_all();

	ShutdownSpace();
	CObject::ReleaseAll();
	ShutdownBases();
	ShutdownControllers();
	DataConfig::shutdown();

	if (pClient != nullptr)
	{
		pClient->Shutdown();
		FreeClient(pClient);
		pClient = nullptr;
	}

	Players.free();
}

int IServerImpl::Update()
{
	pClient->DispatchMsgs();
	return 1;
}

void IServerImpl::ElapseTime(float seconds)
{
	double delta = gameClock.read_dt();
	if (delta < 0.0)
	{
		delta = 0.0;
	}
	elapsedTime += delta;

	UpdateSpace(seconds);
	UpdateBases(seconds);
	UpdateControllers(seconds);
	UpdateTimers(seconds);
}

void IServerImpl::SetActiveConnection(EFLConnection)
{
}

bool IServerImpl::SwapConnections(EFLConnection, EFLConnection)
{
	return true;
}

void IServerImpl::Connect(const char*, unsigned short*)
{
}

void IServerImpl::PushToServer(CDAPacket*)
{
}

void IServerImpl::DisConnect(unsigned int client, EFLConnection)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	// Out of the room and the base it is in.
	if ((Players[client].location & 0x3FFFFFFF) != 0)
	{
		Server.LocationInfoRequest(Players[client].location, client, false);
		Server.LocationExit(Players[client].location, client);
	}
	if ((Players[client].base & 0x3FFFFFFF) != 0)
	{
		Server.BaseInfoRequest(Players[client].base, client, false);
		Server.BaseExit(Players[client].base, client);
	}

	Players.logout(client);
}

void IServerImpl::OnConnect(unsigned int client)
{
	pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE(client, Players.GetMOTD());
}

void IServerImpl::Login(const SLoginInfo& info, unsigned int client)
{
	// A client logs in once (single player: whenever it likes).
	if (!SinglePlayer() && Players[client].client != 0)
	{
		return;
	}

	FLPACKET_LOGINRESPONSE response;
	response.unknown00 = Players.login(info, client);
	if (response.unknown00 == 3)
	{
		SendControllerMessage(CONTROLLER_MSG_LOGIN, &client);
	}

	pClient->Send_FLPACKET_SERVER_LOGINRESPONSE(client, response);

	if (response.unknown00 == 3)
	{
		serverStats.logins++;
	}
	else
	{
		serverStats.failedLogins++;
	}
}

void IServerImpl::CharacterInfoReq(unsigned int client, bool none)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	FLPACKET_CHARACTERINFO info;
	if (!none)
	{
		Players[client].get_character_list(info);
	}
	pClient->Send_FLPACKET_SERVER_CHARACTERINFO(client, info);
}

void IServerImpl::NewCharacterInfoReq(unsigned int)
{
}

void IServerImpl::CharacterSkipAutosave(unsigned int client)
{
	if (Players.is_valid(client))
	{
		Players[client].set_skip_autosave();
	}
}

unsigned int IServerImpl::GetServerID()
{
	return Players.GetServerID();
}

const char* IServerImpl::GetServerSig()
{
	return Players.GetServerSig();
}

void IServerImpl::CharacterSelect(const CHARACTER_ID& id, unsigned int client)
{
	if (!Players.is_valid(client))
	{
		return;
	}
	if (!Players[client].select_character(id, client))
	{
		// Refused: the client goes back to its character list.
		FLPACKET_CHARSELECTVERIFIED refused = {};
		pClient->Send_FLPACKET_SERVER_CHARSELECTVERIFIED(client, refused);
		return;
	}

	// Every player gets the reputation of the character.
	FLPACKET_SETREPUTATION info;
	info.vibe = Players[client].get_reputation();
	info.relations = new FLPACKET_REPRELATION[Reputation::group_count()];

	const unsigned short* name = nullptr;
	Reputation::Vibe::Get(info.vibe, info.affiliation, info.rank, info.relationCount,
		reinterpret_cast<Reputation::Relation*>(info.relations), info.firstName, info.secondName, name);
	if (name == nullptr)
	{
		info.name[0] = 0;
	}
	else
	{
		wcscpy(reinterpret_cast<wchar_t*>(info.name), reinterpret_cast<const wchar_t*>(name));
	}

	for (PlayerData* player = Players.traverse_active(nullptr); player != nullptr; player = Players.traverse_active(player))
	{
		pClient->Send_FLPACKET_SERVER_SETREPUTATION(player->get_client_id(), info);
	}

	// The controllers get the message a system entry sends, without a gate.
	SystemEnterMessage selected;
	selected.system = Players[client].system;
	selected.client = client;
	SendControllerMessage(CONTROLLER_MSG_CHARACTER_SELECTED, &selected);

	FLPACKET_CHARSELECTVERIFIED verified;
	verified.unknown00 = info.vibe;
	verified.unknown08 = GetGameTime();
	verified.accepted = true;
	pClient->Send_FLPACKET_SERVER_CHARSELECTVERIFIED(client, verified);

	unsigned int affiliation = static_cast<unsigned int>(-1);
	const int vibe = Players[client].get_reputation();
	Reputation::Vibe::GetAffiliation(vibe, affiliation, false);
	pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_2(client, Players[client].ship, affiliation);

	// (delete[] for the array; the original used delete.)
	delete[] info.relations;
}

void IServerImpl::CreateNewCharacter(const SCreateCharacterInfo& info, unsigned int client)
{
	// The list again, empty if the character could not be made.
	const bool created = Players.create_new_character(info, client);
	CharacterInfoReq(client, !created);
}

void IServerImpl::DestroyCharacter(const CHARACTER_ID& id, unsigned int client)
{
	if (Players.is_valid(client))
	{
		Players[client].destroy_character(id, client);
		CharacterInfoReq(client, false);
	}
}

void IServerImpl::GFObjSelect(unsigned int object, unsigned int client)
{
	if ((Players[client].base & 0x3FFFFFFF) == 0 || Universe::get_base(Players[client].base) == nullptr)
	{
		return;
	}

	ControllerArgs args;
	args.id = object;
	args.client = client;
	SendControllerMessage(CONTROLLER_MSG_GF_OBJ_SELECTED, &args);
}

void IServerImpl::MissionResponse(unsigned int arg1, unsigned long arg2, bool accept, unsigned int client)
{
	MissionResponseMessage args;
	args.id = arg1;
	args.type = arg2;
	args.accepted = accept;
	args.client = client;
	SendControllerMessage(CONTROLLER_MSG_MISSION_RESPONSE, &args);
}

void IServerImpl::InterfaceItemUsed(unsigned int arg1, unsigned int arg2)
{
	ControllerArgPair args;
	args.arg1 = arg1;
	args.arg2 = arg2;
	SendControllerMessage(CONTROLLER_MSG_INTERFACE_ITEM_USED, &args);
}

void IServerImpl::RTCDone(unsigned int arg1, unsigned int arg2)
{
	ControllerArgPair args;
	args.arg1 = arg1;
	args.arg2 = arg2;
	SendControllerMessage(CONTROLLER_MSG_RTC_DONE, &args);
}

void IServerImpl::AbortMission(unsigned int client, unsigned int arg2)
{
	ControllerArgPair args;
	args.arg1 = client;
	args.arg2 = arg2;
	SendControllerMessage(CONTROLLER_MSG_ABORT_MISSION, &args);

	serverStats.abortedMissions++;
}

void IServerImpl::SaveGame(const CHARACTER_ID& id, const unsigned short* description, unsigned int client)
{
	// Single player, and not in space.
	if (SinglePlayer() && Players.is_valid(client) && (Players[client].ship & 0x3FFFFFFF) == 0)
	{
		Players[client].save_game(id, description, 0);
	}
}

void IServerImpl::MissionSaveB(unsigned int client, unsigned long slot)
{
	if (SinglePlayer() && Players.is_valid(client))
	{
		Players[client].save(slot);
	}
}

void IServerImpl::ReqDifficultyScale(float scale, unsigned int client)
{
	if (SinglePlayer() && Players.is_valid(client))
	{
		Players[client].set_difficulty_scale(scale);
	}
}

void IServerImpl::GetServerStats(ServerStats& stats)
{
	stats = serverStats;

	unsigned int count = 0;
	for (PlayerData* player = Players.traverse_active(nullptr); player != nullptr; player = Players.traverse_active(player))
	{
		count++;
	}
	stats.unknown28 = 0;
	stats.unknown24 = 0;
	stats.unknown20 = 0;
	stats.players = count;
}
