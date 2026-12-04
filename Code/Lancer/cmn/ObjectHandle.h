#pragma once

#ifndef LANCER_CMN_OBJECTHANDLE_H
#define LANCER_CMN_OBJECTHANDLE_H

#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

/*
 * cmn/ObjectHandle.h
 *
 * An engine instance with the material libraries its model needs, as the
 * game's 3D objects that are not space objects hold them (the interface's
 * ship and character views, the base rooms' props, the effects' models ...).
 * An empty handle has the instance -1. load() opens the model file through
 * DALib::Data, loads the materials (the model file's own and an optional
 * library) and creates the instance; release() destroys it and releases the
 * libraries.
 */

struct ICamera;
struct MaterialLibEntry;

struct ObjectHandle
{
	ObjectHandle();
	virtual ~ObjectHandle();

	bool is_valid() const;
	// An instance of a loaded archetype; false if the engine could not make
	// it.
	bool create(ARCHETYPE_INDEX archetype);
	// The model file and a material library; false if the file cannot be
	// opened or holds no model.
	bool load(const char* file, const char* materials);
	// The model file's own materials and a material library (either may be
	// nullptr).
	void load_materials(const char* file, const char* materials);
	void release();

	const Vector& get_position() const;
	void set_position(const Vector& position);
	const Matrix& get_orientation() const;
	void set_orientation(const Matrix& orientation);
	const Transform& get_transform() const;
	void set_transform(const Transform& transform);
	// The instance's update (no flags, no time).
	void update();
	// The bounding sphere's radius; its centre in world space.
	float get_bounding_sphere(Vector& center) const;
	// Through DALib::Renderer.
	void draw(ICamera* camera, U32 flags);

	INSTANCE_INDEX instance;			// -1: none
	MaterialLibEntry* model_materials;	// the model file's materials
	MaterialLibEntry* materials;		// the extra material library
};

#endif // LANCER_CMN_OBJECTHANDLE_H
