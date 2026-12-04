#pragma once

#ifndef SETPOINTPROPERTIES_H
#define SETPOINTPROPERTIES_H

#include <string>

#include "Common.h"

/*
 * SetpointProperties.h
 *
 * The properties a setpoint's (a character placement's) name encodes:
 * extract_from_name reads them from a name, combine_to_name forms the name
 * (in a static buffer).
 */

struct COMMON_DEC SetpointProperties
{
	SetpointProperties();

	void clear();
	const char* combine_to_name() const;
	void extract_from_name(const char* name);

	// Up to 15 characters, stored upper case.
	void set_segment(const char* text);

	bool valid;							// extract_from_name understood the name
	bool special;						// "Zs": a special relocation marker (may have any posture)
	int occupancy;						// pc 1, npc 0, none -1, rpc 2 (-1 when cleared)
	std::string role;					// the name part ("bartender", "trader", ...)
	int zone;							// the zone number (-1 when cleared)
	char segment[16];
	int posture;						// stand 0, sitlow 1, sithigh 2, anything else 3 (-1 when cleared)
};

#endif // SETPOINTPROPERTIES_H
