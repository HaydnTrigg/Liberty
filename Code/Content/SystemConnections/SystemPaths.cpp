#include <stdio.h>
#include <stdlib.h>

#include <Common/INI_Reader.h>
#include <ReadFile/FileSys.h>

#include "SystemConnections/SystemConnections.h"

/*
 * SystemPaths.cpp
 *
 * The shortest paths between the star systems: InitSystemPaths reads the
 * tables from the data's Universe\*_path.ini files, or computes them (and
 * writes the files) when the data has no systems_shortest_path.ini. The
 * missions and the navigation map look paths and jump gates / holes up in
 * them.
 */

namespace
{
	SystemPathTable s_shortest_paths;		// CONNECTION_ANY
	SystemPathTable s_legal_paths;			// CONNECTION_JUMP_GATE
	SystemPathTable s_illegal_paths;		// CONNECTION_JUMP_HOLE

	// The paths of one [SystemConnections] section ("Path = from, to, the
	// systems of the path ..."; the section holds the paths from one system)
	// into 'table'. As shipped: every value of the section adds its path, a
	// value that is no "Path" an empty one to the last destination (which the
	// map keeps if it has it).
	void ReadSystemPaths(INI_Reader& ini, SystemPathTable& table)
	{
		unsigned int from = 0;
		unsigned int to = 0;
		SystemPath path;
		SystemPaths paths;
		while (ini.read_value())
		{
			if (ini.is_value("Path"))
			{
				pub::GetSystemID(from, ini.get_value_string(0));
				pub::GetSystemID(to, ini.get_value_string(1));
				for (unsigned int i = 2; !ini.is_value_empty(i); i++)
				{
					unsigned int system;
					pub::GetSystemID(system, ini.get_value_string(i));
					path.push_back(system);
				}
			}

			paths.insert(SystemPaths::value_type(to, path));
			path.clear();
		}

		if (!IsNullID(from))
		{
			table.insert(SystemPathTable::value_type(from, paths));
		}
	}

	// The [SystemConnections] sections of a data file into 'table'.
	void ReadSystemPathFile(const char* file, SystemPathTable& table)
	{
		INI_Reader ini;
		OpenDataIni(file, ini);
		while (ini.read_header())
		{
			if (ini.is_header("SystemConnections"))
			{
				ReadSystemPaths(ini, table);
			}
		}
		ini.close();
	}

	// The three tables from the data's files.
	void LoadSystemPaths()
	{
		s_shortest_paths.clear();
		s_legal_paths.clear();
		s_illegal_paths.clear();

		ReadSystemPathFile("Universe\\systems_shortest_path.ini", s_shortest_paths);
		ReadSystemPathFile("Universe\\shortest_legal_path.ini", s_legal_paths);
		ReadSystemPathFile("Universe\\shortest_illegal_path.ini", s_illegal_paths);
	}

	// The path of the table of 'type' from 'from' to 'to', or null.
	const SystemPath* FindSystemPath(unsigned int from, unsigned int to, int type)
	{
		const SystemPathTable* table = GetSystemPathTable(type);
		if (table == nullptr)
		{
			return nullptr;
		}

		SystemPathTable::const_iterator start = table->find(from);
		if (start == table->end())
		{
			return nullptr;
		}

		SystemPaths::const_iterator path = start->second.find(to);
		return path != start->second.end() ? &path->second : nullptr;
	}

	// The jump gate / hole of 'system' that leads to 'next' (0: none).
	unsigned int FindJump(unsigned int system, unsigned int next, int type)
	{
		if (IsNullID(system) || IsNullID(next))
		{
			return 0;
		}

		pub::System::ConnectionEnumerator connections;
		if (pub::System::EnumerateConnections(system, connections, static_cast<ConnectionType>(type)) == 0)
		{
			for (unsigned int i = 0; i < connections.count; i++)
			{
				if (connections.system[i] == next)
				{
					return connections.object[i];
				}
			}
		}
		return 0;
	}

	// The index of the connection of 'system' through the jump gate / hole
	// 'jump', -1 if there is none.
	int FindConnection(unsigned int system, unsigned int jump, pub::System::ConnectionEnumerator& connections)
	{
		if (pub::System::EnumerateConnections(system, connections, CONNECTION_ANY) == 0)
		{
			for (unsigned int i = 0; i < connections.count; i++)
			{
				if (connections.object[i] == jump)
				{
					return static_cast<int>(i);
				}
			}
		}
		return -1;
	}
}

SystemPathTable* GetSystemPathTable(int type)
{
	switch (type)
	{
	case CONNECTION_ANY:
		return &s_shortest_paths;
	case CONNECTION_JUMP_GATE:
		return &s_legal_paths;
	case CONNECTION_JUMP_HOLE:
		return &s_illegal_paths;
	default:
		return nullptr;
	}
}

void InitSystemPaths()
{
	char directory[MAX_PATH];
	char path[MAX_PATH];
	pub::GetDataPath()->GetFileName(directory, MAX_PATH);
	_makepath(path, nullptr, directory, "Universe\\systems_shortest_path.ini", nullptr);

	FILE* file = fopen(path, "r");
	if (file == nullptr)
	{
		ComputeSystemPaths(true);
		return;
	}

	LoadSystemPaths();
	fclose(file);
}

int GetPathLength(unsigned int from, unsigned int to, int type)
{
	const SystemPath* path = FindSystemPath(from, to, type);
	return path != nullptr ? static_cast<int>(path->size()) : -1;
}

SystemPath GetSystemPath(unsigned int from, unsigned int to, int type)
{
	const SystemPath* path = FindSystemPath(from, to, type);
	return path != nullptr ? *path : SystemPath();
}

// The jump out of 'from' towards the second system of the path.
unsigned int GetNextJump(unsigned int from, unsigned int to, int type)
{
	const SystemPath path = GetSystemPath(from, to, type);
	unsigned int next = 0;
	if (path.size() > 1)
	{
		next = *++path.begin();
	}
	return FindJump(from, next, type);
}

int GetJumpPosition(unsigned int system, unsigned int jump, Vector& position)
{
	pub::System::ConnectionEnumerator connections;
	const int index = FindConnection(system, jump, connections);
	if (index < 0)
	{
		return -2;
	}
	position = connections.position[index];
	return 0;
}

int GetJumpDestination(unsigned int system, unsigned int jump, unsigned int& destination)
{
	pub::System::ConnectionEnumerator connections;
	const int index = FindConnection(system, jump, connections);
	if (index < 0)
	{
		return -2;
	}
	destination = connections.system[index];
	return 0;
}
