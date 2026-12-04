#include <stdio.h>

#include "SpaceSupport/SpaceSupport.h"

/*
 * GateSave.cpp
 *
 * The [locked_gates] section of a saved game: the jump gates / holes locked
 * for the NPCs and those locked for every player.
 */

void SaveLockedGates(FILE* file)
{
	VectorSet<unsigned int> gates;

	GetLockedGates(ALL_OBJECTS, gates);
	if (!DockState::npc_locked_gates.empty() || !gates.empty())
	{
		fprintf(file, "[%s]\n", "locked_gates");
	}
	for (unsigned int gate : DockState::npc_locked_gates)
	{
		fprintf(file, "%s = %u\n", "npc_locked_gate", gate);
	}
	for (unsigned int gate : gates)
	{
		fprintf(file, "%s = %u\n", "locked_gate", gate);
	}
}

void LoadLockedGates(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("locked_gates"))
		{
			continue;
		}
		while (ini.read_value())
		{
			if (ini.is_value("locked_gate"))
			{
				const unsigned int gate = ini.get_value_int(0);

				LockGate(ALL_OBJECTS, gate);
			}
			else if (ini.is_value("npc_locked_gate"))
			{
				const unsigned int gate = ini.get_value_int(0);

				LockGateForNpcs(gate);
			}
		}
	}
}
