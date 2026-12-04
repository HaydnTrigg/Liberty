#pragma once

#ifndef LANCER_INTERFACE_OBJECT3D_H
#define LANCER_INTERFACE_OBJECT3D_H

#include <Common/Common.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>

#include "cmn/ObjectHandle.h"
#include "cmn/RGBA.h"

/*
 * Interface/Object3D.h
 *
 * The model of an interface window (WinControl, WinObject, the HUD's and the
 * neural net's windows): an ObjectHandle with the model's animation scripts
 * and a colour that each part of the instance gets as its user data, which
 * the interface's drawing reads. Interface/Object3D.cpp defines the members
 * that are not inline.
 */

struct ICamera;

// The colour the parts of a model are drawn with (0 - 1).
struct ObjectColor
{
	ObjectColor() : r(1.0f), g(1.0f), b(1.0f), unknown0C(1.0f), alpha(1.0f)
	{
	}

	float r;
	float g;
	float b;
	float unknown0C;
	float alpha;
};

struct Object3D : public ObjectHandle
{
	Object3D() : anim(-1)
	{
	}

	~Object3D() override;

	// The model file - an instance of its archetype, if the engine has it
	// already - and a material library. cache: a newly loaded archetype is
	// kept in the model cache (Interface/ModelCache.h) instead of being
	// released. False if there is no instance.
	bool load(const char* file, const char* materials, bool cache);
	// The animation scripts and the instance released.
	void release();
	// Drawn through the renderer (with the scale as a modifier unless it is
	// 1). zTest: the depth compared (less-equal) and not written; otherwise
	// the depth test always passes and the depth is written.
	void draw(ICamera* camera, bool zTest, float scale, U32 flags);
	// The bounding box of the instance's archetype (six floats); false: no
	// instance.
	bool get_bounding_box(float* box) const;

	INSTANCE_INDEX get_instance() const
	{
		return instance;
	}

	// CompoundInstanceAnalyze's callback: a part of the instance gets the
	// colour as its user data.
	static void set_part_color(INSTANCE_INDEX part, void* color);

	// An instance of the archetype, each of its parts given the colour.
	void create_colored(ARCHETYPE_INDEX archetype)
	{
		if (create(archetype))
			CompoundInstanceAnalyze(instance, set_part_color, &color);
	}

	// An object made with new released and deleted.
	void destroy()
	{
		if (instance != -1)
			release();
		delete this;
	}

	void set_color(const RGBA& c)
	{
		color.r = c.r * (1.0f / 255.0f);
		color.g = c.g * (1.0f / 255.0f);
		color.b = c.b * (1.0f / 255.0f);
		color.alpha = c.a * (1.0f / 255.0f);
	}

	SCRIPT_SET_ARCH anim;		// the model's animation script set (-1: none)
	ObjectColor color;
};

#endif // LANCER_INTERFACE_OBJECT3D_H
