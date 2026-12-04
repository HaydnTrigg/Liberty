#include <Common/INI_Reader.h>

#include "ContentClasses.h"

/*
 * GenericMission.cpp
 *
 * The story mission whose script file the story gives it
 * (GenericMissionCreateParms): a saved game names the file.
 */

const char GenericMission::NAME[] = "GenericMission";

GenericMission::GenericMission(unsigned int id, const pub::Controller::CreateParms* parms) : MissionBase(id, parms)
{
	INI_Reader ini;
	OpenDataIni(static_cast<const GenericMissionCreateParms*>(parms)->file, ini);
	read_ini(ini);
	ini.close();
}
