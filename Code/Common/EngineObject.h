#pragma once

#ifndef ENGINEOBJECT_H
#define ENGINEOBJECT_H

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

#include "Common.h"

/*
 * EngineObject.h
 *
 * The engine side of a Common.dll object (the base of CObject): it handles
 * the engine instance of the object (IEngineInstance; the engine calls it
 * back with the instance index) and keeps its transform, bounding sphere and
 * instance flags. The engine callbacks are private; the object's own
 * accessors read the members.
 *
 * The engine callbacks take the INSTANCE_INDEX of <EngBase/IEngine.h> (as
 * wide as a pointer; Common.dll's names of them say long). Nothing imports
 * them by name.
 * The velocity callbacks are EngineObject's own (the engine's interface lost
 * them): an object at rest by default.
 */

struct COMMON_DEC EngineObject : public IEngineInstance
{
private:
	// IEngineInstance
	virtual void __stdcall initialize_instance(INSTANCE_INDEX index);
	virtual void __stdcall create_instance(INSTANCE_INDEX index);
	virtual void __stdcall destroy_instance(INSTANCE_INDEX index);
	virtual void __stdcall set_position(INSTANCE_INDEX index, const Vector& position);
	virtual const Vector& __stdcall get_position(INSTANCE_INDEX index) const;
	virtual void __stdcall set_orientation(INSTANCE_INDEX index, const Matrix& orientation);
	virtual const Matrix& __stdcall get_orientation(INSTANCE_INDEX index) const;
	virtual void __stdcall set_transform(INSTANCE_INDEX index, const Transform& transform);
	virtual const Transform& __stdcall get_transform(INSTANCE_INDEX index) const;
	virtual void __stdcall get_centered_radius(INSTANCE_INDEX index, SINGLE* radius, Vector* center) const;
	virtual void __stdcall set_centered_radius(INSTANCE_INDEX index, const SINGLE radius, const Vector& center);
	virtual void __stdcall set_instance_flags(INSTANCE_INDEX index, U32 flags);
	virtual U32 __stdcall get_instance_flags(INSTANCE_INDEX index) const;
	virtual bool __stdcall joint_changed(INSTANCE_INDEX index);

public:
	virtual ~EngineObject()
	{
	}

private:
	virtual const Vector& __stdcall get_velocity(INSTANCE_INDEX index) const;
	virtual void __stdcall set_angular_velocity(INSTANCE_INDEX index, const Vector& velocity);
	virtual const Vector& __stdcall get_angular_velocity(INSTANCE_INDEX index) const;
	virtual void __stdcall set_velocity(INSTANCE_INDEX index, const Vector& velocity);

public:
	EngineObject();

	INSTANCE_INDEX get_index() const
	{
		return index;
	}

	const Matrix& get_orientation() const
	{
		return transform;
	}

	const Vector& get_position() const
	{
		return transform.translation;
	}

	const Transform& get_transform() const
	{
		return transform;
	}

	const float get_radius() const
	{
		return radius;
	}

	// Moves the engine instance (and the instances joined to it) to the
	// transform.
	void update_tree() const
	{
		DALib::Engine->update_instance(index, 0, 0);
	}

	void set_position(const Vector& position)
	{
		transform.translation = position;
	}

	void set_orientation(const Matrix& orientation)
	{
		static_cast<Matrix&>(transform) = orientation;
	}

	void set_transform(const Transform& new_transform)
	{
		transform = new_transform;
	}

private:
	void set_centered_radius(float new_radius, const Vector& new_center)
	{
		set_centered_radius(index, new_radius, new_center);
	}

public:
	INSTANCE_INDEX index;					// the engine instance (-1: none)
	Transform transform;		// orientation and position
	float radius;				// of the bounding sphere
	Vector center;				// of the bounding sphere
	unsigned long flags;		// the engine's instance flags (get_instance_flags / set_instance_flags)
};

#endif // ENGINEOBJECT_H
