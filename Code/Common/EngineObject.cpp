#include "EngineObject.h"

/*
 * EngineObject.cpp
 *
 * The constructor of EngineObject and its engine callbacks. An engine object
 * keeps what the engine tells it; it does not move by itself (no velocity).
 */

// The identity, no bounding sphere, no flags, no instance.
EngineObject::EngineObject() : index(-1), transform(), radius(0.0f), center(0.0f, 0.0f, 0.0f), flags(0)
{
}

void EngineObject::initialize_instance(INSTANCE_INDEX instance)
{
	index = instance;
}

void EngineObject::create_instance(INSTANCE_INDEX)
{
}

void EngineObject::destroy_instance(INSTANCE_INDEX)
{
	index = -1;
}

void EngineObject::set_position(INSTANCE_INDEX, const Vector& position)
{
	transform.translation = position;
}

const Vector& EngineObject::get_position(INSTANCE_INDEX) const
{
	return transform.translation;
}

void EngineObject::set_orientation(INSTANCE_INDEX, const Matrix& orientation)
{
	static_cast<Matrix&>(transform) = orientation;
}

const Matrix& EngineObject::get_orientation(INSTANCE_INDEX) const
{
	return transform;
}

void EngineObject::set_transform(INSTANCE_INDEX, const Transform& new_transform)
{
	transform = new_transform;
}

const Transform& EngineObject::get_transform(INSTANCE_INDEX) const
{
	return transform;
}

void EngineObject::get_centered_radius(INSTANCE_INDEX, SINGLE* radius_out, Vector* center_out) const
{
	*radius_out = radius;
	*center_out = center;
}

void EngineObject::set_centered_radius(INSTANCE_INDEX, const SINGLE new_radius, const Vector& new_center)
{
	radius = new_radius;
	center = new_center;
}

void EngineObject::set_instance_flags(INSTANCE_INDEX, U32 new_flags)
{
	flags = new_flags;
}

U32 EngineObject::get_instance_flags(INSTANCE_INDEX) const
{
	return flags;
}

bool EngineObject::joint_changed(INSTANCE_INDEX)
{
	return false;
}

const Vector& EngineObject::get_velocity(INSTANCE_INDEX) const
{
	static const Vector velocity(0.0f, 0.0f, 0.0f);
	return velocity;
}

const Vector& EngineObject::get_angular_velocity(INSTANCE_INDEX) const
{
	static const Vector angular_velocity(0.0f, 0.0f, 0.0f);
	return angular_velocity;
}

void EngineObject::set_velocity(INSTANCE_INDEX, const Vector&)
{
}

void EngineObject::set_angular_velocity(INSTANCE_INDEX, const Vector&)
{
}
