#include <ctype.h>
#include <stdlib.h>
#include <string.h>

#include "Common.h"
#include "GoodDesc.h"
#include "GoodDescList.h"
#include "Heap.h"

/*
 * GoodDescList.cpp
 *
 * GoodDesc's heap and the copies of GoodDescList; the block heap (Heap) and
 * MakeId, the 16 bit id of a name.
 */

namespace
{
	// The table of CRC-16-CCITT (polynomial 0x1021, most significant bit
	// first).
	struct Crc16Table
	{
		unsigned short entry[256];
	};

	constexpr Crc16Table MakeCrc16Table()
	{
		Crc16Table table = {};
		for (unsigned int index = 0; index < 256; index++)
		{
			unsigned int value = index << 8;
			for (int i = 0; i < 8; i++)
			{
				value = (value & 0x8000) != 0 ? (value << 1) ^ 0x1021 : value << 1;
			}
			table.entry[index] = static_cast<unsigned short>(value);
		}
		return table;
	}

	constexpr Crc16Table CRC16_TABLE = MakeCrc16Table();

	static_assert(CRC16_TABLE.entry[1] == 0x1021 && CRC16_TABLE.entry[255] == 0x1EF0);
}

//-----------------------------------------------------------------------------
// GoodDesc, GoodDescList
//-----------------------------------------------------------------------------

void* GoodDesc::operator new(size_t size)
{
	return malloc(size);
}

void GoodDesc::operator delete(void* ptr)
{
	free(ptr);
}

GoodDescList::GoodDescList(const GoodDescList& list)
{
	use_heap = list.use_heap;

	MetaNode<GoodDesc>* node = nullptr;
	while (list.traverse(node))
	{
		append(new GoodDesc(*node->data));
	}
}

// As shipped: appends copies of the goods without emptying the list first.
const GoodDescList& GoodDescList::operator=(const GoodDescList& list)
{
	MetaNode<GoodDesc>* node = nullptr;
	while (list.traverse(node))
	{
		append(new GoodDesc(*node->data));
	}
	return *this;
}

//-----------------------------------------------------------------------------
// MakeId
//-----------------------------------------------------------------------------

// A 16 bit id of a name, in any case: the CRC table of CRC-16-CCITT, indexed
// with the low byte of the running value as a reflected CRC would be.
unsigned short MakeId(const char* name)
{
	// Each character is lower-cased as it is read. (The shipped code
	// lower-cased a copy in a 128 byte buffer, overrun by a longer name.)
	unsigned short id = 0xFFFF;
	for (const char* p = name; *p != 0; p++)
	{
		id = CRC16_TABLE.entry[(id & 0xFF) ^ static_cast<unsigned char>(tolower(static_cast<unsigned char>(*p)))] ^
			(id >> 8);
	}
	return id;
}

//-----------------------------------------------------------------------------
// Heap
//-----------------------------------------------------------------------------

void* Heap::Malloc()
{
	void* block = free_list;
	if (block != nullptr)
	{
		free_list = *static_cast<void**>(block);
		free_count--;
		return block;
	}
	return malloc(size);
}

// Keeps the block for the next Malloc (filled with 0xCD) while fewer than
// max_free are kept, or always when max_free is negative.
void Heap::Free(void* block)
{
	if (max_free > free_count || max_free < 0)
	{
		memset(block, 0xCD, size);
		free_count++;
		*static_cast<void**>(block) = free_list;
		free_list = block;
	}
	else
	{
		free(block);
	}
}

// Frees the kept blocks.
void Heap::Shrink()
{
	void* block = free_list;
	while (block != nullptr)
	{
		void* const next = *static_cast<void**>(block);
		free(block);
		block = next;
	}
	free_count = 0;
	free_list = nullptr;
}
