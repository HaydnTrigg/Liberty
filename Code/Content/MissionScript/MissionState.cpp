#include <stdio.h>
#include <string.h>

#include <list>
#include <map>

#include <Common/FmtStr.h>
#include <Common/INI_Reader.h>
#include <Server/pub.h>

#include "ContentInternal.h"
#include "GcsClasses.h"
#include "MissionScript/MissionScript.h"

/*
 * MissionState.cpp
 *
 * What a story mission reads from its INI besides Mission's sections (the
 * [Trigger]s, the [NPC]s, the costumes of the players' [Dialog] lines) and
 * its part of the save game: [MissionState] (the switches of the mission,
 * its texts, its nav path, rtcs, ambient scripts and excused objects) and a
 * [TriggerSave] per active trigger (the state of its condition).
 */

void MissionBase::read_ini(INI_Reader& ini)
{
	Mission::read_ini(ini);
	ini.reset();

	while (ini.read_header())
	{
		if (ini.is_header("Trigger"))
		{
			ID_String nickname;

			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					nickname.id = CreateID(ini.get_value_string());
					if (triggers.find(nickname.id) == triggers.end())
					{
						MissionTrigger trigger(this, nickname);

						trigger.read(ini);
						triggers.insert(std::map<unsigned int, MissionTrigger>::value_type(nickname.id, trigger));
						if (trigger.state == MissionTrigger::ACTIVE)
						{
							start_triggers.insert(std::map<unsigned int, unsigned int>::value_type(nickname.id, nickname.id));
						}
					}
				}
				else if (ini.is_value("State"))
				{
					parse_state(ini.get_value_string(0));
				}
			}
		}
		else if (ini.is_header("NPC"))
		{
			SpaceNpc npc;
			ID_String nickname;

			ReadSpaceNpc(nickname, npc, ini);
			npcs.insert(std::map<unsigned int, SpaceNpc>::value_type(nickname.id, npc));
		}
		else if (ini.is_header("Dialog") && ini.read_value())
		{
			// The costumes of the lines the player says are hinted to his
			// client when he launches.
			do
			{
				if (ini.is_value("line") && !_stricmp(ini.get_value_string(1), PLAYER_NICKNAME))
				{
					TString<48> speaker(ini.get_value_string(0));
					const Costume* costume = find_costume(speaker);

					if (costume)
					{
						player_costumes.insert(*costume);
					}
				}
			}
			while (ini.read_value());
		}
	}
}

void MissionBase::save(FILE* file)
{
	fprintf(file, "mission_accepted = %d\n", owner_player->get_mission() == id);
	fprintf(file, g_att_clamp ? "att_clamp = true\n" : "att_clamp = false\n");
	fprintf(file, GetTradelaneAttacks() ? "tradelane_attacks = true\n" : "tradelane_attacks = false\n");
	fprintf(file, g_scan_clamp ? "scan_clamp = true\n" : "scan_clamp = false\n");
	fprintf(file, IsGcsDisabled() ? "gcs_clamp = true\n" : "gcs_clamp = false\n");
	// As shipped: "false" is followed by a blank.
	fprintf(file, GetHostileClamp() ? "hostile_clamp = true\n" : "hostile_clamp = false \n");
	fprintf(file, GetRandomPop() ? "random_pop = true\n" : "random_pop = false\n");
	fprintf(file, "msn_offer = %d\n", mission_offer.strid);
	fprintf(file, "msn_title = %d\n", mission_title.strid);

	if (nav_path.active)
	{
		nav_path.save(file);
	}

	if (!at_save_point)
	{
		for (const MissionRtc& rtc : rtcs)
		{
			if (!rtc.played)
			{
				fprintf(file, "rtc = %s, %s\n", static_cast<const char*>(rtc.file), rtc.repeatable ? "true" : "false");
			}
		}

		for (const MissionAmbiScene& script : ambi_scenes)
		{
			fprintf(file, "ambi_scene = %s, %u, %u\n", static_cast<const char*>(script.script), script.room,
				script.base);
		}

		for (const TString<48>& name : friendly_fire_excused)
		{
			fprintf(file, "friendly_fire_excused = %s\n", static_cast<const char*>(name));
		}

		fprintf(file, "story_cue = %d\n", story_cue);

		for (std::map<unsigned int, MissionTrigger>::iterator trigger : active_triggers)
		{
			fprintf(file, "\n[TriggerSave]\n");
			fprintf(file, "trigger = %u\n", trigger->first);
			trigger->second.save(file);
		}
	}
	else
	{
		fprintf(file, "\n[TriggerSave]\n");
		fprintf(file, "trigger = %u\n", save_trigger.id);
	}
}

// The text of "msn_offer" / "msn_title", made again from its id.
static void SetMadLib(FmtStr& text, INI_Reader& ini)
{
	text.destroy();
	memset(static_cast<void*>(&text), 0, sizeof(text));
	text.begin_mad_lib(ini.get_value_int(0));
	text.end_mad_lib();
}

void MissionBase::load(INI_Reader& ini)
{
	bool triggers_read = false;
	bool rtcs_read = false;
	bool objectives_read = false;
	bool state_read = false;

	while (ini.read_header())
	{
		if (ini.is_header("MissionState"))
		{
			state_loaded = true;
			state_read = true;
			while (ini.read_value())
			{
				if (ini.is_value("rtc"))
				{
					if (!rtcs_read)
					{
						end_rtcs();
					}

					MissionRtc rtc;

					rtc.file = ini.get_value_string(0);
					rtc.repeatable = ini.get_value_bool(1);
					rtcs.push_back(rtc);
					rtcs_read = true;
				}
				else if (ini.is_value("ambi_scene"))
				{
					// The script is created when the player enters its base.
					MissionAmbiScene script;

					script.script = ini.get_value_string(0);
					script.room = ini.get_value_int(1);
					script.base = ini.get_value_int(2);
					ambi_scenes.push_back(script);
				}
				else if (ini.is_value("friendly_fire_excused"))
				{
					friendly_fire_excused.push_back(TString<48>(ini.get_value_string(0)));
				}
				else if (ini.is_value("mission_accepted"))
				{
					if (ini.get_value_bool(0) == true && FindPlayer(owner_client))
					{
						ID_String npc;

						owner_player->start_mission(id, 0, &npc, false, 0);
						if (story)
						{
							story->mission_event(MISSION_EVENT_STATE, story_state, id);
						}
					}
				}
				else if (ini.is_value("att_clamp"))
				{
					g_att_clamp = ini.get_value_bool(0);
				}
				else if (ini.is_value("tradelane_attacks"))
				{
					SetTradelaneAttacks(ini.get_value_bool(0));
				}
				else if (ini.is_value("scan_clamp"))
				{
					g_scan_clamp = ini.get_value_bool(0);
				}
				else if (ini.is_value("gcs_clamp"))
				{
					SetGcsDisabled(ini.get_value_bool(0));
				}
				else if (ini.is_value("random_pop"))
				{
					SetRandomPop(ini.get_value_bool(0));
				}
				else if (ini.is_value("hostile_clamp"))
				{
					SetHostileClamp(ini.get_value_bool(0));
				}
				else if (ini.is_value("msn_offer"))
				{
					if (ini.get_value_int(0))
					{
						SetMadLib(mission_offer, ini);
					}
				}
				else if (ini.is_value("msn_title"))
				{
					if (ini.get_value_int(0))
					{
						SetMadLib(mission_title, ini);
					}
				}
				else if (ini.is_value("nnpath"))
				{
					hide_objectives();
					nav_path.load_path(ini, this);
				}
			}
		}
		else if (ini.is_header("TriggerSave"))
		{
			// The first [TriggerSave] replaces the active triggers: those of
			// the save game are activated when the story starts the mission.
			while (ini.read_value())
			{
				if (!ini.is_value("trigger"))
				{
					continue;
				}

				if (!triggers_read)
				{
					active_triggers.clear();
					start_triggers.clear();
					pending_triggers.clear();
				}

				const unsigned int trigger_id = ini.get_value_int(0);

				start_triggers.insert(std::map<unsigned int, unsigned int>::value_type(trigger_id, trigger_id));

				std::map<unsigned int, MissionTrigger>::iterator trigger = triggers.find(trigger_id);
				if (trigger != triggers.end())
				{
					trigger->second.condition->load(ini);
				}
				triggers_read = true;
			}
		}
		else if (ini.is_header("NNObjective") && state_read)
		{
			if (!objectives_read)
			{
				clear_objectives();
				objectives_read = true;
			}
			ReadObjective(ini, this, first_player()->objectives);
		}
		else if (ini.is_header("BStoryMissionDone"))
		{
			return;
		}
	}
}
