#pragma once

#ifndef CISTRING_H
#define CISTRING_H

#include <string.h>
#include <wchar.h>

#include <string>

/*
 * CiString.h
 *
 * The case-insensitive strings of the player database: account names and
 * character file names (the keys of PlayerDB's maps, the arguments of the
 * account functions PlayerDB and CAccount export). Only compare differs from
 * std::char_traits, so they order by the common length compared without
 * case, then the shorter one first.
 */

struct ci_char_traits : public std::char_traits<char>
{
	static int compare(const char* s1, const char* s2, size_t n)
	{
		return _strnicmp(s1, s2, n);
	}
};

struct ci_wchar_traits : public std::char_traits<wchar_t>
{
	static int compare(const wchar_t* s1, const wchar_t* s2, size_t n)
	{
		return _wcsnicmp(s1, s2, n);
	}
};

typedef std::basic_string<char, ci_char_traits> ci_string;
typedef std::basic_string<wchar_t, ci_wchar_traits> ci_wstring;

#endif // CISTRING_H
