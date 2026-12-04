#pragma once

#ifndef BINI_H
#define BINI_H

/*
 * BINI.h
 *
 * The records of a binary ini file ("BINI"), as FileMap::read_ptr hands
 * them out and INI_Reader walks them. The file is the header, then the
 * blocks (a BINI_Block, then its values: a BINI_Value followed by its
 * parameters, 5 bytes each: a type byte and the value), then the string
 * table the name offsets point into.
 */

#pragma pack(push, 1)

struct BINI_Header
{
	unsigned int signature;		// 'BINI' (INI_Reader::open tells a binary file by it)
	unsigned int version;		// not read
	unsigned int strings;		// offset of the string table: the blocks end there
};

struct BINI_Block
{
	unsigned short name;		// offset in the string table
	unsigned short count;		// its values
};

struct BINI_Value
{
	unsigned short name;		// offset in the string table
	unsigned char count;		// its parameters
};

#pragma pack(pop)

#endif // BINI_H
