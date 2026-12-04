#pragma once

#ifndef __FreeList_h__
#define __FreeList_h__

#include <stddef.h>

#include <Core/typedefs.h>

/*
 * FreeList.h
 *
 * Blocks of memory of one size, kept for the next allocation instead of
 * going back to the heap. The engine allocates its archetypes, its instances
 * and its own instance handlers through one of these each.
 *
 * The indices the engine hands out are the addresses of these blocks. A
 * block that is released is not unmapped right away, which is what a client
 * that still uses an index it has destroyed gets to read.
 */

struct FreeList
{
	size_t	block_size;
	void	*free_blocks;	// each one starts with the pointer to the next
	S32		max_free;		// how many are kept; negative for all of them
	S32		num_free;

	FreeList( size_t _block_size, S32 _max_free = 64 )
	{
		block_size = _block_size;
		free_blocks = NULL;
		max_free = _max_free;
		num_free = 0;
	}

	void *allocate( void );
	void release( void *block );

	// gives the kept blocks back to the heap
	void purge( void );
};

#endif // __FreeList_h__
