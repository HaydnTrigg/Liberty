#pragma once

#ifndef SOLARREPS_H
#define SOLARREPS_H

#include "Common.h"

/*
 * SolarReps.h
 *
 * The reputations of the solars of the universe, by nickname.
 */

struct ID_String;

namespace SolarReps
{
	// The vibe of a solar (-1: none).
	COMMON_DEC int FindSolarRep(const ID_String& rep);
}

#endif // SOLARREPS_H
