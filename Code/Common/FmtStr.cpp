#include <string.h>

#include "FmtStr.h"

/*
 * FmtStr.cpp
 *
 * A string resource with the values to put into it. Flattened, a string is
 * its id (4 bytes), the number of values (2 bytes) and the values: each its
 * type (2 bytes), its index (1 byte) and its value - a nested FmtStr
 * flattened in place, a NavMarker's 0x14 bytes, else the 4 bytes of the
 * value itself.
 *
 * flatten fails (returns 0, writes nothing) when the string does not fit in
 * the size it is given. (The shipped code never looked at the size.)
 */

//-----------------------------------------------------------------------------
// FmtStr::Val
//-----------------------------------------------------------------------------

namespace
{
	// A plain value as Val keeps it: its 32 bits, zero-extended, so that a
	// value read from a flattened string compares equal to the one written.
	void* AsValue(unsigned int value)
	{
		return reinterpret_cast<void*>(static_cast<uintptr_t>(value));
	}

	// The bytes of the flattened string at 'p' (nested 'depth' levels deep);
	// -1 when it runs past 'size' or nests deeper than MAX_NESTING.
	int FlattenedSize(const unsigned char* p, unsigned int size, int depth = 0)
	{
		if (size < 6)
		{
			return -1;
		}
		unsigned short count;
		memcpy(&count, p + 4, sizeof(count));
		unsigned int read = 6;
		for (int i = 0; i < count; i++)
		{
			if (size - read < 3)
			{
				return -1;
			}
			unsigned short type;
			memcpy(&type, p + read, sizeof(type));
			read += 3;
			int bytes = sizeof(unsigned int);
			if (type == '!')
			{
				bytes = depth < FmtStr::MAX_NESTING ? FlattenedSize(p + read, size - read, depth + 1) : -1;
			}
			else if (type == 'N')
			{
				bytes = sizeof(FmtStr::NavMarker);
			}
			if (bytes < 0 || size - read < static_cast<unsigned int>(bytes))
			{
				return -1;
			}
			read += bytes;
		}
		return static_cast<int>(read);
	}
}

FmtStr::Val::Val(unsigned short type, void* value, unsigned char index) : next(nullptr), value(value), type(type),
	flags(index)
{
}

// Reads a value flatten wrote.
FmtStr::Val::Val(const void* flattened) : next(nullptr)
{
	InitFromVoid(flattened);
}

// Reads a value flatten wrote; 'size' gets the bytes read.
FmtStr::Val::Val(const void* flattened, int& size) : next(nullptr)
{
	size = InitFromVoid(flattened);
}

// A copy of the value (and of its next pointer); a nav marker or a nested
// string is copied as well.
FmtStr::Val::Val(const Val& other) : value(nullptr), type(0)
{
	*this = other;
}

FmtStr::Val::~Val()
{
	switch (type)
	{
	case '!':
		delete static_cast<FmtStr*>(value);
		break;
	case 'N':
		delete static_cast<NavMarker*>(value);
		break;
	}
}

// The nav marker or string this value owned before is freed, after the copy
// is made (the shipped code leaked it).
const FmtStr::Val& FmtStr::Val::operator=(const Val& other)
{
	const Val old(type, value, flags);
	next = other.next;
	value = other.value;
	type = other.type;
	flags = other.flags;
	switch (type)
	{
	case '!':
		value = new FmtStr(*static_cast<const FmtStr*>(other.value));
		break;
	case 'N':
		value = new NavMarker(*static_cast<const NavMarker*>(other.value));
		break;
	}
	return *this;
}

bool FmtStr::Val::operator==(const Val& other) const
{
	if (type != other.type)
	{
		return false;
	}
	switch (type)
	{
	case 'N':
		return *static_cast<const NavMarker*>(value) == *static_cast<const NavMarker*>(other.value);
	case '!':
		return *static_cast<const FmtStr*>(value) == *static_cast<const FmtStr*>(other.value);
	default:
		return value == other.value;
	}
}

unsigned int FmtStr::Val::flatten(void* buffer, unsigned int size) const
{
	if (get_flattened_size() > size)
	{
		return 0;
	}
	unsigned char* const p = static_cast<unsigned char*>(buffer);
	*reinterpret_cast<unsigned short*>(p) = type;
	p[2] = flags;
	unsigned int written = 3;
	switch (type)
	{
	case '!':
		written += static_cast<const FmtStr*>(value)->flatten(p + 3, size - 3);
		break;
	case 'N':
		memcpy(p + 3, value, sizeof(NavMarker));
		written += sizeof(NavMarker);
		break;
	default:
		{
			const unsigned int bits = static_cast<unsigned int>(reinterpret_cast<uintptr_t>(value));
			memcpy(p + 3, &bits, sizeof(bits));
			written += sizeof(bits);
		}
		break;
	}
	return written;
}

// Returns the bytes read.
int FmtStr::Val::InitFromVoid(const void* flattened)
{
	const unsigned char* const p = static_cast<const unsigned char*>(flattened);
	memcpy(&type, p, sizeof(type));
	flags = p[2];
	switch (type)
	{
	case '!':
		{
			FmtStr* const text = new FmtStr;
			value = text;
			return text->unflatten(const_cast<unsigned char*>(p + 3), 0) + 3;
		}
	case 'N':
		{
			NavMarker* const marker = new NavMarker;
			memcpy(marker, p + 3, sizeof(NavMarker));
			value = marker;
			return 3 + sizeof(NavMarker);
		}
	default:
		{
			unsigned int bits;
			memcpy(&bits, p + 3, sizeof(bits));
			value = AsValue(bits);
			return 3 + sizeof(bits);
		}
	}
}

//-----------------------------------------------------------------------------
// FmtStr
//-----------------------------------------------------------------------------

FmtStr::FmtStr(unsigned int string_id, const Val* first) : vals(nullptr), strid(string_id), nav_markers(0), systems(0),
	bases(0), strings(0), goods(0), unknown0D(0), ints(0), rep_instances(0), rep_groups(0), zones(0), spaceobjs(0),
	fmt_strs(0), installations(0), loots(0)
{
	copy_values(first);
}

FmtStr::FmtStr(const FmtStr& other) : vals(nullptr)
{
	*this = other;
}

FmtStr::~FmtStr()
{
	destroy();
}

const FmtStr& FmtStr::operator=(const FmtStr& other)
{
	strid = other.strid;
	copy_values(other.vals);
	rep_groups = other.rep_groups;
	rep_instances = other.rep_instances;
	nav_markers = other.nav_markers;
	systems = other.systems;
	bases = other.bases;
	strings = other.strings;
	goods = other.goods;
	unknown0D = other.unknown0D;
	ints = other.ints;
	zones = other.zones;
	spaceobjs = other.spaceobjs;
	fmt_strs = other.fmt_strs;
	installations = other.installations;
	loots = other.loots;
	return *this;
}

// The same id and equal values in the same order.
bool FmtStr::operator==(const FmtStr& other) const
{
	if (strid != other.strid)
	{
		return false;
	}
	const Val* a = vals;
	const Val* b = other.vals;
	while (a != nullptr && b != nullptr)
	{
		if (!(*a == *b))
		{
			return false;
		}
		a = a->next;
		b = b->next;
	}
	return a == b;
}

void FmtStr::append(Val* value)
{
	if (value == nullptr)
	{
		return;
	}
	Val** link = &vals;
	while (*link != nullptr)
	{
		link = &(*link)->next;
	}
	*link = value;
}

// A value as flatten wrote it; returns the bytes read.
int FmtStr::append_void(void* data)
{
	int size;
	append(new Val(data, size));
	return size;
}

void FmtStr::append_nav_marker(const NavMarker& marker)
{
	append(new Val('N', new NavMarker(marker), nav_markers++));
}

void FmtStr::append_system(const unsigned int& system)
{
	append(new Val('S', AsValue(system), systems++));
}

void FmtStr::append_base(const unsigned int& base)
{
	append(new Val('B', AsValue(base), bases++));
}

void FmtStr::append_string(unsigned int string_id)
{
	append(new Val('s', AsValue(string_id), strings++));
}

void FmtStr::append_good(const unsigned int& good)
{
	append(new Val('G', AsValue(good), goods++));
}

void FmtStr::append_int(unsigned int number)
{
	append(new Val('d', AsValue(number), ints++));
}

void FmtStr::append_rep_instance(const int& vibe)
{
	append(new Val('R', AsValue(static_cast<unsigned int>(vibe)), rep_instances++));
}

void FmtStr::append_rep_group(const unsigned int& group)
{
	append(new Val('F', AsValue(group), rep_groups++));
}

void FmtStr::append_zone_id(const unsigned int& zone)
{
	append(new Val('Z', AsValue(zone), zones++));
}

void FmtStr::append_spaceobj_id(const unsigned int& object)
{
	append(new Val('O', AsValue(object), spaceobjs++));
}

void FmtStr::append_fmt_str(const FmtStr& text)
{
	append(new Val('!', new FmtStr(text), fmt_strs++));
}

void FmtStr::append_installation(int installation)
{
	append(new Val('I', AsValue(static_cast<unsigned int>(installation)), installations++));
}

void FmtStr::append_loot(int loot)
{
	append(new Val('L', AsValue(static_cast<unsigned int>(loot)), loots++));
}

void FmtStr::begin_mad_lib(unsigned int string_id)
{
	strid = string_id;
}

void FmtStr::end_mad_lib()
{
}

void FmtStr::destroy()
{
	Val* value = vals;
	while (value != nullptr)
	{
		Val* const next = value->next;
		delete value;
		value = next;
	}
	vals = nullptr;
}

// Replaces the values by copies of a chain; the old values are freed after
// the copies are made, so the chain may be this string's own. (The shipped
// code freed them first: assigning a string to itself copied freed values.)
void FmtStr::copy_values(const Val* first)
{
	Val* copies = nullptr;
	Val** link = &copies;
	for (const Val* value = first; value != nullptr; value = value->next)
	{
		*link = new Val(*value);
		link = &(*link)->next;
	}
	destroy();
	vals = copies;
}

// Returns the bytes written, or 0 when the string does not fit in 'size'.
int FmtStr::flatten(void* buffer, unsigned int size) const
{
	if (get_flattened_size() > size)
	{
		return 0;
	}
	unsigned char* p = static_cast<unsigned char*>(buffer);
	unsigned int left = size;

	memcpy(p, &strid, sizeof(strid));
	p += 4;
	left -= 4;

	unsigned short count = 0;
	for (const Val* value = vals; value != nullptr; value = value->next)
	{
		count++;
	}
	memcpy(p, &count, sizeof(count));
	p += 2;
	left -= 2;

	for (const Val* value = vals; value != nullptr; value = value->next)
	{
		const unsigned int written = value->flatten(p, left);
		p += written;
		left -= written;
	}
	return static_cast<int>(size - left);
}

// Reads what flatten wrote (the old values freed, every member zeroed
// first); returns the bytes read. A size of 0 is no limit; a string that
// runs past the size or nests too deep is left empty and the whole size is
// taken as read.
int FmtStr::unflatten(void* buffer, unsigned int size)
{
	clear();
	if (buffer == nullptr)
	{
		return 0;
	}
	if (size != 0 && FlattenedSize(static_cast<const unsigned char*>(buffer), size) < 0)
	{
		return static_cast<int>(size);
	}

	const unsigned char* p = static_cast<const unsigned char*>(buffer);
	memcpy(&strid, p, sizeof(strid));
	p += 4;
	unsigned short count;
	memcpy(&count, p, sizeof(count));
	p += 2;

	Val** link = &vals;
	for (int i = 0; i < count; i++)
	{
		int read;
		*link = new Val(p, read);
		p += read;
		link = &(*link)->next;
	}
	return static_cast<int>(p - static_cast<const unsigned char*>(buffer));
}
