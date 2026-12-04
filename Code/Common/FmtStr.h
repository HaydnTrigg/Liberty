#pragma once

#ifndef FMTSTR_H
#define FMTSTR_H

#include <stddef.h>
#include <stdlib.h>
#include <string.h>

#include <x86math/3dMath.h>

#include "Common.h"

/*
 * FmtStr.h
 *
 * A text the receiver puts together itself: a string resource id and a
 * chain of typed values to put into its substitutions. It travels flattened
 * into a byte buffer (flatten / unflatten).
 *
 * Each value carries a type letter ('S' system, 'B' base, 's' string, 'G'
 * good, 'd' int, 'R' reputation instance, 'F' reputation group, 'Z' zone,
 * 'O' space object, 'I' installation, 'L' loot, 'N' nav marker, '!' a nested
 * FmtStr) and its index among the values of its type, which the string
 * counts per type.
 *
 * FmtStr is exported member by member: the default constructor, clear and
 * get_flattened_size are inline and not exported. The values are allocated
 * and freed through Val's own operator new / delete (malloc / free).
 */

struct FmtStr
{
	// How deep texts may nest in a flattened text ('!' values in '!'
	// values); unflatten and CDAPacket::SkipText refuse deeper ones. The
	// game nests one level (a vignette's objective text of parts).
	static constexpr int MAX_NESTING = 8;

	// A position on the map with its two ids; compared with a tolerance of
	// 0.1 for the position.
	struct NavMarker
	{
		bool operator==(const NavMarker& marker) const
		{
			return system == marker.system && idsName == marker.idsName && pos.equal(marker.pos, 0.1f);
		}

		unsigned int system;
		unsigned int idsName;	// the marker's name
		Vector pos;
	};

	struct COMMON_DEC Val
	{
		Val(unsigned short type, void* value, unsigned char index);
		Val(const void* flattened);
		Val(const void* flattened, int& size);
		Val(const Val& other);
		~Val();

		static void* operator new(size_t size)
		{
			return malloc(size);
		}

		static void operator delete(void* ptr)
		{
			free(ptr);
		}

		const Val& operator=(const Val& other);
		bool operator==(const Val& other) const;

		// Writes the value into 'buffer'; returns the bytes written.
		unsigned int flatten(void* buffer, unsigned int size) const;

		// Bytes of the value in a flattened string, with its header.
		unsigned int get_flattened_size() const
		{
			unsigned int size = 3;
			switch (type)
			{
			case '!':
				size += static_cast<const FmtStr*>(value)->get_flattened_size();
				break;
			case 'N':
				size += sizeof(NavMarker);
				break;
			default:
				size += sizeof(unsigned int);
				break;
			}
			return size;
		}

	private:
		int InitFromVoid(const void* flattened);

	public:
		Val* next;
		void* value;				// the value (32 bits), or a copy ('N' a NavMarker, '!' a FmtStr)
		unsigned short type;		// its type letter
		unsigned char flags;		// its index among the values of its type
	};

	FmtStr() : vals(nullptr), strid(0), nav_markers(0), systems(0), bases(0), strings(0), goods(0), unknown0D(0),
		ints(0), rep_instances(0), rep_groups(0), zones(0), spaceobjs(0), fmt_strs(0), installations(0), loots(0)
	{
	}

	COMMON_DEC FmtStr(unsigned int string_id, const Val* first);
	COMMON_DEC FmtStr(const FmtStr& other);
	COMMON_DEC ~FmtStr();

	COMMON_DEC const FmtStr& operator=(const FmtStr& other);
	COMMON_DEC bool operator==(const FmtStr& other) const;

	COMMON_DEC void append(Val* value);
	COMMON_DEC void append_base(const unsigned int& base);
	COMMON_DEC void append_fmt_str(const FmtStr& text);
	COMMON_DEC void append_good(const unsigned int& good);
	COMMON_DEC void append_installation(int installation);
	COMMON_DEC void append_int(unsigned int number);
	COMMON_DEC void append_loot(int loot);
	COMMON_DEC void append_nav_marker(const NavMarker& marker);
	COMMON_DEC void append_rep_group(const unsigned int& group);
	COMMON_DEC void append_rep_instance(const int& vibe);
	COMMON_DEC void append_spaceobj_id(const unsigned int& object);
	COMMON_DEC void append_string(unsigned int string_id);
	COMMON_DEC void append_system(const unsigned int& system);
	COMMON_DEC int append_void(void* data);
	COMMON_DEC void append_zone_id(const unsigned int& zone);

	// Sets the string resource id; end_mad_lib does nothing.
	COMMON_DEC void begin_mad_lib(unsigned int string_id);
	COMMON_DEC void end_mad_lib();

	// Frees the values.
	COMMON_DEC void destroy();

	// Empties the string and zeroes every member.
	void clear()
	{
		destroy();
		memset(static_cast<void*>(this), 0, sizeof(*this));
	}

	// Writes the string into 'buffer'; returns the bytes written.
	COMMON_DEC int flatten(void* buffer, unsigned int size) const;
	COMMON_DEC int unflatten(void* buffer, unsigned int size);

	// The bytes flatten() needs.
	unsigned int get_flattened_size() const
	{
		unsigned int size = 6;
		for (const Val* val = vals; val != nullptr; val = val->next)
		{
			size += val->get_flattened_size();
		}
		return size;
	}

	// The value of a type with the given index among the values of that
	// type; nullptr if there is none.
	const Val* find_val(unsigned char index, unsigned short type) const
	{
		for (const Val* val = vals; val != nullptr; val = val->next)
		{
			if (val->type == type && val->flags == index)
			{
				return val;
			}
		}
		return nullptr;
	}

	// Writes the text into 'buffer' (at most count - 1 characters and the
	// terminating 0): the string resource with the values put into its
	// substitutions. Returns the length. The game client implements it
	// (it has the resource DLLs); Common.dll neither defines nor exports it.
	int sprintf(unsigned short* buffer, int count) const;

private:
	// Replaces the values by copies of a chain.
	void copy_values(const Val* first);

public:
	Val* vals;
	unsigned int strid;				// the string resource

	// The values appended so far, per type (unknown0D is not counted).
	unsigned char nav_markers;
	unsigned char systems;
	unsigned char bases;
	unsigned char strings;
	unsigned char goods;
	unsigned char unknown0D;
	unsigned char ints;
	unsigned char rep_instances;
	unsigned char rep_groups;
	unsigned char zones;
	unsigned char spaceobjs;
	unsigned char fmt_strs;
	unsigned char installations;
	unsigned char loots;
};

#endif // FMTSTR_H
