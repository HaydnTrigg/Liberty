#pragma once

#ifndef LANCER_GF_SCRIPTMARKER_H
#define LANCER_GF_SCRIPTMARKER_H

#include "gf/ThornComponent.h"

/*
 * gf/ScriptMarker.h
 *
 * The marker entities of a script (gf/ScriptMarker.cpp): a frame in the
 * room's space that the script moves (gf/Script.cpp puts the "special/"
 * markers at the room's setpoints). A marker reference forwards to the
 * marker entity of its name.
 */

struct Thorn_Marker : Thorn_Component
{
	Thorn_Marker(const Csys& csys, ThornScript* script, const ThornEntity& entity);

	INSTANCE_INDEX get_instance() override
	{
		return -1;
	}

	// ICompoundControl
	DEFMETHOD(set_transform)(const Transform& transform) override;
	DEFMETHOD(get_transform)(Transform& transform) override;

	// IGeoTransformControl
	DEFMETHOD(set_position)(const Vector& position) override;
	DEFMETHOD(set_orientation)(const Matrix& orientation) override;
	DEFMETHOD(get_position)(Vector& position) override;
	DEFMETHOD(get_orientation)(Matrix& orientation) override;

	Csys		frame;			// in the room's space
};

struct Thorn_MarkerReference : Thorn_Component
{
	// The marker entity of the label in the running scripts.
	Thorn_MarkerReference(const Csys& csys, ThornScript* script, const ThornEntity& entity);

	void stop() override
	{
		reference = nullptr;
	}

	INSTANCE_INDEX get_instance() override
	{
		if (reference != nullptr)
		{
			return reference->get_instance();
		}
		return -1;
	}

	// ICompoundControl
	DEFMETHOD(set_transform)(const Transform& transform) override
	{
		if (reference != nullptr)
		{
			return reference->set_transform(transform);
		}
		return GR_GENERIC;
	}

	DEFMETHOD(get_transform)(Transform& transform) override
	{
		if (reference != nullptr)
		{
			return reference->get_transform(transform);
		}
		return GR_GENERIC;
	}

	// IGeoTransformControl
	DEFMETHOD(set_position)(const Vector& position) override
	{
		if (reference != nullptr)
		{
			return reference->set_position(position);
		}
		return GR_GENERIC;
	}

	DEFMETHOD(set_orientation)(const Matrix& orientation) override
	{
		if (reference != nullptr)
		{
			return reference->set_orientation(orientation);
		}
		return GR_GENERIC;
	}

	DEFMETHOD(get_position)(Vector& position) override
	{
		if (reference != nullptr)
		{
			return reference->get_position(position);
		}
		return GR_GENERIC;
	}

	DEFMETHOD(get_orientation)(Matrix& orientation) override
	{
		if (reference != nullptr)
		{
			return reference->get_orientation(orientation);
		}
		return GR_GENERIC;
	}

	Thorn_Component*	reference;
};

#endif // LANCER_GF_SCRIPTMARKER_H
