#include <stdlib.h>

#include "FreeList.h"

/*
 * FreeList.cpp
 *
 * See FreeList.h.
 */

void *FreeList::allocate( void )
{
	void *block = free_blocks;

	if( block ) {
		free_blocks = *((void **) block);
		num_free--;
		return block;
	}

	return malloc( block_size );
}

//

void FreeList::release( void *block )
{
	if( max_free > num_free || max_free < 0 ) {
		num_free++;
		*((void **) block) = free_blocks;
		free_blocks = block;
	}
	else {
		free( block );
	}
}

//

void FreeList::purge( void )
{
	void *block = free_blocks;

	while( block ) {
		void *next = *((void **) block);
		free( block );
		block = next;
	}

	num_free = 0;
	free_blocks = NULL;
}
