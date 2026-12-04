#pragma once

#ifndef STATICVIBES_H
#define STATICVIBES_H

#include "Common.h"

/*
 * StaticVibes.h (private to Common)
 *
 * The reputations of the solars of the universe (the static vibes): the
 * universe's loading reads them between BeginStaticVibes and
 * EndStaticVibes; FreeStaticVibes and ClearSolarReputations forget them.
 */

class INI_Reader;

namespace Reputation
{
	void BeginStaticVibes();
	void EndStaticVibes();
	void FreeStaticVibes();
}

// Reads a solar's reputation line.
void ReadSolarReputations(INI_Reader& ini);
void ClearSolarReputations();

#endif // STATICVIBES_H
