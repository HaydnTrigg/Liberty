#pragma once

#ifndef CHARPLACEINFO_H
#define CHARPLACEINFO_H

#include "Common.h"
#include "Csys.h"

/*
 * CharPlaceInfo.h
 *
 * A character placement of a room ([CharacterPlacement]): where a character
 * can stand, who may stand there and in which posture. The strings are
 * malloc'ed (destroy frees them); it is not copyable.
 */

struct CharPlaceInfo
{
	COMMON_DEC CharPlaceInfo();
	COMMON_DEC ~CharPlaceInfo();
	CharPlaceInfo(const CharPlaceInfo&) = delete;
	CharPlaceInfo& operator=(const CharPlaceInfo&) = delete;

	COMMON_DEC void clear();
	COMMON_DEC void destroy();

	// The name compared, in any case.
	COMMON_DEC bool is_named(const char* placement_name) const;

	char* name;
	Csys csys;							// the place (identity when cleared)
	unsigned long occupancy;			// -1 when cleared
	int posture;						// -1
	unsigned char type;					// 0: normal, 1: special
	char* startScript;					// [CharacterPlacement] start_script
};

#endif // CHARPLACEINFO_H
