#pragma once

#ifndef CHARACTER_ID_H
#define CHARACTER_ID_H

#include "Common.h"

/*
 * CHARACTER_ID.h
 *
 * Names a character: the file name of its save game in the account folder
 * ("xx-xxxxxxxx.fl"), or nothing.
 */

struct COMMON_DEC CHARACTER_ID
{
	CHARACTER_ID()
	{
		charFilename[0] = 0;
	}

	bool is_valid() const
	{
		return charFilename[0] != 0;
	}

	void invalidate()
	{
		charFilename[0] = 0;
	}

	const CHARACTER_ID& operator=(const CHARACTER_ID& other);

	char charFilename[512];
};

COMMON_DEC bool operator==(const CHARACTER_ID& a, const CHARACTER_ID& b);
COMMON_DEC bool operator!=(const CHARACTER_ID& a, const CHARACTER_ID& b);
COMMON_DEC bool operator<(const CHARACTER_ID& a, const CHARACTER_ID& b);

#endif // CHARACTER_ID_H
