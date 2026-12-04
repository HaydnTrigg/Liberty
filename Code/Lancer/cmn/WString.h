#pragma once

#ifndef LANCER_CMN_WSTRING_H
#define LANCER_CMN_WSTRING_H

#include <stdlib.h>
#include <wchar.h>

#include "cmn/ResourceString.h"

/*
 * cmn/WString.h
 *
 * A string of wide characters on the C heap, the game's text type (the
 * fonts' strings, the interface's texts, tool tips, edit controls). The
 * buffer grows with realloc and never shrinks; 'size' is the number of
 * characters allocated, the terminator included. A string with no buffer is
 * the empty text (its conversion gives nullptr).
 *
 * AssignResource sets a WString to a string of the resource DLLs.
 */

struct WString
{
	WString() : str(nullptr), size(0)
	{
	}

	WString(const wchar_t* s) : str(nullptr), size(0)
	{
		assign(s);
	}

	WString(const WString& other) : str(nullptr), size(0)
	{
		assign(other.str);
	}

	~WString()
	{
		destroy();
	}

	WString& operator=(const WString& other)
	{
		assign(other.str);
		return *this;
	}

	WString& operator=(const wchar_t* s)
	{
		assign(s);
		return *this;
	}

	// The buffer freed.
	void destroy()
	{
		if (str)
		{
			free(str);
			str = nullptr;
			size = 0;
		}
	}

	// The empty text (the buffer is kept).
	void clear()
	{
		if (str && str[0])
			str[0] = 0;
	}

	// Room for n characters, the terminator included.
	void reserve(unsigned int n)
	{
		if (n > size)
		{
			if (str)
			{
				str = static_cast<wchar_t*>(realloc(str, n * sizeof(wchar_t)));
			}
			else
			{
				str = static_cast<wchar_t*>(malloc(n * sizeof(wchar_t)));
				str[0] = 0;
			}
			size = n;
		}
	}

	bool empty() const
	{
		return !str || !*str;
	}

	unsigned int get_size() const
	{
		return size;
	}

	operator const wchar_t*() const
	{
		return str;
	}

	unsigned int length() const
	{
		return str ? static_cast<unsigned int>(wcslen(str)) : 0;
	}

	void append(const wchar_t* s)
	{
		unsigned int count = static_cast<unsigned int>(wcslen(s));
		if (count > 0)
		{
			unsigned int start = length();
			reserve(start + count + 1);
			wcsncpy(str + start, s, count);
			str[start + count] = 0;
		}
	}

	WString& operator+=(const wchar_t* s)
	{
		append(s);
		return *this;
	}

	// Whether the text differs from s (nullptr is the empty text).
	bool operator!=(const wchar_t* s) const
	{
		if (str == s)
			return false;
		return wcscmp(s ? s : L"", str ? str : L"") != 0;
	}

	// The first 'length' characters of s (all of them by default); nullptr
	// clears the text.
	void assign(const wchar_t* s, unsigned int length = ~0u)
	{
		if (s)
		{
			if (length == ~0u)
				length = static_cast<unsigned int>(wcslen(s));
			reserve(length + 1);
			wcsncpy(str, s, length);
			str[length] = 0;
		}
		else
			clear();
	}

	wchar_t* str;
	unsigned int size;					// characters allocated
};

// The text of a string resource; "IDS?" if there is none.
inline void AssignResource(WString& text, unsigned int ids)
{
	wchar_t buffer[4096];
	int length = LoadResourceString(resourceModule, ids, buffer, 4096);
	if (!length)
		text.assign(L"IDS?");
	else
		text.assign(buffer, length);
}

#endif // LANCER_CMN_WSTRING_H
