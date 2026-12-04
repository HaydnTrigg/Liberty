#include <Windows.h>

#include <Common/INI_Reader.h>

#include "ContentInternal.h"

/*
 * ContentData.cpp
 *
 * The global data files of the content objects. GameSupport reads them once
 * when it is made (LoadContentData) and frees them when it goes
 * (ClearContentData); the readers belong to the objects that own the tables.
 */

// Content.dll's module handle (StoryLauncher finds the DLL's folder with
// it); set by DllMain.
HINSTANCE__* g_content_module = nullptr;

// Opens a file of the data folder for a reader and closes it again.
static void ReadDataIni(const char* file, void (*reader)(INI_Reader&))
{
	INI_Reader ini;
	OpenDataIni(file, ini);
	reader(ini);
	ini.close();
}

// The voices: each file is read twice, for the lengths of the lines and
// for the voices' properties.
static void ReadVoices(INI_Reader& ini)
{
	LoadVoiceLineLengths(ini);
	ini.reset();
	LoadVoiceProperties(ini);
}

static void ReadFormations(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (ini.is_header("Formation"))
		{
			ReadFormation(ini);
		}
	}
}

static void ReadPilots(INI_Reader& ini)
{
	LoadPilots(ini);
}

static void ReadNpcShipArchs(INI_Reader& ini)
{
	LoadNpcShipArchs(ini, g_npc_ship_archs);
}

// The loot properties and the phantom loot share a file.
static void ReadLoot(INI_Reader& ini)
{
	ReadLootProps(ini);
	ini.reset();
	ReadPhantomLoot(ini);
}

void LoadContentData()
{
	ReadDataIni("audio\\voices_space_male.ini", ReadVoices);
	ReadDataIni("audio\\voices_space_female.ini", ReadVoices);
	ReadDataIni("audio\\voices_recognizable.ini", ReadVoices);

	LoadEmpathy("missions\\empathy.ini");

	ReadDataIni("missions\\voice_properties.ini", LoadVoiceProperties);
	ReadDataIni("missions\\formations.ini", ReadFormations);
	ReadDataIni("missions\\pilots_population.ini", ReadPilots);
	ReadDataIni("missions\\pilots_story.ini", ReadPilots);
	ReadDataIni("missions\\npcships.ini", ReadNpcShipArchs);
	ReadDataIni("missions\\npcships_test.ini", ReadNpcShipArchs);
	ReadDataIni("missions\\faction_prop.ini", LoadFactionProps);
	ReadDataIni("equipment\\commodities_per_faction.ini", LoadFactionGoods);
	ReadDataIni("missions\\shipclasses.ini", LoadShipClasses);
	ReadDataIni("ships\\shiparch.ini", LoadShipProperties);
	ReadDataIni("missions\\lootprops.ini", ReadLoot);

	LoadGcsExclusions("scripts\\GCS\\GCSExcl.ini");

	ReadDataIni("missions\\PTough.ini", ReadToughnessScale);
	ReadDataIni("missions\\RankDiff.ini", LoadRankDiffs);
	ReadDataIni("missions\\news.ini", LoadNews);
}

void ClearContentData()
{
	ClearRankDiffs();
	ClearBaseInfos();
	ClearSystemInfos();
	ClearShipClasses();
	ClearEmpathy();
	ClearFactionProps();
	ClearNpcShipArchs();
	ClearPilots();
	ClearFormations();
}
