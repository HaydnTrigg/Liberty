#include <windows.h>

#include <map>

#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <Server/pub.h>

#include "ContentClasses.h"

/*
 * StoryLauncher.cpp
 *
 * The content object that starts the single player story: it loads the
 * story's NPCs (missions\specific_npc.ini) into the NPC map and creates the
 * Story controller for a player who logs in.
 */

const char StoryLauncher::NAME[] = "StoryLauncher";

StoryLauncher::StoryLauncher(const unsigned int& id, const pub::Controller::CreateParms* parms) : id(id)
{
	pub::Controller::SetHeartbeatInterval(this->id, -1.0f);

	INI_Reader ini;
	OpenDataIni("missions\\specific_npc.ini", ini);
	while (ini.read_header())
	{
		if (ini.is_header("NPC"))
		{
			NpcCharacter npc;
			ID_String nickname;
			ReadNpcCharacter(nickname, npc, ini);
			g_npc_characters.insert(std::map<unsigned int, NpcCharacter>::value_type(nickname.id, npc));
		}
	}
}

StoryLauncher::~StoryLauncher()
{
	g_npc_characters.clear();
}

void StoryLauncher::handle_message(int message, const void* data)
{
	if (message == CONTROLLER_MSG_LOGIN)
	{
		// The story reads the player only.
		MissionCreateParms parms;
		parms.client = *static_cast<const unsigned int*>(data);
		parms.owner = nullptr;

		char path[MAX_PATH];
		GetModuleFileNameA(g_content_module, path, MAX_PATH);
		pub::Controller::Create(path, Story::NAME, &parms, pub::Controller::PRIORITY_NORMAL);
	}
}
