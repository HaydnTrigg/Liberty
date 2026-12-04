#pragma once

#ifndef TSTRING_H
#define TSTRING_H

#include <stdarg.h>
#include <stdio.h>
#include <string.h>

#include "Common.h"

/*
 * TString.h
 *
 * The game's fixed-size string: N bytes of text and its length. Assigning a
 * longer string cuts it at N - 1 characters; assigning a null pointer empties
 * it. Header only: Common.dll and its users each compile the members they
 * use, the type itself is in exported signatures (TString<64> holds the voice
 * message prefixes, TString<16> the nicknames of reputation groups,
 * TString<260> the fuse ini files). The copy constructor is the implicit one
 * (a block copy); TString<64> is 0x44 bytes, TString<260> 0x108.
 */

// Copies 'text' into 'buffer' (of 'size' bytes), cut to fit and terminated;
// returns the length copied. A null 'text' copies nothing and returns 0.
inline unsigned int TStringCopy(char* buffer, unsigned int size, const char* text)
{
	unsigned int length = 0;
	if (text != nullptr)
	{
		length = static_cast<unsigned int>(strlen(text));
		if (length >= size)
		{
			length = size - 1;
		}
		memcpy(buffer, text, length);
		buffer[length] = 0;
	}
	return length;
}

template <int N>
struct TString
{
	TString() : len(0)
	{
		data[0] = 0;
	}

	TString(const char* text) : len(0)
	{
		data[0] = 0;
		*this = text;
	}

	// Assigns the other string's text.
	TString& operator=(const TString<N>& other)
	{
		*this = other.data;
		return *this;
	}

	TString& operator=(const char* text)
	{
		if (text == nullptr)
		{
			len = 0;
			data[0] = 0;
		}
		else
		{
			len = TStringCopy(data, sizeof(data), text);
		}
		return *this;
	}

	// The text compared; a null string equals an empty one.
	bool operator==(const char* text) const
	{
		if (text == nullptr)
		{
			return len == 0;
		}
		return strcmp(data, text) == 0;
	}

	bool operator==(const TString<N>& other) const
	{
		return *this == other.data;
	}

	// The order of the texts (strcmp), for sorted containers.
	bool operator<(const TString<N>& other) const
	{
		return strcmp(data, other.data) < 0;
	}

	// Appends 'text', cut like an assignment; a null pointer appends
	// nothing.
	TString& operator+=(const char* text)
	{
		if (text != nullptr)
		{
			len += TStringCopy(data + len, sizeof(data) - len, text);
		}
		return *this;
	}

	// The character at 'index'; 0 past the end of the text.
	char get_char(unsigned int index) const
	{
		return index < static_cast<unsigned int>(len) ? data[index] : 0;
	}

	// Formats into a 256 byte buffer first, whatever N is. (Text longer than
	// 255 characters is cut; the shipped code formatted into an N byte buffer
	// and overran it.)
	void format(const char* fmt, ...)
	{
		char buffer[256];
		va_list args;
		va_start(args, fmt);
		vsnprintf(buffer, sizeof(buffer), fmt, args);
		va_end(args);
		*this = buffer;
	}

	operator const char*() const
	{
		return data;
	}

	int len;
	char data[N];
};

#endif // TSTRING_H
