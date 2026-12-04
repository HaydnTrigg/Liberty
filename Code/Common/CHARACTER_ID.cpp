#include <string.h>

#include "CHARACTER_ID.h"

/*
 * CHARACTER_ID.cpp
 *
 * The out of line members of CHARACTER_ID and its comparisons (the file
 * names, ignoring case).
 */

const CHARACTER_ID& CHARACTER_ID::operator=(const CHARACTER_ID& other)
{
	strcpy(charFilename, other.charFilename);
	return *this;
}

bool operator<(const CHARACTER_ID& a, const CHARACTER_ID& b)
{
	return _stricmp(a.charFilename, b.charFilename) < 0;
}

bool operator==(const CHARACTER_ID& a, const CHARACTER_ID& b)
{
	return _stricmp(a.charFilename, b.charFilename) == 0;
}

bool operator!=(const CHARACTER_ID& a, const CHARACTER_ID& b)
{
	return _stricmp(a.charFilename, b.charFilename) != 0;
}
