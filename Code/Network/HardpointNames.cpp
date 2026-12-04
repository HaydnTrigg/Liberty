#include "HardpointNames.h"

#include <string.h>

#include <iterator>

/*
 * HardpointNames.cpp
 *
 * The table of the standard hardpoint names. The shipped code builds a map
 * from it when the packet factory is created; the lookups here go to the
 * table itself.
 */

// The number of a name is its place in the table, counted from 1. Both ends
// of a connection have to agree on it: the table is part of the wire format.
static const char* const hardpointNames[] =
{
	"HpCM01",
	"HpCargo01",
	"HpCargo02",
	"HpContrail01",
	"HpContrail02",
	"HpDockLight01",
	"HpDockLight02",
	"HpDockLight03",
	"HpHeadlight",
	"HpMine01",
	"HpRunningLight01",
	"HpRunningLight02",
	"HpRunningLight03",
	"HpRunningLight04",
	"HpRunningLight05",
	"HpRunningLight06",
	"HpRunningLight07",
	"HpRunningLight10",
	"HpRunningLight11",
	"HpRunningLight12",
	"HpRunningLight13",
	"HpShield01",
	"HpThruster01",
	"HpTurret01",
	"HpTurret02",
	"HpTurret03",
	"HpTurret04",
	"HpTurret05",
	"HpTurret06",
	"HpTurret07",
	"HpTurret08",
	"HpTurret09",
	"HpTurret_U1_01",
	"HpTurret_U1_02",
	"HpTurret_U1_03",
	"HpTurret_U1_04",
	"HpTurret_U1_05",
	"HpTurret_U3_01",
	"HpWeapon01",
	"HpWeapon02",
	"HpWeapon03",
	"HpWeapon04",
};

static constexpr unsigned int hardpointCount = static_cast<unsigned int>(std::size(hardpointNames));

unsigned int GetHardpointID(const char* name)
{
	for (unsigned int i = 0; i < hardpointCount; i++)
	{
		if (strcmp(hardpointNames[i], name) == 0)
		{
			return i + 1;
		}
	}
	return 0;
}

const char* GetHardpointName(unsigned int id)
{
	if (id == 0 || id > hardpointCount)
	{
		return nullptr;
	}
	return hardpointNames[id - 1];
}
