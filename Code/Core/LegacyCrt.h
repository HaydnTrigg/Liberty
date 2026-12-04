#pragma once

#ifndef LEGACYCRT_H
#define LEGACYCRT_H

#include <stdio.h>
#include <string.h>

/*
 * LegacyCrt.h
 *
 * Conversions of Visual C++ 6's C library whose results today's library
 * gives differently: reading a number out of text, cutting a float to an int,
 * printing an exponent. The game's modules ported from source (Common.dll,
 * Content.dll ...) use these where the shipped result can be observed - ids
 * read from ini text, numbers written into save games.
 */

// atoi / atol as Visual C++ 6's C library had them: a value past the range of
// int wraps around instead of being clamped (today's C library clamps to
// INT_MAX). The game's ids are mostly above INT_MAX and are often written as
// numbers, so text that may hold an id is read with this.
inline int LegacyAtoi(const char* text)
{
	while (*text == ' ' || (*text >= '\t' && *text <= '\r'))
	{
		text++;
	}
	const char sign = *text;
	if (sign == '-' || sign == '+')
	{
		text++;
	}
	unsigned int total = 0;
	while (*text >= '0' && *text <= '9')
	{
		total = total * 10 + (*text++ - '0');
	}
	return static_cast<int>(sign == '-' ? 0 - total : total);
}

// A float or double cut to an int as Visual C++ 6 did (_ftol): through a
// 64 bit integer, so a value past the range of int wraps around (today's
// conversion gives 0x80000000).
inline int LegacyFtol(double value)
{
	return static_cast<int>(static_cast<long long>(value));
}

// Gives the exponent of a number printf printed with %e / %g at least three
// digits, as Visual C++ 6's C library wrote it ("2.5e-007"; today's writes
// "2.5e-07"). For text the game writes out (save games, ini values).
inline void LegacyExponent(char* text)
{
	char* exponent = strchr(text, 'e');
	if (exponent == nullptr || (exponent[1] != '-' && exponent[1] != '+'))
	{
		return;
	}
	char* digits = exponent + 2;
	const size_t count = strspn(digits, "0123456789");
	if (count < 3)
	{
		memmove(digits + 3 - count, digits, strlen(digits) + 1);
		memset(digits, '0', 3 - count);
	}
}

// A number printed with %g into 'buffer' as Visual C++ 6's C library printed
// it (LegacyExponent); returns 'buffer'. For %g values written into save games
// next to other text (LegacyExponent looks at the first 'e' only).
inline const char* LegacyFormatG(char* buffer, size_t size, double value)
{
	snprintf(buffer, size, "%g", value);
	LegacyExponent(buffer);
	return buffer;
}

#endif // LEGACYCRT_H
