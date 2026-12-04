#pragma once

#ifndef LANCER_SPACE_INSTANCEBOX_H
#define LANCER_SPACE_INSTANCEBOX_H

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

/*
 * space/InstanceBox.h
 *
 * The box around an engine instance and its children, in a frame: the box of
 * the instance's bounding sphere, grown by the spheres of its children and of
 * theirs. The HUD's target and status windows frame the ship they show with
 * it (space/HUD_Target_Base.cpp), the ship dealer's view its model
 * (Interface/ShipViewControl.cpp).
 *
 * add_children and is_shield_part are space/HUD_Target_Base.cpp's.
 */

struct InstanceBox
{
	// The box of the instance's bounding sphere in the frame, grown by its
	// children's (a ship's shield parts only with 'shields').
	void set(INSTANCE_INDEX instance, const Transform& frame, bool shields)
	{
		Vector center;
		float radius = get_instance_sphere(instance, center);
		min = frame.inverse_rotate_translate(center) - Vector(radius, radius, radius);
		max = frame.inverse_rotate_translate(center) + Vector(radius, radius, radius);
		add_children(instance, frame, shields);
	}

	// The box grown by the bounding spheres of the instance's children in the
	// frame, and by their children's (a ship's shield parts only with
	// 'shields').
	void add_children(INSTANCE_INDEX parent, const Transform& frame, bool shields);

	// An instance's bounding sphere: its radius, its centre in the world.
	float get_instance_sphere(INSTANCE_INDEX instance, Vector& center) const
	{
		float radius = 0.0f;
		DALib::Engine->get_instance_bounding_sphere(instance, 0, &radius, &center);
		center = DALib::Engine->get_transform(instance).rotate_translate(center);
		return radius;
	}

	// The instance is a shield's part of its object (the CObject its user data
	// holds).
	bool is_shield_part(INSTANCE_INDEX instance) const;

	Vector get_center() const
	{
		return (min + max) * 0.5f;
	}

	// The sphere around the box: its centre, and its radius as the result.
	float get_sphere(Vector& center) const
	{
		center = get_center();
		return (max - center).magnitude();
	}

	const Vector& get_max() const
	{
		return max;
	}

	const Vector& get_min() const
	{
		return min;
	}

	Vector max;
	Vector min;
};

#endif // LANCER_SPACE_INSTANCEBOX_H
