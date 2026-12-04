#pragma once

#ifndef LINEPARSER32_H
#define LINEPARSER32_H

#include <string.h>

#include "Common.h"

/*
 * LineParser32.h
 *
 * A line of text (up to 1023 characters) with a read position, as
 * TextFile32::read_line fills it for INI_Reader.
 */

struct COMMON_DEC LineParser32
{
	void clear()
	{
		buf[0] = 0;
		pos = 0;
		len = 0;
	}

	LineParser32()
	{
		buf[0] = 0;
		pos = 0;
		len = 0;
	}

	void set(const char* s, unsigned int n)
	{
		memcpy(buf, s, n);
		buf[n] = 0;
		len = n;
		pos = 0;
	}

	bool whitespace(char c) const
	{
		return c == ' ' || c == '\t';
	}

	void skip_white()
	{
		while (whitespace(buf[pos]))
		{
			pos++;
		}
	}

	// The character at the read position (0 at the end).
	char get_char() const
	{
		return pos < len ? buf[pos] : 0;
	}

	bool skip_char(char c)
	{
		if (pos < len && buf[pos] == c)
		{
			pos++;
			return true;
		}
		return false;
	}

	// The index of the next 'c' from the read position, -1 if none.
	int find_char(char c) const
	{
		for (unsigned int i = pos; i < len; i++)
		{
			if (buf[i] == c)
			{
				return i;
			}
		}
		return -1;
	}

	// Copies the text up to the first of 'delimiters' and moves past it.
	unsigned int read_string(char* out, const char* delimiters)
	{
		const unsigned int n = static_cast<unsigned int>(strcspn(buf + pos, delimiters));
		memcpy(out, buf + pos, n);
		out[n] = 0;
		pos += n + 1;
		return n;
	}

	// Ends the line at the next 'c' (a comment).
	bool terminate_line(char c)
	{
		for (unsigned int i = pos; i < len; i++)
		{
			if (buf[i] == c)
			{
				len = i;
				return true;
			}
		}
		return false;
	}

	unsigned int fetch_string(char* out, unsigned int size);
	unsigned int read_terminator(char* out, char terminator);
	unsigned int read_terminator2(char* out, char terminator1, char terminator2);

	char buf[1024];
	unsigned int len;
	unsigned int pos;
};

#endif // LINEPARSER32_H
