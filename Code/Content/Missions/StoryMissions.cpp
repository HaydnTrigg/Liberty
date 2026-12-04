#include <Common/FmtStr.h>
#include <Common/INI_Reader.h>
#include <Server/pub.h>

#include "ContentClasses.h"

/*
 * StoryMissions.cpp
 *
 * Mission_02 .. Mission_13: the story missions that are their script and
 * nothing else. Each has its story states and texts and reads its INI;
 * Mission_13, the last one, also tells the player the story is complete.
 */

namespace
{
	// The numbers each story mission starts with (MissionBase::unknown2B4,
	// the story state it sets: story_state, unknown2C0, the text of the
	// save game made when the mission is accepted: save_strid) and its
	// script.
	struct StoryMissionInfo
	{
		int unknown2B4;
		int state;
		int unknown2C0;
		int text;
		const char* file;
	};

	void StartStoryMission(MissionBase& mission, const StoryMissionInfo& info)
	{
		mission.unknown2B4 = info.unknown2B4;
		mission.story_state = info.state;
		mission.unknown2C0 = info.unknown2C0;
		mission.save_strid = info.text;

		INI_Reader ini;
		OpenDataIni(info.file, ini);
		mission.read_ini(ini);
		ini.close();
	}

	// The text Mission_13 shows when it succeeds.
	const unsigned int IDS_STORY_COMPLETE = 24490;
}

const char Mission02::NAME[] = "Mission_02";
const char Mission03::NAME[] = "Mission_03";
const char Mission04::NAME[] = "Mission_04";
const char Mission05::NAME[] = "Mission_05";
const char Mission06::NAME[] = "Mission_06";
const char Mission07::NAME[] = "Mission_07";
const char Mission08::NAME[] = "Mission_08";
const char Mission09::NAME[] = "Mission_09";
const char Mission10::NAME[] = "Mission_10";
const char Mission11::NAME[] = "Mission_11";
const char Mission12::NAME[] = "Mission_12";
const char Mission13::NAME[] = "Mission_13";

Mission02::Mission02(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 7, 8, 22200, 32200, "Missions\\M02\\m02.ini" });
}

Mission03::Mission03(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 10, 11, 22400, 32300, "Missions\\M03\\m03.ini" });
}

Mission04::Mission04(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 13, 14, 22600, 32400, "Missions\\M04\\m04.ini" });
}

Mission05::Mission05(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 16, 17, 22800, 32500, "Missions\\M05\\m05.ini" });
}

Mission06::Mission06(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 19, 20, 23000, 32600, "Missions\\M06\\m06.ini" });
}

Mission07::Mission07(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 22, 23, 23200, 32700, "Missions\\M07\\m07.ini" });
}

Mission08::Mission08(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 25, 26, 23400, 32800, "Missions\\M08\\m08.ini" });
}

Mission09::Mission09(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 28, 29, 23600, 32900, "Missions\\M09\\m09.ini" });
}

Mission10::Mission10(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 31, 32, 23800, 33000, "Missions\\M10\\m10.ini" });
}

Mission11::Mission11(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 34, 35, 24000, 33100, "Missions\\M11\\m11.ini" });
}

Mission12::Mission12(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 37, 38, 24200, 33200, "Missions\\M12\\m12.ini" });
}

Mission13::Mission13(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	StartStoryMission(*this, { 40, 41, 24400, 33300, "Missions\\M13\\m13.ini" });
}

// Success, then the message that the story is complete.
void Mission13::succeed()
{
	const unsigned int client = owner_client;

	MissionBase::succeed();

	FmtStr text;
	text.begin_mad_lib(IDS_STORY_COMPLETE);
	text.end_mad_lib();
	pub::Player::DisplayMissionMessage(client, text, MISSION_MESSAGE_OBJECTIVE_HISTORY, true);
}
