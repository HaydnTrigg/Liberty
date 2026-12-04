#pragma once

#ifndef __EngineArchetype_h__
#define __EngineArchetype_h__

#include <string>
#include <vector>

#include "EngBase.h"
#include "PersistCompound.h"	// PARTNAME_MAX
#include "FreeList.h"

/*
 * EngineArchetype.h
 *
 * The engine keeps one of these for every archetype that has been loaded by
 * the various engine components. The address of the EngineArchetype is the
 * ARCHETYPE_INDEX the clients of the engine get; an archetype is found again
 * through the CRC of its name.
 */

struct EngineArchetype
{
public: // Types

	//

	struct EngineArchetypePart
	{
		C8 part_name[PARTNAME_MAX];
		U32 part_crc;
		EngineArchetype *part_archetype;

		EngineArchetypePart( void )
		{
			part_name[0] = 0;
			part_crc = 0;
			part_archetype = NULL;
		}
	};

	//

	struct EngineArchetypeJoint
	{
		EngineArchetypePart *child_part;
		EngineArchetypePart *parent_part;
		JointInfo			joint_info;

		EngineArchetypeJoint( void ) : child_part( NULL ), parent_part( NULL )
		{
			memset( &joint_info, 0, sizeof(joint_info) );
		}
	};

	//

	typedef std::vector<EngineArchetypePart>	EngineArchetypePartList;
	typedef std::vector<EngineArchetypeJoint>	EngineArchetypeJointList;

	//

public: // Data

	std::string						arch_name;
	U32								arch_crc;

	S32								ref_cnt;	// # of references to archetype, starts at 0

	EngineArchetypePartList			parts;		// VERY IMPORTANT: the archetypes in this list will not
												// necessarily be DIRECTLY connected to this archetype.
												// (They may be indirectly connected.)
												// The joints and the instances of the archetype point
												// at its parts: the list is complete before either exists.

	EngineArchetypeJointList		joints;

	static FreeList					free_list;

public: // Interface

	EngineArchetype( const PartName & _arch_name );

	void *operator new( size_t size );
	void operator delete( void *ptr );

	ARCHETYPE_INDEX get_index( void ) const
	{
		return (ARCHETYPE_INDEX) this;
	}

	// A reference to a compound archetype is a reference to each of its parts.
	//
	S32	add_ref( IEngine *engine );
	S32 release_ref( IEngine *engine );

	EngineArchetypePart *get_part( const PartName & part_name );
};

#endif // __EngineArchetype_h__
