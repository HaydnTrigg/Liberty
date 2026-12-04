#include <stdio.h>

#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <Common/TString.h>
#include <Server/pub.h>

#include "ContentClasses.h"
#include "PlayerClasses.h"

/*
 * M01b.cpp
 *
 * Mission_01b. It starts when the player first docks after Mission_01a: it
 * becomes the player's mission, the story moves on, the attitude clamp goes
 * on and the Li01_02 scene plays. A loaded game ([Mission01bSave]) starts it
 * again the same way, without the scene.
 */

const char Mission01b::NAME[] = "Mission_01b";

Mission01b::Mission01b(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	state_num = 4;
	new_state_num = 4;
	started = false;
	unknown2B4 = 4;
	story_state = 4;
	unknown2C0 = 22000;
	save_strid = 32100;

	INI_Reader ini;
	OpenDataIni("Missions\\M01b\\m01b.ini", ini);
	read_ini(ini);
	ini.close();
}

void Mission01b::on_message(int message, const void* data)
{
	switch (message)
	{
	case CONTROLLER_MSG_BASE_ENTER:
	{
		MissionBase::on_message(message, data);

		const ControllerArgs* args = static_cast<const ControllerArgs*>(data);
		if (owner_player->client == args->client && !started)
		{
			ID_String npc;
			owner_player->start_mission(id, 0, &npc, false, 0);
			story->mission_event(MISSION_EVENT_STATE, story_state, id);
			g_att_clamp = true;
			started = true;

			MissionRtc rtc;
			rtc.file = "missions\\m01a\\M001a_s006x_Li01_02_nrml.ini";
			start_rtc(rtc);
			rtcs.push_back(rtc);
		}
		break;
	}

	case CONTROLLER_MSG_WRITE_SAVE:
	{
		const ContentSaveData* save = static_cast<const ContentSaveData*>(data);
		if (save->client == owner_player->client && pub::SinglePlayer())
		{
			MissionBase::on_message(message, data);
			fprintf(save->file, "\n[Mission01bSave]\n");
			fprintf(save->file, "MissionStateNum = %d\n\n", state_num);
		}
		break;
	}

	case CONTROLLER_MSG_CHARACTER_LOADED:
	{
		const ContentLoadData* saved = static_cast<const ContentLoadData*>(data);
		if (saved->client == owner_player->client)
		{
			MissionBase::on_message(message, data);

			INI_Reader& ini = *saved->ini;
			INI_Reader::State state;
			ini.get_state(state);
			ini.reset();
			load(ini);
			ini.set_state(state);
			started = true;
		}
		break;
	}

	default:
		MissionBase::on_message(message, data);
		break;
	}
}

// The mission was running: it is the player's mission again, the story
// state, the attitude clamp and the end of the success scene, then the
// saved mission state.
void Mission01b::load(INI_Reader& ini)
{
	started = true;

	ID_String npc;
	owner_player->start_mission(id, 0, &npc, false, 0);
	story->mission_event(MISSION_EVENT_STATE, story_state, id);
	g_att_clamp = true;

	end_rtc("missions\\m01a\\rtc_success.ini");

	while (ini.read_header())
	{
		if (!ini.is_header("Mission01bSave"))
		{
			continue;
		}
		while (ini.read_value())
		{
			if (ini.is_value("MissionStateNum"))
			{
				new_state_num = ini.get_value_int(0);
			}
		}
	}
}
