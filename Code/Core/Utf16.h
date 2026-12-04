#pragma once

#ifndef UTF16_H
#define UTF16_H

/*
 * Utf16.h
 *
 * The game's interfaces carry UTF-16 text as unsigned short (their compiler
 * had no wchar_t of its own); the C library, the Windows API and
 * std::wstring take wchar_t, which is the same 16-bit unit here. These two
 * casts convert a text pointer at that boundary.
 */

inline const unsigned short* AsU16(const wchar_t* text)
{
	return reinterpret_cast<const unsigned short*>(text);
}

inline unsigned short* AsU16(wchar_t* text)
{
	return reinterpret_cast<unsigned short*>(text);
}

inline const wchar_t* AsWide(const unsigned short* text)
{
	return reinterpret_cast<const wchar_t*>(text);
}

inline wchar_t* AsWide(unsigned short* text)
{
	return reinterpret_cast<wchar_t*>(text);
}

#endif // UTF16_H
