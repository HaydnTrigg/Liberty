#include <map>

#include "Common.h"
#include "CommonInternal.h"
#include "INI_Reader.h"
#include "NewChar.h"

/*
 * NewCharDB.cpp
 *
 * The database of new characters behind NewChar::TheDB: the factions,
 * packages, pilots and bases by the ids of their nicknames. load reads
 * newcharacter.ini / mpnewcharacter.ini: a [Faction] lists its home bases
 * (each also a Base record), packages and pilots by nickname; [Package] and
 * [Pilot] define the others. The records are handed out by pointer; the maps
 * that hold them never leave Common.
 */

namespace NewChar
{
	class Database : public IDatabase
	{
	public:
		virtual const Faction* find_faction(unsigned int id) override;
		virtual const Package* find_package(unsigned int id) override;
		virtual const Pilot* find_pilot(unsigned int id) override;
		virtual const Base* find_base(unsigned int id) override;
		virtual void enumerate_factions(FactionCB callback, void* context) override;
		virtual void clear() override;
		virtual bool add_faction(const Faction& faction) override;
		virtual bool add_package(const Package& package) override;
		virtual bool add_pilot(const Pilot& pilot) override;
		virtual bool add_base(const Base& base) override;
		virtual bool remove_faction(unsigned int id) override;
		virtual bool remove_package(unsigned int id) override;
		virtual bool remove_pilot(unsigned int id) override;
		virtual bool remove_base(unsigned int id) override;
		virtual bool load(const char* file) override;
		virtual bool save(const char* file) override;

	private:
		std::map<unsigned int, Faction> factions;
		std::map<unsigned int, Package> packages;
		std::map<unsigned int, Pilot> pilots;
		std::map<unsigned int, Base> bases;
	};
}

namespace
{
	NewChar::Database TheDatabase;

	// The record of an id, or null.
	template <class Record>
	const Record* Find(const std::map<unsigned int, Record>& records, unsigned int id)
	{
		const auto it = records.find(id);
		return it != records.end() ? &it->second : nullptr;
	}

	// Adds a record under its id; false when the id is taken.
	template <class Record>
	bool Add(std::map<unsigned int, Record>& records, const Record& record)
	{
		return records.emplace(record.id, record).second;
	}

	// Removes the record of an id; false when there is none.
	template <class Record>
	bool Remove(std::map<unsigned int, Record>& records, unsigned int id)
	{
		return records.erase(id) != 0;
	}

	// The values of a list line (body.anim, comm.anim).
	void ReadList(INI_Reader& ini, std::vector<std::string>& list)
	{
		list.clear();
		for (unsigned int i = 0; !ini.is_value_empty(i); i++)
		{
			list.push_back(std::string(ini.get_value_string(i)));
		}
	}
}

NewChar::IDatabase* NewChar::TheDB = &TheDatabase;

const NewChar::Faction* NewChar::Database::find_faction(unsigned int id)
{
	return Find(factions, id);
}

const NewChar::Package* NewChar::Database::find_package(unsigned int id)
{
	return Find(packages, id);
}

const NewChar::Pilot* NewChar::Database::find_pilot(unsigned int id)
{
	return Find(pilots, id);
}

const NewChar::Base* NewChar::Database::find_base(unsigned int id)
{
	return Find(bases, id);
}

// Calls 'callback' for each faction in the order of their ids, until it
// returns false.
void NewChar::Database::enumerate_factions(FactionCB callback, void* context)
{
	for (const auto& entry : factions)
	{
		if (!callback(entry.first, &entry.second, context))
		{
			break;
		}
	}
}

void NewChar::Database::clear()
{
	factions.clear();
	packages.clear();
	pilots.clear();
	bases.clear();
}

bool NewChar::Database::add_faction(const Faction& faction)
{
	return Add(factions, faction);
}

bool NewChar::Database::add_package(const Package& package)
{
	return Add(packages, package);
}

bool NewChar::Database::add_pilot(const Pilot& pilot)
{
	return Add(pilots, pilot);
}

bool NewChar::Database::add_base(const Base& base)
{
	return Add(bases, base);
}

bool NewChar::Database::remove_faction(unsigned int id)
{
	return Remove(factions, id);
}

bool NewChar::Database::remove_package(unsigned int id)
{
	return Remove(packages, id);
}

bool NewChar::Database::remove_pilot(unsigned int id)
{
	return Remove(pilots, id);
}

bool NewChar::Database::remove_base(unsigned int id)
{
	return Remove(bases, id);
}

// Adds the records of a file; a record whose id is taken is skipped.
bool NewChar::Database::load(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		COMMON_ERROR("failed to open configuration file (%s)\n", file);
		return false;
	}

	while (ini.read_header())
	{
		if (ini.is_header("Faction"))
		{
			Faction faction = {};
			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					faction.id = CreateID(ini.get_value_string());
				}
				else if (ini.is_value("rep_group"))
				{
					faction.nickname = ini.get_value_string();
				}
				else if (ini.is_value("base"))
				{
					Base base = {};
					base.id = CreateID(ini.get_value_string());
					base.nickname = ini.get_value_string();
					add_base(base);
					faction.bases.insert(base.id);
				}
				else if (ini.is_value("package"))
				{
					faction.packages.insert(CreateID(ini.get_value_string()));
				}
				else if (ini.is_value("pilot"))
				{
					faction.pilots.insert(CreateID(ini.get_value_string()));
				}
			}
			add_faction(faction);
		}
		else if (ini.is_header("Package"))
		{
			Package package = {};
			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					package.id = CreateID(ini.get_value_string());
				}
				else if (ini.is_value("strid_name"))
				{
					package.stridName = static_cast<int>(ini.value_num(0));
				}
				else if (ini.is_value("strid_desc"))
				{
					package.stridDesc = static_cast<int>(ini.value_num(0));
				}
				else if (ini.is_value("ship"))
				{
					package.ship = ini.get_value_string();
				}
				else if (ini.is_value("loadout"))
				{
					package.loadout = ini.get_value_string();
				}
				else if (ini.is_value("money"))
				{
					package.money = static_cast<int>(ini.value_num(0));
				}
			}
			add_package(package);
		}
		else if (ini.is_header("Pilot"))
		{
			Pilot pilot = {};
			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					pilot.id = CreateID(ini.get_value_string());
				}
				else if (ini.is_value("body"))
				{
					pilot.baseCostume = ini.get_value_string();
				}
				else if (ini.is_value("body.anim"))
				{
					ReadList(ini, pilot.bodyAnims);
				}
				else if (ini.is_value("comm"))
				{
					pilot.commCostume = ini.get_value_string();
				}
				else if (ini.is_value("comm.anim"))
				{
					ReadList(ini, pilot.commAnims);
				}
				else if (ini.is_value("voice"))
				{
					pilot.voice = ini.get_value_string();
				}
				else if (ini.is_value("thumb"))
				{
					pilot.thumb = ini.get_value_string();
				}
			}
			add_pilot(pilot);
		}
	}
	return true;
}

// Saving is not supported.
bool NewChar::Database::save(const char*)
{
	return false;
}
