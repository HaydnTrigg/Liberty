#pragma once

#ifndef __EngineInstance_h__
#define __EngineInstance_h__

#include "EngBase.h"
#include "EngineArchetype.h"
#include "EngineInstanceJoint.h"
#include "FreeList.h"

/*
 * EngineInstance.h
 *
 * The engine keeps one of these for every instance. The address of the
 * EngineInstance is the INSTANCE_INDEX the clients of the engine get, and the
 * instances of a compound are linked into a tree directly: every instance is
 * on the list of children of its parent and has the joint that connects it
 * to the parent.
 */

#define EI_F_DELETE_INSTANCE_HANDLER	(1<<1)	// the handler is the engine's own (LocalEngineInstance)

struct EngineInstance
{
public: // Data

	U32 ei_f_flags;						// state flags, value is combination of EI_F_* above

	// The interface to the instance data.  This can be implemented
	// via an internal implementation (LocalEngineInstance) or by the
	// IEngine client.
	//
	IEngineInstance *instance_handler;

	EngineArchetype *archetype;			// The archetype of this individual instance
	EngineArchetype *root_archetype;	// The archetype of the uber-compound archetype, may be NULL

	EngineInstance *parent;				// The parent of this instance, NULL if this is the root
	EngineInstance *next;				// The other children of the parent
	EngineInstance *prev;
	LList<EngineInstance> children;		// List of the children of this instance

	// Client-specific user data.  This is completely opaque
	// and the value is just handed to and from the client.
	//
	intptr_t user_data;

	Transform	joint_transform;		// what the joint to the parent makes of its state
	EngineInstanceJoint joint;			// the joint to the parent

	// cache data
	//
	float		bounding_sphere_radius;	// of the instance and everything below it; -1 when it has to be computed
	Vector		bounding_sphere_center;

	// the part of root_archetype this is the instance of; NULL if not part of a compound instance
	EngineArchetype::EngineArchetypePart *part;

	static FreeList free_list;

public: // Interface

	EngineInstance( EngineArchetype *_archetype );

	void *operator new( size_t size );
	void operator delete( void *ptr );

	INSTANCE_INDEX get_index( void ) const
	{
		return (INSTANCE_INDEX) this;
	}

	bool add_child( EngineInstance *child, const JointInfo *joint_info );
	bool remove_child( EngineInstance *child );

	void set_bounding_sphere( float radius, const Vector & center, bool dont_recurse );
	void get_centered_radius( float *out_radius, Vector *out_center );
	bool set_dirty_bounding_sphere( bool dirty_self_also );
	bool get_bounding_sphere( bool recursive, float *out_radius, Vector *out_center );

	// Puts the instance where the joint to its parent says it is.
	//
	bool update_joint( void );
};

#endif // __EngineInstance_h__
