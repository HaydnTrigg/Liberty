#include "Ai/StateGraphDB.h"
#include "Archetype.h"
#include "Common.h"
#include "CommonInternal.h"
#include "DataConfig.h"
#include "FuseDB.h"
#include "INI_Reader.h"
#include "Loadout.h"
#include "NewChar.h"
#include "Reputation.h"
#include "RtcSlider.h"
#include "Universe.h"
#include "WeaponModDB.h"

/*
 * DataConfig.cpp
 *
 * The game data: startup loads what the [Data] block of the file names
 * (freelancer.ini), entry by entry, and then the AI's state graphs;
 * shutdown frees it all again. Only the first startup loads and only the last
 * shutdown frees.
 */

namespace
{
	// How often startup was called.
	int startup_count = 0;

	// The archetype loaders: false when the file defines nothing new.
	bool warn_if_nothing_new(bool loaded, const char* kind, const char* path)
	{
		if (!loaded)
		{
			COMMON_WARNING("%s file '%s' contains no new definitions.\n", kind, path);
		}
		return loaded;
	}
}

// The progress callback sees every entry first; when it returns non-zero the
// loading stops and startup returns 1 (0 otherwise, and for every call after
// the first). Unknown entries are skipped.
int DataConfig::startup(const char* file, Archetype::ICliObjFactory* factory, ProgressCB* progress)
{
	bool cancelled = false;
	if (startup_count++ != 0)
	{
		return 0;
	}

	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return 0;
	}

	char path[MAX_PATH];
	while (ini.read_header() && !cancelled)
	{
		if (!ini.is_header("Data"))
		{
			continue;
		}
		while (ini.read_value() && !cancelled)
		{
			if (progress != nullptr && progress->progress(ini.get_value_string()) != 0)
			{
				cancelled = true;
			}
			else if (ini.is_value("universe"))
			{
				Universe::Startup(ini.get_value_string());
			}
			else if (ini.is_value("constants"))
			{
				ReadConstants(ini.get_value_string());
			}
			else if (ini.is_value("equipment"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				warn_if_nothing_new(Archetype::LoadEquipment(path, false, factory), "EQUIPMENT", path);
			}
			else if (ini.is_value("solar"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				warn_if_nothing_new(Archetype::LoadSolar(path, false, factory), "SOLAR", path);
			}
			else if (ini.is_value("ships"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				warn_if_nothing_new(Archetype::LoadShips(path, false, factory), "SHIPS", path);
			}
			else if (ini.is_value("asteroids"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				warn_if_nothing_new(Archetype::LoadAsteroids(path, factory), "ASTEROIDS", path);
			}
			else if (ini.is_value("loadouts"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				warn_if_nothing_new(Loadout::Load(path, false), "LOADOUTS", path);
			}
			else if (ini.is_value("bodyparts"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				LoadBodypartDescriptions(path);
			}
			else if (ini.is_value("costumes"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				LoadCostumeDescriptions(path);
			}
			else if (ini.is_value("bases"))
			{
				BaseDataList_load();
			}
			else if (ini.is_value("goods"))
			{
				GoodList_load(ini.get_value_string());
			}
			else if (ini.is_value("markets"))
			{
				BaseDataList_load_market_data(ini.get_value_string());
			}
			else if (ini.is_value("PetalDB"))
			{
				PetalDB_load(ini.get_value_string());
			}
			else if (ini.is_value("Groups"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				Reputation::Startup(path);
			}
			else if (ini.is_value("explosions"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				warn_if_nothing_new(Archetype::LoadSimples(path, false, factory), "Explosion", path);
			}
			else if (ini.is_value("fuses"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				FuseDB::AddFuseINIFile(path);
			}
			else if (ini.is_value("WeaponModDB"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				WeaponModDB_load(path);
			}
			else if (ini.is_value("NewCharDB"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				NewChar::TheDB->load(path);
			}
			else if (ini.is_value("RtcSlider"))
			{
				GetFileSysPath(path, ini.get_value_string(), nullptr);
				RtcSlider::load(path);
			}
		}
	}

	GetFileSysPath(path, "AI\\state_graph.db", nullptr);
	pub::StateGraph::load_state_graphs(path);
	return cancelled ? 1 : 0;
}

void DataConfig::shutdown()
{
	if (--startup_count != 0)
	{
		return;
	}
	pub::StateGraph::free_state_graphs();
	Loadout::Free();
	Archetype::Free();
	Archetype::FreeExplosions();
	FreeCostumeDescriptions();
	GoodList_destroy();
	PetalDB_destroy();
	BaseDataList_destroy();
	Universe::Shutdown();
	Reputation::Shutdown();
	FuseDB::Shutdown();
	WeaponModDB_destroy();
	NewChar::TheDB->clear();
}
