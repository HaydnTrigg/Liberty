#pragma once

#ifndef __LocalEngineInstance_h__
#define __LocalEngineInstance_h__

#include "EngBase.h"
#include "FreeList.h"

/*
 * LocalEngineInstance.h
 *
 * This is the default implementation of IEngineInstance used by the engine
 * component when the client does not specify an instance handler.
 */

struct LocalEngineInstance final : IEngineInstance
{
public:	// Data

	Transform transform;

	float radius;
	Vector radius_center;

	U32 flags;

	static FreeList free_list;

public: // Interface

	LocalEngineInstance() : transform( false ), flags( 0 )
	{
	}

	// The engine deletes its own handlers as what they are; nothing else is
	// deleted through the interface.
	~LocalEngineInstance()
	{
	}

	void *operator new( size_t )
	{
		return free_list.allocate();
	}

	void operator delete( void *ptr )
	{
		free_list.release( ptr );
	}

	// IEngineInstance
	//
	DEFMETHOD_(void, initialize_instance)( INSTANCE_INDEX ) override
	{
		transform.set_identity();
		radius = 0.0f;
		radius_center.zero();
	}

	DEFMETHOD_(void, create_instance)( INSTANCE_INDEX ) override
	{
	}

	DEFMETHOD_(void, destroy_instance)( INSTANCE_INDEX ) override
	{
	}

	DEFMETHOD_(void, set_position)( INSTANCE_INDEX, const Vector & position ) override
	{
		transform.set_position( position );
	}

	DEFMETHOD_(const Vector &, get_position)( INSTANCE_INDEX ) const override
	{
		return transform.get_position();
	}

	DEFMETHOD_(void, set_orientation)( INSTANCE_INDEX, const Matrix & orientation ) override
	{
		transform.set_orientation( orientation );
	}

	DEFMETHOD_(const Matrix &, get_orientation)( INSTANCE_INDEX ) const override
	{
		return transform.get_orientation();
	}

	DEFMETHOD_(void, set_transform)( INSTANCE_INDEX, const Transform & _transform ) override
	{
		transform = _transform;
	}

	DEFMETHOD_(const Transform &, get_transform)( INSTANCE_INDEX ) const override
	{
		return transform;
	}

	DEFMETHOD_(void, get_centered_radius)( INSTANCE_INDEX, SINGLE *r, Vector *center ) const override
	{
		*r = radius;
		*center = radius_center;
	}

	DEFMETHOD_(void, set_centered_radius)( INSTANCE_INDEX, const SINGLE r, const Vector & center ) override
	{
		radius = r;
		radius_center = center;
	}

	DEFMETHOD_(void, set_instance_flags)( INSTANCE_INDEX, U32 _flags ) override
	{
		flags = _flags;
	}

	DEFMETHOD_(U32, get_instance_flags)( INSTANCE_INDEX ) const override
	{
		return flags;
	}

	DEFMETHOD_(bool, joint_changed)( INSTANCE_INDEX ) override
	{
		return false;
	}
};

#endif // __LocalEngineInstance_h__
