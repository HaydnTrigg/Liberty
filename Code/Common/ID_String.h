#pragma once

#ifndef ID_STRING_H
#define ID_STRING_H

#include "Common.h"

/*
 * ID_String.h
 *
 * A nickname kept as its 32 bit id (CreateID's hash). The constructors are
 * inline; Common.dll exports clear(), IsEmpty() and get_string() (the name
 * from the string cache, for the ids it has seen). The copy constructor is
 * the implicit one.
 */

struct ID_String
{
	ID_String()
	{
		clear();
	}

	ID_String(const char* name) : id(CreateID(name))
	{
	}

	ID_String& operator=(const char* name)
	{
		id = CreateID(name);
		return *this;
	}

	COMMON_DEC bool IsEmpty() const;
	COMMON_DEC void clear();
	COMMON_DEC const char* get_string() const;

	unsigned int get_id() const
	{
		return id;
	}

	// Nicknames compare by their ids.
	bool operator==(const ID_String& other) const
	{
		return id == other.id;
	}

	bool operator!=(const ID_String& other) const
	{
		return id != other.id;
	}

	unsigned int id;
};

#endif // ID_STRING_H
