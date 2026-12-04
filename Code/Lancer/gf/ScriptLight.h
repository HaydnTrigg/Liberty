#pragma once

#ifndef LANCER_GF_SCRIPTLIGHT_H
#define LANCER_GF_SCRIPTLIGHT_H

#include <Common/Common.h>
#include <x86math/3dMath.h>

#include "cmn/EngineLight.h"
#include "gf/ThornComponent.h"
#include "supt/LightsCamera.h"

/*
 * gf/ScriptLight.h
 *
 * The light entities of a script (gf/ScriptLight.cpp): a scene light
 * (supt/LightsCamera.h) entered in a table of 64 that the rooms light their
 * objects with (GetSceneLight), on as the script sets it. A light reference
 * forwards to the light entity of its name.
 */

struct Thorn_Light : Thorn_Component
{
	Thorn_Light(const Csys& csys, ThornScript* script, const ThornEntity& entity);

	// Out of the table, the light destroyed.
	void stop() override;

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

	// ID3DLightControl
	DEFMETHOD(set_on)(BOOL32 on) override;
	DEFMETHOD(set_direction)(const Vector& direction) override;
	DEFMETHOD(set_light)(const D3DLIGHT8& values) override;
	DEFMETHOD(get_on)(BOOL32& on) override;
	DEFMETHOD(get_direction)(Vector& direction) override;
	DEFMETHOD(get_light)(D3DLIGHT8& values) override;

	// The engine light along the direction, turned by the orientation.
	void orient_light()
	{
		Matrix m = LookMatrixYup(orientation * direction);
		if (light->light != nullptr)
		{
			light->light->set_orientation(m);
		}
	}

	SceneLight*		light;
	int				slot;			// in the table (-1: none)
	Matrix			orientation;
	Vector			direction;		// the entity's
};

struct Thorn_LightReference : Thorn_Component
{
	// The light entity of the label in the running scripts.
	Thorn_LightReference(const Csys& csys, ThornScript* script, const ThornEntity& entity);

	void stop() override
	{
		reference = nullptr;
	}

	INSTANCE_INDEX get_instance() override;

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

	DEFMETHOD(get_position)(Vector& position) override;
	DEFMETHOD(get_orientation)(Matrix& orientation) override;

	// ID3DLightControl
	DEFMETHOD(set_on)(BOOL32 on) override;
	DEFMETHOD(set_direction)(const Vector& direction) override;
	DEFMETHOD(set_light)(const D3DLIGHT8& values) override;
	DEFMETHOD(get_on)(BOOL32& on) override;
	DEFMETHOD(get_direction)(Vector& direction) override;
	DEFMETHOD(get_light)(D3DLIGHT8& values) override;

	Thorn_Component*	reference;
};

// The size of the scene light table.
int GetSceneLightCount();

// The light of the table entry if the script has it on (else nullptr).
SceneLight* GetSceneLight(int index);

#endif // LANCER_GF_SCRIPTLIGHT_H
