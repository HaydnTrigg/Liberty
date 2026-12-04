#include <stdio.h>
#include <string.h>

#include <Common/INI_Reader.h>
#include <Server/pub.h>

#include "ContentClasses.h"
#include "PlayerClasses.h"

/*
 * Story.cpp
 *
 * The single player story. StoryLauncher creates it for the player; it
 * starts the story missions as controllers of their own and hears from them
 * through MissionOwner::mission_event: a mission that sets a story state
 * (MISSION_EVENT_STATE) or ends (MISSION_EVENT_END). Between two missions the player has to gain
 * worth: the next mission starts once he has it and has no other mission
 * (checked when his money changes and when his mission ends). The story is
 * saved as [StoryInfo]; loading it restarts the mission that was running.
 */

namespace
{
	// The values of [StoryInfo].
	const char* const KEY_STORYINFO = "StoryInfo";
	const char* const KEY_SHIP_BOUGHT = "ship_bought";
	const char* const KEY_MISSION = "Mission";
	const char* const KEY_MISSIONNUM = "MissionNum";
	const char* const KEY_DELTA_WORTH = "delta_worth";
	const char* const KEY_DEBUG = "debug";

	// The mission name of "no mission".
	const char* const NO_MISSION = "No_Mission";

	// next_worth when no mission waits for the player's worth.
	const float NO_WORTH = -1.0f;

	// The reputation the player has with the bounty hunters' guild once he
	// has bought his first ship.
	const float BOUNTY_HUNTER_PENALTY = -0.2f;


	// The controller of the running story mission.
	unsigned int s_mission = 0;

	// The worth the player has to gain after the mission that ends in
	// 'state' before the next one starts.
	float GetWorthDelta(int state)
	{
		switch (state)
		{
		case 5:
			return 3500.0f;
		case 9:
			return 5200.0f;
		case 12:
			return 7000.0f;
		case 15:
			return 10000.0f;
		case 18:
			return 16000.0f;
		case 24:
			return 36000.0f;
		case 27:
			return 30000.0f;
		default:
			return 0.0f;
		}
	}

	// Creates the story mission of a name for the player.
	unsigned int CreateMission(const char* name, MissionCreateParms& parms, pub::Controller::PRIORITY priority)
	{
		return pub::Controller::Create("Content.dll", name, &parms, priority);
	}
}

const char Story::NAME[] = "Story";

Story::Story(const unsigned int& id, const pub::Controller::CreateParms* parms) : id(id)
{
	client = static_cast<const MissionCreateParms*>(parms)->client;
	set_state(0, false);
	next_worth = NO_WORTH;
	ship_bought = false;
	strncpy(mission, NO_MISSION, sizeof(mission));
	pub::Player::SetMoneyNeededToNextRank(client, 0);
	pub::Controller::SetHeartbeatInterval(this->id, 5.0f);
}

Story::~Story()
{
}

// The player has the worth the next mission waits for and no mission: it
// starts.
void Story::check_next_mission()
{
	MPlayer* player = FindPlayer(client);
	if (!player || player->get_worth() < next_worth || !IsNullID(player->get_mission()))
	{
		return;
	}

	switch (state)
	{
	case 5:
		start_mission(7, "Mission_02");
		break;
	case 9:
		start_mission(10, "Mission_03");
		break;
	case 12:
		start_mission(13, "Mission_04");
		break;
	case 15:
		start_mission(16, "Mission_05");
		break;
	case 18:
		start_mission(19, "Mission_06");
		break;
	case 21:
		start_mission(22, "Mission_07");
		break;
	case 24:
		start_mission(25, "Mission_08");
		break;
	case 27:
		start_mission(28, "Mission_09");
		break;
	case 30:
		start_mission(31, "Mission_10");
		break;
	case 33:
		start_mission(34, "Mission_11");
		break;
	case 36:
		start_mission(37, "Mission_12");
		break;
	case 39:
		start_mission(40, "Mission_13");
		break;
	}
}

void Story::handle_message(int message, const void* data)
{
	switch (message)
	{
	case CONTROLLER_MSG_PLAYER_CHANGED:
		if (next_worth != NO_WORTH && state != STORY_STATE_END && client == *static_cast<const unsigned int*>(data))
		{
			check_next_mission();
		}
		break;

	case CONTROLLER_MSG_WRITE_SAVE:
	{
		const ContentSaveData* save_data = static_cast<const ContentSaveData*>(data);
		if (save_data->client == client)
		{
			save(save_data->file);
		}
		break;
	}

	case CONTROLLER_MSG_CHARACTER_LOADED:
	{
		const ContentLoadData* load_data = static_cast<const ContentLoadData*>(data);
		if (load_data->client == client)
		{
			load(*load_data->ini);
		}
		break;
	}

	case CONTROLLER_MSG_SHIP_CHANGED:
		// The player's first ship of his own.
		if (FindPlayer(client) && state >= 15 && state < 23 && client == *static_cast<const unsigned int*>(data)
			&& !ship_bought)
		{
			set_ship_bought();
		}
		break;

	case CONTENT_MSG_MISSION_STARTED:
	{
		// A player's mission changed (MPlayer::set_mission): his mission
		// ended.
		const ControllerArgs* args = static_cast<const ControllerArgs*>(data);
		if (next_worth != NO_WORTH && state != STORY_STATE_END && args->client == client && IsNullID(args->id))
		{
			check_next_mission();
		}
		break;
	}
	}
}

void Story::mission_event(int event, int state, unsigned int mission)
{
	switch (event)
	{
	case MISSION_EVENT_STATE:
		set_state(state, true);
		if (state == 23)
		{
			set_ship_bought();
		}
		break;

	case MISSION_EVENT_END:
		switch (state)
		{
		case 2:
		{
			// Mission_01a has ended: Mission_01b starts at once.
			pub::Controller::Destroy(mission);
			set_state(3, true);
			set_state(4, true);
			strcpy(this->mission, "Mission_01b");

			MissionCreateParms parms;
			parms.owner = this;
			parms.client = client;
			s_mission = CreateMission(this->mission, parms, pub::Controller::PRIORITY_ABOVE_NORMAL);
			SendContentMessage(s_mission, CONTENT_MSG_MISSION_START, nullptr);
			break;
		}
		case 4:
			end_mission(mission, 5);
			break;
		case 8:
			end_mission(mission, 9);
			break;
		case 11:
			end_mission(mission, 12);
			break;
		case 14:
			end_mission(mission, 15);
			break;
		case 17:
			end_mission(mission, 18);
			break;
		case 20:
			end_mission(mission, 21);
			start_mission(22, "Mission_07");
			break;
		case 23:
			end_mission(mission, 24);
			break;
		case 26:
			end_mission(mission, 27);
			break;
		case 29:
			end_mission(mission, 30);
			start_mission(31, "Mission_10");
			break;
		case 32:
			end_mission(mission, 33);
			start_mission(34, "Mission_11");
			break;
		case 35:
			end_mission(mission, 36);
			start_mission(37, "Mission_12");
			break;
		case 38:
			end_mission(mission, 39);
			start_mission(40, "Mission_13");
			break;
		case 41:
			end_mission(mission, STORY_STATE_END);
			break;
		}
		break;
	}
}

void Story::save(FILE* file)
{
	fprintf(file, "[%s]\n", KEY_STORYINFO);
	fprintf(file, "%s = %s\n", KEY_SHIP_BOUGHT, ship_bought ? "true" : "false");

	if (state != 0 || _stricmp(mission, NO_MISSION) != 0)
	{
		fprintf(file, "%s = %s\n", KEY_MISSION, mission);
		fprintf(file, "%s = %d\n", KEY_MISSIONNUM, state);
		fprintf(file, "%s = %f\n", KEY_DELTA_WORTH, next_worth);
	}

	fprintf(file, "%s = %d\n", KEY_DEBUG, g_story_debug ? 1 : 0);
}

// [StoryInfo] of the save game; the mission that was running is created
// again and gets the load message.
void Story::load(INI_Reader& ini)
{
	INI_Reader::State position;
	ini.get_state(position);
	ini.reset();

	set_state(0, false);

	while (ini.read_header())
	{
		if (!ini.is_header(KEY_STORYINFO))
		{
			continue;
		}

		while (ini.read_value())
		{
			if (ini.is_value(KEY_MISSION))
			{
				strncpy_s(mission, ini.get_value_string(0), _TRUNCATE);
				if (_stricmp(mission, NO_MISSION) != 0)
				{
					GenericMissionCreateParms parms;
					if (_stricmp(mission, GenericMission::NAME) == 0)
					{
						strncpy_s(parms.file, ini.get_value_string(1), _TRUNCATE);
					}
					parms.owner = this;
					parms.client = client;
					s_mission = CreateMission(mission, parms, pub::Controller::PRIORITY_NORMAL);
				}
			}
			else if (ini.is_value(KEY_MISSIONNUM))
			{
				set_state(ini.get_value_int(0), false);

				if (!IsNullID(s_mission))
				{
					ContentLoadData message;
					message.client = client;
					message.ini = &ini;
					pub::Controller::_SendMessage(s_mission, CONTROLLER_MSG_CHARACTER_LOADED, &message);
					SendContentMessage(s_mission, CONTENT_MSG_MISSION_START, nullptr);
				}
			}
			else if (ini.is_value(KEY_DELTA_WORTH))
			{
				next_worth = ini.get_value_float(0);
				pub::Player::SetMoneyNeededToNextRank(client, static_cast<int>(next_worth));
			}
			else if (ini.is_value(KEY_SHIP_BOUGHT))
			{
				ship_bought = ini.get_value_bool(0);
			}
			else if (ini.is_value(KEY_DEBUG))
			{
				g_story_debug = ini.get_value_bool(0);
			}
		}
	}

	ini.set_state(position);
}

// The story mission of the name starts in the story state.
void Story::start_mission(int state, const char* name)
{
	strncpy(mission, name, sizeof(mission));
	next_worth = NO_WORTH;
	pub::Player::SetMoneyNeededToNextRank(client, 0);
	set_state(state, true);

	MissionCreateParms parms;
	parms.owner = this;
	parms.client = client;
	s_mission = CreateMission(mission, parms, pub::Controller::PRIORITY_ABOVE_NORMAL);
	SendContentMessage(s_mission, CONTENT_MSG_MISSION_START, nullptr);
}

// The mission has ended in the story state: the worth the next one waits
// for, or the player's rank once the story is complete.
void Story::end_mission(unsigned int mission, int state)
{
	strcpy(this->mission, NO_MISSION);
	pub::Controller::Destroy(mission);
	set_state(state, true);

	MPlayer* player = FindPlayer(client);
	if (!player)
	{
		return;
	}

	if (state != STORY_STATE_END)
	{
		next_worth = player->get_worth() + GetWorthDelta(state);
		pub::Player::SetMoneyNeededToNextRank(client, static_cast<int>(next_worth));
	}
	else
	{
		player->update_rank();
	}
}

void Story::set_state(int state, bool advance)
{
	this->state = state;

	MPlayer* player = FindPlayer(client);
	if (player)
	{
		player->set_mission_state(state, advance);
	}
}

// The player bought his first ship: the bounty hunters' guild likes him
// less.
void Story::set_ship_bought()
{
	ship_bought = true;

	int rep = -1;
	pub::Player::GetRep(client, rep);
	unsigned int group = static_cast<unsigned int>(-1);
	pub::Reputation::GetReputationGroup(group, "gd_bh_grp");
	pub::Reputation::SetReputation(rep, group, BOUNTY_HUNTER_PENALTY);
}
