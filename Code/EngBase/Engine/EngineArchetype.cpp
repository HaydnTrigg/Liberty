#include "EngBase.h"

#include "EngineArchetype.h"

/*
 * EngineArchetype.cpp
 *
 * See EngineArchetype.h.
 */

FreeList EngineArchetype::free_list( sizeof(EngineArchetype) );

//

void *EngineArchetype::operator new( size_t )
{
	return free_list.allocate();
}

//

void EngineArchetype::operator delete( void *ptr )
{
	free_list.release( ptr );
}

//

EngineArchetype::EngineArchetype( const PartName & _arch_name )
{
	arch_name = SafeName( _arch_name.name );

	arch_crc = _arch_name.crc;

	ref_cnt = 0;
}

//

S32	EngineArchetype::add_ref( IEngine *engine )
{
	ref_cnt++;

	// (a part that is still being created has no archetype yet; index 0 is
	// nobody's)
	for( EngineArchetypePart & part : parts ) {
		engine->hold_archetype( (ARCHETYPE_INDEX) part.part_archetype );
	}

	return ref_cnt;
}

//

S32 EngineArchetype::release_ref( IEngine *engine )
{
	ref_cnt--;

	for( EngineArchetypePart & part : parts ) {
		engine->release_archetype( (ARCHETYPE_INDEX) part.part_archetype );
	}

	return ref_cnt;
}

//

EngineArchetype::EngineArchetypePart *EngineArchetype::get_part( const PartName & part_name )
{
	for( EngineArchetypePart & part : parts ) {
		if( part.part_crc == part_name.crc ) {
			return &part;
		}
	}

	return NULL;
}
