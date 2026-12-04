#pragma once

#ifndef HEAP_H
#define HEAP_H

#include "Common.h"

/*
 * Heap.h
 *
 * A heap of blocks of one size: freed blocks are kept on a list (linked
 * through their first dword, the rest filled with 0xCD) up to a limit (none
 * when it is negative) and handed out again before new memory is asked for.
 * The constructor is inline.
 */

class Heap
{
public:
	COMMON_DEC Heap(unsigned int block_size, int max) : size(block_size), free_list(nullptr), max_free(max), free_count(0)
	{
	}

	COMMON_DEC void* Malloc();
	COMMON_DEC void Free(void* block);

	// Releases the kept blocks.
	COMMON_DEC void Shrink();

	unsigned int size;			// of a block
	void* free_list;
	int max_free;
	int free_count;
};

#endif // HEAP_H
