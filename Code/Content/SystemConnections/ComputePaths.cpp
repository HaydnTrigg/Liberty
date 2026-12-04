#include <stdio.h>

#include <Common/INI_Reader.h>
#include <Common/TString.h>

#include "SystemConnections/SystemConnections.h"

/*
 * ComputePaths.cpp
 *
 * The path tables when the data has none: for every system a breadth first
 * search over pub::System::EnumerateConnections (any connection, the jump
 * gates, the jump holes - a gate locked for everybody is no way), then the
 * tables are written to the data's Universe\*_path.ini files (the system
 * names from Universe\universe.ini).
 */

namespace
{
	// The systems 'system' connects to by the connections of 'type' whose
	// jump gate / hole is open to anybody, appended to 'systems'.
	void GetConnectedSystems(unsigned int system, std::list<unsigned int>& systems, int type)
	{
		pub::System::ConnectionEnumerator connections;
		if (pub::System::EnumerateConnections(system, connections, static_cast<ConnectionType>(type)) != 0)
		{
			return;
		}

		for (unsigned int i = 0; i < connections.count; i++)
		{
			if (!IsGateLocked(ALL_OBJECTS, connections.object[i]))
			{
				systems.push_back(connections.system[i]);
			}
		}
	}

	// The first of the shortest of 'paths' into 'path'.
	void GetShortestPath(const std::list<SystemPath>& paths, SystemPath& path)
	{
		int shortest = -1;
		for (const SystemPath& it : paths)
		{
			const int length = static_cast<int>(it.size());
			if (shortest == -1 || shortest > length)
			{
				path = it;
				shortest = length;
			}
		}
	}

	// The table of 'type': from every system, the paths to its neighbours
	// first, then always the shortest path waiting - it is stored if it is
	// shorter than the one known and extended by the neighbours of its end.
	void ComputeTable(const std::vector<unsigned int>& systems, int type)
	{
		SystemPathTable& table = *GetSystemPathTable(type);
		for (unsigned int system : systems)
		{
			std::list<SystemPath> queue;
			std::list<unsigned int> neighbours;
			GetConnectedSystems(system, neighbours, type);
			for (unsigned int neighbour : neighbours)
			{
				SystemPath path;
				path.push_back(system);
				path.push_back(neighbour);
				queue.push_back(path);
			}

			while (!queue.empty())
			{
				SystemPath path;
				GetShortestPath(queue, path);
				const unsigned int last = path.back();
				queue.remove(path);

				// Only a path to a system the content knows counts.
				if (GetSystemInfo(last) == nullptr)
				{
					continue;
				}

				SystemPaths& paths = table[system];
				SystemPath self;
				self.push_back(system);
				paths.insert(SystemPaths::value_type(system, self));

				const int length = GetPathLength(system, last, type);
				if (length >= 0 && length <= static_cast<int>(path.size()))
				{
					continue;
				}

				paths[last] = path;

				std::list<unsigned int> next;
				GetConnectedSystems(last, next, type);
				for (unsigned int neighbour : next)
				{
					SystemPath longer(path);
					longer.push_back(neighbour);
					queue.push_back(longer);
				}
			}
		}
	}

	// The nickname of a system.
	typedef std::map<unsigned int, TString<16>> SystemNames;

	// (The shipped code read the name of a system universe.ini does not name
	// from the end of the map; handled in port: an empty name.)
	const char* GetSystemName(const SystemNames& names, unsigned int system)
	{
		SystemNames::const_iterator it = names.find(system);
		return it != names.end() ? static_cast<const char*>(it->second) : "";
	}

	// The paths of a table, one [SystemConnections] section per start system.
	void WriteSystemPaths(FILE* file, const SystemPathTable& table, const SystemNames& names)
	{
		for (const SystemPathTable::value_type& start : table)
		{
			fprintf(file, "[SystemConnections]\n\n");
			for (const SystemPaths::value_type& path : start.second)
			{
				fprintf(file, "Path = %s, %s", GetSystemName(names, start.first), GetSystemName(names, path.first));
				for (unsigned int system : path.second)
				{
					fprintf(file, ", %s", GetSystemName(names, system));
				}
				fprintf(file, "\n");
			}
			fprintf(file, "\n");
		}
	}

	// Writes the three tables below ..\data.
	void SaveSystemPaths()
	{
		SystemNames names;
		INI_Reader ini;
		OpenDataIni("Universe\\universe.ini", ini);
		while (ini.read_header())
		{
			if (!ini.is_header("System"))
			{
				continue;
			}
			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					TString<16> nickname = ini.get_value_string(0);
					unsigned int id;
					pub::GetSystemID(id, nickname);
					names.insert(SystemNames::value_type(id, nickname));
				}
			}
		}
		ini.close();

		FILE* file = fopen("..\\data\\Universe\\systems_shortest_path.ini", "wt");
		if (file != nullptr)
		{
			WriteSystemPaths(file, *GetSystemPathTable(CONNECTION_ANY), names);
			fclose(file);
		}

		FILE* legal = fopen("..\\data\\Universe\\shortest_legal_path.ini", "wt");
		if (legal != nullptr)
		{
			WriteSystemPaths(legal, *GetSystemPathTable(CONNECTION_JUMP_GATE), names);
			fclose(legal);
		}

		FILE* illegal = fopen("..\\data\\Universe\\shortest_illegal_path.ini", "wt");
		if (illegal != nullptr)
		{
			WriteSystemPaths(illegal, *GetSystemPathTable(CONNECTION_JUMP_HOLE), names);
			fclose(illegal);
		}
	}
}

void ComputeSystemPaths(bool save)
{
	static bool computed = false;
	if (computed)
	{
		return;
	}

	GetSystemPathTable(CONNECTION_JUMP_HOLE)->clear();
	GetSystemPathTable(CONNECTION_JUMP_GATE)->clear();
	GetSystemPathTable(CONNECTION_ANY)->clear();
	computed = true;

	std::vector<unsigned int> systems;
	for (const std::pair<const unsigned int, SystemInfo>& system : GetSystemInfos())
	{
		systems.push_back(system.first);
	}

	ComputeTable(systems, CONNECTION_ANY);
	ComputeTable(systems, CONNECTION_JUMP_GATE);
	ComputeTable(systems, CONNECTION_JUMP_HOLE);

	if (save)
	{
		SaveSystemPaths();
	}
}
