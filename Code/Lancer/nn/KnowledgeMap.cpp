#include <stdint.h>

#include <map>
#include <vector>

#include <Common/Common.h>
#include <Common/FmtStr.h>
#include <Common/INI_Reader.h>
#include <Common/Reputation.h>
#include <Common/TString.h>
#include <Common/Universe.h>

#include "nn/KnowledgeMap.h"
#include "nn/Player.h"

/*
 * nn/KnowledgeMap.cpp
 *
 * The knowledge map (interface\KnowledgeMap.ini, [KnowledgeMapTable],
 * "map = string, object, flags"): when a string resource is shown to the
 * player, the objects it tells of get the visited state flags. The object
 * is the id of a nickname, or with VISITED_FACTION the faction's id. A
 * string may tell of several objects.
 */

namespace
{
	// An object of a string and its flags.
	struct KnowledgeEntry
	{
		unsigned int id;
		unsigned char flags;
	};

	class KnowledgeMap
	{
	public:
		KnowledgeMap()
		{
			load();
		}

		// The objects of a string get their flags.
		void learn(unsigned int string)
		{
			auto it = entries.find(string);
			if (it == entries.end())
				return;

			for (const KnowledgeEntry& entry : it->second)
			{
				unsigned char state = 0;
				if (!Player_GetVisitedState(entry.id, state))
					Player_SetVisitedState(entry.id, entry.flags, true);
				else if ((entry.flags & state) != entry.flags)
					Player_SetVisitedState(entry.id, state | entry.flags, true);
			}
		}

		// The first object of a text: of its string, or of the names of its
		// values (a string value is learnt on the way).
		bool find(const FmtStr& text, int& id, unsigned char& flags)
		{
			if (lookup(text.strid, id, flags))
				return true;

			for (const FmtStr::Val* val = text.vals; val != nullptr; val = val->next)
			{
				const unsigned int value = static_cast<unsigned int>(reinterpret_cast<uintptr_t>(val->value));
				switch (val->type)
				{
				case 's':
					learn(value);
					if (lookup(value, id, flags))
						return true;
					break;
				case 'S':
				{
					const Universe::ISystem* system = Universe::get_system(value);
					if (system != nullptr && lookup(system->get_name(), id, flags))
						return true;
					break;
				}
				case 'B':
				{
					const Universe::IBase* base = Universe::get_base(value);
					if (base != nullptr && lookup(base->get_name(), id, flags))
						return true;
					break;
				}
				case 'F':
					if (lookup(Reputation::get_name(value), id, flags))
						return true;
					break;
				}
			}
			return false;
		}

	private:
		// The first object of a string.
		bool lookup(unsigned int string, int& id, unsigned char& flags) const
		{
			auto it = entries.find(string);
			if (it == entries.end())
				return false;

			id = it->second.front().id;
			flags = it->second.front().flags;
			return true;
		}

		void load()
		{
			char path[MAX_PATH];
			GetFileSysPath(path, "interface\\KnowledgeMap.ini", nullptr);

			INI_Reader ini;
			if (!ini.open(path, false))
				return;

			while (ini.read_header())
			{
				if (!ini.is_header("KnowledgeMapTable"))
					continue;

				while (ini.read_value())
				{
					if (!ini.is_value("map"))
						continue;

					unsigned int string = static_cast<unsigned int>(static_cast<int>(ini.get_value_float(0)));
					KnowledgeEntry entry;
					entry.id = CreateID(ini.get_value_string(1));
					entry.flags = static_cast<unsigned char>(static_cast<int>(ini.get_value_float(2)));
					if (entry.flags & VISITED_FACTION)
						entry.id = Reputation::get_id(TString<16>(ini.get_value_string(1)));

					// The string's first object stays first; the others follow
					// it, the last read first.
					std::vector<KnowledgeEntry>& objects = entries[string];
					objects.insert(objects.empty() ? objects.end() : objects.begin() + 1, entry);
				}
			}
		}

		std::map<unsigned int, std::vector<KnowledgeEntry>> entries;	// by string
	};

	KnowledgeMap* knowledgeMap = nullptr;
}

void KnowledgeMap_Create()
{
	if (knowledgeMap == nullptr)
		knowledgeMap = new KnowledgeMap;
}

void KnowledgeMap_Destroy()
{
	delete knowledgeMap;
	knowledgeMap = nullptr;
}

void KnowledgeMap_Learn(unsigned int string)
{
	if (knowledgeMap != nullptr)
		knowledgeMap->learn(string);
}

void KnowledgeMap_LearnText(const FmtStr& text)
{
	if (knowledgeMap == nullptr)
		return;

	knowledgeMap->learn(text.strid);
	for (const FmtStr::Val* val = text.vals; val != nullptr; val = val->next)
	{
		const unsigned int value = static_cast<unsigned int>(reinterpret_cast<uintptr_t>(val->value));
		switch (val->type)
		{
		case 's':
			knowledgeMap->learn(value);
			break;
		case 'S':
		{
			const Universe::ISystem* system = Universe::get_system(value);
			if (system != nullptr)
				knowledgeMap->learn(system->get_name());
			break;
		}
		case 'B':
		{
			const Universe::IBase* base = Universe::get_base(value);
			if (base != nullptr)
				knowledgeMap->learn(base->get_name());
			break;
		}
		case 'F':
			knowledgeMap->learn(Reputation::get_name(value));
			break;
		case 'Z':
		{
			const Universe::IZone* zone = Universe::get_zone(value);
			if (zone != nullptr)
				knowledgeMap->learn(zone->get_name());
			break;
		}
		case '!':
			KnowledgeMap_LearnText(*static_cast<const FmtStr*>(val->value));
			break;
		}
	}
}

bool KnowledgeMap_FindObject(const FmtStr& text, int& id, unsigned char& flags)
{
	if (knowledgeMap != nullptr)
		return knowledgeMap->find(text, id, flags);
	return false;
}
