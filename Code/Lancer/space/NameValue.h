#pragma once

#ifndef LANCER_SPACE_NAMEVALUE_H
#define LANCER_SPACE_NAMEVALUE_H

/*
 * space/NameValue.h
 *
 * A name with its value, for tables looked up by name: the maneuvers whose
 * names have key events (space/HUD_Maneuvers.cpp) and the hotspots' tool tips
 * (gf/NavBar.cpp). find is space/HUD_Maneuvers.cpp's.
 */

struct NameValue
{
	// The value of the key among the 'count' entries from this one (names
	// compared without case; entries without a name skipped); false: none.
	bool find(const char* key, unsigned int& result, unsigned int count) const;

	const char* name;
	unsigned int value;
};

#endif // LANCER_SPACE_NAMEVALUE_H
