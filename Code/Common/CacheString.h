#pragma once

#ifndef CACHESTRING_H
#define CACHESTRING_H

#include "Common.h"

/*
 * CacheString.h
 *
 * A string kept in Common.dll's string cache (StringAlloc): one pointer to
 * text that lives as long as the process. Equal strings share one copy, so
 * they compare by address. Copying a CacheString copies the pointer.
 */

struct CacheString
{
	CacheString()
	{
		clear();
	}

	CacheString(const char* text) : value(StringAlloc(text, false))
	{
	}

	CacheString(const CacheString& other) : value(other.value)
	{
	}

	CacheString& operator=(const CacheString& other) = default;

	// Points the string at the cache's empty string.
	COMMON_DEC void clear();

	const char* get_string() const
	{
		return value;
	}

	operator const char*() const
	{
		return value;
	}

	char* value;
};

// A string copied into the cache's storage without being entered in the
// cache (StringAlloc(text, true)): it never shares its copy.
struct UniqueCacheString : public CacheString
{
	UniqueCacheString()
	{
	}

	UniqueCacheString(const char* text)
	{
		value = StringAlloc(text, true);
	}

	UniqueCacheString(const UniqueCacheString& other)
	{
		value = other.value;
	}

	UniqueCacheString& operator=(const UniqueCacheString& other) = default;
};

#endif // CACHESTRING_H
