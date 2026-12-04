#pragma once

#ifndef IRENDERCOMPONENT_H
#define IRENDERCOMPONENT_H

#include <DACOM.h>
#include <DACOM/DAVariant.h>	// DACOM_VARIANT

#include <EngBase/IEngine.h>	// ARCHETYPE_INDEX, INSTANCE_INDEX

/*
 * IRenderComponent.h
 *
 * The interface between the RenderManager and its render components (TriMesh,
 * SphereMesh and VMesh), as rendcomp.dll implements it.
 *
 * Ported from Conquest's <IRenderComponent.h> and reconciled against the
 * vtables of the shipped rendcomp.dll. Against the Conquest interface a render
 * archetype is no longer an index handed out by the manager but whatever the
 * component returns from create_archetype (every component of this DLL returns
 * the address of its archetype object), render_instance takes the material to
 * render with, and set_instance_archetype is new.
 */

struct IFileSystem;
struct ICamera;
struct IMaterial;
class Vector;
class Transform;

//--------------------------------------------------------------------------//
// Shared render types
//--------------------------------------------------------------------------//

// A component's handle to one of its archetypes: the address of the
// component's archetype object, so it is as wide as a pointer.
typedef intptr_t RENDER_ARCHETYPE;
const RENDER_ARCHETYPE INVALID_RENDER_ARCHETYPE = -1;

// Statistics available via get_archetype_statistics.
enum StatType
{
	ST_NUM_PRIMITIVES,
	ST_NUM_LOD,
	ST_NUM_FACES,
	ST_NUM_VERTICES
};

// Indices into the bounding boxes.
const unsigned int BBOX_MAX_X = 0;
const unsigned int BBOX_MIN_X = 1;
const unsigned int BBOX_MAX_Y = 2;
const unsigned int BBOX_MIN_Y = 3;
const unsigned int BBOX_MAX_Z = 4;
const unsigned int BBOX_MIN_Z = 5;

// split_archetype flags.
#define SA_KEEP_NONE		(1<<0)	// Do not keep primitives that intersect the plane.
#define SA_SPLIT_NONE		(1<<1)	// Do not split primitives that intersect the plane, instead
									// distribute them evenly on either side.
#define SA_SPLIT_JAGGED		(1<<2)	//
#define SA_SPLIT_EXACT		(1<<3)	// Clip the primitives to the intersecting plane and distribute
									// the resulting primitives on the appropriate side.

//--------------------------------------------------------------------------//
// IRenderComponent
//--------------------------------------------------------------------------//

// Descriptor the RenderManager creates its render components with.
struct RendCompDesc : public DACOMDESC
{
	IDAComponent* system_services;
	IDAComponent* engine_services;

	RendCompDesc(void) : DACOMDESC("IRenderComponent"), system_services(0), engine_services(0)
	{
		size = sizeof(*this);
	}
};

#define IID_IRenderComponent DACOM_MAKE_IID("IRenderComponent")
DACOM_INTERFACE(IRenderComponent, IID_IRenderComponent);

struct DACOM_NO_VTABLE IRenderComponent : public IDAComponent
{
	// Archetypes. create_archetype returns INVALID_RENDER_ARCHETYPE when the
	// file system holds nothing this component can render.
	DEFMETHOD_(RENDER_ARCHETYPE, create_archetype)(IFileSystem* filesys) = 0;
	DEFMETHOD_(RENDER_ARCHETYPE, duplicate_archetype)(RENDER_ARCHETYPE render_arch) = 0;
	DEFMETHOD_(void, destroy_archetype)(RENDER_ARCHETYPE render_arch) = 0;
	DEFMETHOD(query_archetype_interface)(RENDER_ARCHETYPE render_arch, const char* iid, IDAComponent** out_iif) = 0;

	// Instances.
	DEFMETHOD_(BOOL32, create_instance)(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch) = 0;
	DEFMETHOD_(void, destroy_instance)(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch) = 0;
	DEFMETHOD_(void, update_instance)(INSTANCE_INDEX inst_index, float dt) = 0;
	DEFMETHOD(query_instance_interface)(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch, const char* iid, IDAComponent** out_iif) = 0;

	DEFMETHOD_(void, update)(float dt) = 0;

	// Archetype queries.
	DEFMETHOD_(bool, get_archetype_statistics)(RENDER_ARCHETYPE render_arch, float lod_fraction, StatType statistic, DACOM_VARIANT out_value) = 0;
	DEFMETHOD_(bool, get_archetype_bounding_box)(RENDER_ARCHETYPE render_arch, float lod_fraction, SINGLE out_box[6]) = 0;
	DEFMETHOD_(bool, get_archetype_centroid)(RENDER_ARCHETYPE render_arch, float lod_fraction, Vector& out_centroid) = 0;
	DEFMETHOD_(bool, split_archetype)(RENDER_ARCHETYPE render_arch, const Vector& normal, float d, RENDER_ARCHETYPE* r0, RENDER_ARCHETYPE* r1, U32 sa_flags, INSTANCE_INDEX inst_index) = 0;

	// Draws the instance. tr, when not NULL, is a modifier applied on top of
	// the object-to-world transform of the instance (SphereMesh does not use
	// it); material, when not NULL, replaces the materials of the archetype.
	DEFMETHOD_(bool, render_instance)(ICamera* camera, RENDER_ARCHETYPE render_arch, INSTANCE_INDEX inst_index, U32 flags, const Transform* tr, IMaterial* material) = 0;

	DEFMETHOD(set_instance_archetype)(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch) = 0;
};

#endif // IRENDERCOMPONENT_H
