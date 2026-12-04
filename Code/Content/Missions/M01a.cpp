#include <stdio.h>

#include <Common/INI_Reader.h>
#include <Server/pub.h>

#include "ContentClasses.h"
#include "PlayerClasses.h"

/*
 * M01a.cpp
 *
 * Mission_01a, the first story mission. Besides its script it remembers
 * whether the player has docked at Li01_01_Base ([Mission01aSave] holds the
 * mission state then) and runs with a heartbeat of 30 per second.
 */

const char Mission01a::NAME[] = "Mission_01a";

namespace
{
	// The base whose first visit the mission waits for.
	unsigned int li01_01_base;
}

Mission01a::Mission01a(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	unknown2B4 = 1;
	story_state = 2;
	unknown2C0 = 21800;
	save_strid = 32000;
	heartbeat = 1.0f / 30.0f;
	pub::Controller::SetHeartbeatInterval(this->id, heartbeat);
	new_state_num = 3;
	unknown43C = false;
	unknown43D = false;
	docked = false;
	unknown334 = -1;
	unknown3B8 = -1;

	INI_Reader ini;
	OpenDataIni("Missions\\M01a\\m01a.ini", ini);
	read_ini(ini);
	ini.close();

	pub::GetBaseID(li01_01_base, "Li01_01_Base");
}

void Mission01a::on_message(int message, const void* data)
{
	switch (message)
	{
	case CONTROLLER_MSG_BASE_ENTER:
	{
		MissionBase::on_message(message, data);

		const ControllerArgs* args = static_cast<const ControllerArgs*>(data);
		if (args->client == owner_player->client && args->id == li01_01_base && !docked)
		{
			docked = true;
			update_result();
		}
		break;
	}

	case CONTROLLER_MSG_WRITE_SAVE:
	{
		const ContentSaveData* save = static_cast<const ContentSaveData*>(data);
		if (save->client == owner_player->client && pub::SinglePlayer())
		{
			MissionBase::on_message(message, data);
			if (docked)
			{
				fprintf(save->file, "\n[Mission01aSave]\n");
				fprintf(save->file, "MissionStateNum = %d\n\n", state_num);
			}
		}
		break;
	}

	case CONTROLLER_MSG_CHARACTER_LOADED:
	{
		const ContentLoadData* load = static_cast<const ContentLoadData*>(data);
		if (load->client == owner_player->client)
		{
			MissionBase::on_message(message, data);

			INI_Reader& ini = *load->ini;
			INI_Reader::State state;
			ini.get_state(state);
			ini.reset();
			while (ini.read_header())
			{
				if (!ini.is_header("Mission01aSave"))
				{
					continue;
				}
				while (ini.read_value())
				{
					if (ini.is_value("MissionStateNum"))
					{
						const int value = ini.get_value_int(0);
						state_num = value;
						new_state_num = value;
						if (value != 3)
						{
							update_objectives();
						}
					}
				}
			}
			ini.set_state(state);
		}
		break;
	}

	default:
		MissionBase::on_message(message, data);
		break;
	}
}
