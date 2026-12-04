#include <string.h>

#include <utility>

#include <DALib/DALib.h>

#include "CacheString.h"
#include "Common.h"
#include "CommonInternal.h"
#include "INI_Reader.h"
#include "PetalInterfaceDatabase.h"

/*
 * PetalDB.cpp
 *
 * The petal interface database (petalDB.ini): per category (room,
 * spaceship, solar, asteroid, equipment, equipment cart, prop) the records
 * by the id of their nickname, each with a name (the mesh) and the names of
 * its hardpoints. The global one is loaded by DataConfig.
 */

namespace
{
	// Up to that many hardpoints per record; the rest are ignored.
	const int MAX_HARDPOINTS = 16;
	const size_t VALUE_SIZE = 0x400;

	PetalInterfaceDatabase petal_db;
}

PetalInterfaceDatabase::PetalInterfaceDatabase()
{
}

PetalInterfaceDatabase::~PetalInterfaceDatabase()
{
	destroy();
}

void PetalInterfaceDatabase::destroy()
{
	for (std::map<unsigned long, petal_record>& category : records)
	{
		category.clear();
	}
}

// The [ObjectTable] values: "<category> = nickname, mesh, hardpoint, ..."
// (room, cart or prop).
void PetalInterfaceDatabase::load_from_ini(const char* file)
{
	char path[1024];
	GetFileSysPath(path, file, DALib::Data);

	char nickname[VALUE_SIZE];
	char mesh[VALUE_SIZE];
	char hardpoint_names[MAX_HARDPOINTS][VALUE_SIZE];
	char* hardpoints[MAX_HARDPOINTS];
	for (int i = 0; i < MAX_HARDPOINTS; i++)
	{
		hardpoints[i] = hardpoint_names[i];
	}

	INI_Reader ini;
	if (!ini.open(path, false))
	{
		COMMON_ERROR("Cannot open petal database file %s\n", path);
		return;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("ObjectTable"))
		{
			continue;
		}
		while (ini.read_value())
		{
			const char* const name = ini.get_name_ptr();
			int category = -1;
			if (_stricmp(name, "room") == 0)
			{
				category = 0;
			}
			else if (_stricmp(name, "cart") == 0)
			{
				category = 5;
			}
			else if (_stricmp(name, "prop") == 0)
			{
				category = 6;
			}
			else
			{
				COMMON_ERROR("Invalid category '%s' in petal database file %s\n", name, path);
			}

			if (ini.is_value_empty(0) || ini.is_value_empty(1))
			{
				COMMON_ERROR("Invalid PetalDB entry %s in .ini file %s, cannot find nickname and mesh\n",
					ini.get_value_string(), path);
			}

			safe_strcpy(nickname, VALUE_SIZE, ini.get_value_string(0));
			safe_strcpy(mesh, VALUE_SIZE, ini.get_value_string(1));

			int count = 0;
			for (int index = 2; count < MAX_HARDPOINTS && !ini.is_value_empty(index); index++)
			{
				safe_strcpy(hardpoints[count++], VALUE_SIZE, ini.get_value_string(index));
			}
			if (category != -1)
			{
				add_record(category, nickname, mesh, hardpoints, count);
			}
		}
	}
	ini.close();
}

// The category of a petal name; -1 (an unknown one reported) for none.
int PetalInterfaceDatabase::get_category(const char* name)
{
	static const char* const CATEGORIES[] =
	{
		"Room", "Spaceship", "Solar", "Asteroid", "Equipment", "Equipment Cart", "Prop",
	};

	if (name == nullptr || *name == '\0')
	{
		return -1;
	}
	for (int category = 0; category < 7; category++)
	{
		if (strcmp(name, CATEGORIES[category]) == 0)
		{
			return category;
		}
	}
	COMMON_WARNING("Unknown Petal category name %s\n", name);
	return -1;
}

// A record already in the category keeps its place.
void PetalInterfaceDatabase::add_record(int category, const char* nickname, const char* name, char** hardpoints, int count)
{
	petal_record record;
	record.id = CreateID(nickname);
	record.name = name;
	for (int i = 0; i < count; i++)
	{
		record.hardpoints.push_back(UniqueCacheString(hardpoints[i]));
	}
	records[category].insert(std::make_pair(record.id, record));
}

const PetalInterfaceDatabase::petal_record* PetalInterfaceDatabase::find_record(int category, unsigned long id) const
{
	const auto it = records[category].find(id);
	return it != records[category].end() ? &it->second : nullptr;
}

void PetalDB_load(const char* file_name)
{
	petal_db.load_from_ini(file_name);
}

void PetalDB_destroy()
{
	petal_db.destroy();
}

const PetalInterfaceDatabase* PetalDB_get()
{
	return &petal_db;
}
