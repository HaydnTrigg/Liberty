#pragma once

#ifndef IRENDERER_H
#define IRENDERER_H

#include <DACOM.h>

#include <EngBase/IEngine.h>	// ARCHETYPE_INDEX, INSTANCE_INDEX, RenderFlags
#include "ICamera.h"			// vis_state
#include "IRenderComponent.h"	// StatType, BBOX_*, SA_*, DACOM_VARIANT

/*
 * IRenderer.h
 *
 * The renderer interfaces of the RenderManager (rendcomp.dll), the component
 * the engine aggregates to draw its instances: the application and the other
 * libraries render instances and query render archetypes through them.
 *
 * Ported from Conquest's <renderer.h> and reconciled against the vtable of
 * the shipped rendcomp.dll. Against the Conquest interface the render
 * properties, compute_lod_fraction, the projected bounding shapes and the
 * mesh accessors are gone; render_instance moved here from the engine and
 * takes the material to render with; and IRenderer2 adds explicit control
 * over the levels of detail of an archetype.
 *
 * The manager implements both interfaces with one vtable: IRenderer2 extends
 * IRenderer. Where IRenderer ends is not recorded in the DLL; the libraries
 * that ask for IRenderer call nothing past render_instance, so IRenderer2 is
 * taken to start after it. The names of the IRenderer2 methods are
 * descriptive, the original ones are not known.
 *
 * Levels of detail: an archetype made from a "MultiLevel" directory has one
 * level per "LevelN" child, level 0 being the most detailed, and a table of
 * switch distances; level N is used between distance N and distance N + 1 of
 * the table. Any other archetype has a single level. The manager remembers
 * per archetype which level it used last (the current level); a current level
 * equal to the number of levels means "none" - nothing is drawn.
 */

struct IMaterial;
class Vector;
class Transform;

//--------------------------------------------------------------------------//
// IRenderer
//--------------------------------------------------------------------------//

#define IID_IRenderer DACOM_MAKE_IID("IRenderer")
DACOM_INTERFACE(IRenderer, IID_IRenderer);

struct DACOM_NO_VTABLE IRenderer : public IDAComponent
{
	// get_archetype_statistics
	//
	// Returns information about a particular archetype. Only the render
	// component that created the level asked about is queried.
	//
	// lod_fraction selects the level: the first one whose far switch distance
	// reaches it; a negative value selects none. It is handed to the render
	// component unchanged.
	//
	// Returns TRUE and the statistic in out_value if the render component
	// knows it. Returns FALSE also if the archetype has no render data or no
	// level was selected.
	//
	DEFMETHOD_(BOOL32, get_archetype_statistics)(ARCHETYPE_INDEX arch_index, float lod_fraction, StatType statistic, DACOM_VARIANT out_value) = 0;

	// get_archetype_bounding_box
	//
	// Returns the 3D bounding box of a particular archetype, in the order of
	// the BBOX_* indices. The level is selected as for
	// get_archetype_statistics.
	//
	DEFMETHOD_(BOOL32, get_archetype_bounding_box)(ARCHETYPE_INDEX arch_index, float lod_fraction, SINGLE* out_box) = 0;

	// get_archetype_centroid
	//
	// Returns the centroid (the average of the vertices, in object space) of
	// a particular archetype. The level is selected as for
	// get_archetype_statistics.
	//
	DEFMETHOD_(BOOL32, get_archetype_centroid)(ARCHETYPE_INDEX arch_index, float lod_fraction, Vector& out_centroid) = 0;

	// split_archetype
	//
	// Was: split an archetype along the plane with the given normal at
	// distance d from the origin. The manager no longer splits anything and
	// returns FALSE.
	//
	DEFMETHOD_(BOOL32, split_archetype)(ARCHETYPE_INDEX arch_index, const Vector& normal, float d,
										ARCHETYPE_INDEX r0, ARCHETYPE_INDEX r1,
										U32 sa_flags = SA_SPLIT_NONE,
										INSTANCE_INDEX inst_index = INVALID_INSTANCE_INDEX) = 0;

	// render_instance
	//
	// Renders the instance and, unless RF_DONT_RENDER_CHILDREN is given, the
	// instances joined to it.
	//
	// flags is a combination of the RF_* render flags:
	//
	//   RF_DONT_CULL_FRUSTUM	the instance is taken to be fully visible.
	//							Otherwise the camera decides from the bounding
	//							sphere of the instance, and an instance that is
	//							not at least partially visible is not drawn
	//							(its children still get their turn).
	//   RF_SAME_LOD			use the current level of the archetype.
	//   RF_RELATIVE_LOD		choose the level from the depth of the instance
	//							in view space, corrected for the zoom of the
	//							camera and scaled by lod_fraction.
	//   (neither)				use the most detailed level.
	//
	// A negative lod_fraction means "do not render": VS_NOT_VISIBLE is
	// returned at once.
	//
	// tr, when not NULL, is a transform applied on top of the instances'
	// own; RF_TRANSLATE_FIRST and RF_TRANSFORM_LOCAL say how it is to be
	// read. material, when not NULL, replaces the materials of the
	// archetypes.
	//
	// Returns the visibility of the instance: what the camera said, or
	// VS_NOT_VISIBLE if the archetype had no level to draw. Where the
	// visibility of a child differs, the result becomes the greater of the
	// two, but no more than VS_PARTIALLY_VISIBLE.
	//
	DEFMETHOD_(vis_state, render_instance)(ICamera* camera, INSTANCE_INDEX inst_index, float lod_fraction, U32 flags, const Transform* tr, IMaterial* material) = 0;
};

//--------------------------------------------------------------------------//
// IRenderer2
//--------------------------------------------------------------------------//

// Archetype flags (set_archetype_flags / get_archetype_flags). Only this bit
// is kept; all the manager does with it is to ask the engine for the root of
// an instance before it chooses a level with RF_RELATIVE_LOD.
const U32 RENDER_ARCH_FLAG_UNKNOWN0 = (1<<0);

#define IID_IRenderer2 DACOM_MAKE_IID("IRenderer2")
DACOM_INTERFACE(IRenderer2, IID_IRenderer2);

struct DACOM_NO_VTABLE IRenderer2 : public IRenderer
{
	// The methods taking an instance work on the archetype of that instance
	// and return GR_GENERIC if it has none. Those taking an archetype return
	// GR_GENERIC if it has no render data.

	// Number of levels of detail.
	//
	DEFMETHOD(get_instance_num_lods)(INSTANCE_INDEX inst_index, S32* out_num_lods) = 0;

	// The current level of the instance's archetype.
	//
	DEFMETHOD(get_instance_lod)(INSTANCE_INDEX inst_index, S32* out_lod) = 0;

	// Switches the instance to the given level of its archetype and, if the
	// render component of the level agrees (its answer is returned), makes
	// that level the current one. Passing the number of levels makes "none"
	// the current level; GR_GENERIC is returned all the same.
	//
	DEFMETHOD(set_instance_lod)(INSTANCE_INDEX inst_index, S32 lod) = 0;

	DEFMETHOD(get_archetype_num_lods)(ARCHETYPE_INDEX arch_index, S32* out_num_lods) = 0;
	DEFMETHOD(get_archetype_lod)(ARCHETYPE_INDEX arch_index, S32* out_lod) = 0;

	// Sets the current level, the number of levels standing for "none".
	// Nothing is told to the render components.
	//
	DEFMETHOD(set_archetype_lod)(ARCHETYPE_INDEX arch_index, S32 lod) = 0;

	// The distances between which a level is used. A level and the next one
	// share a distance: setting the range of one level moves the far distance
	// of the level before it and the near distance of the level after it.
	// Setting fails if min_distance is above max_distance.
	//
	DEFMETHOD(get_archetype_lod_range)(ARCHETYPE_INDEX arch_index, S32 lod, float* out_min_distance, float* out_max_distance) = 0;
	DEFMETHOD(set_archetype_lod_range)(ARCHETYPE_INDEX arch_index, S32 lod, float min_distance, float max_distance) = 0;
	DEFMETHOD(get_instance_lod_range)(INSTANCE_INDEX inst_index, S32 lod, float* out_min_distance, float* out_max_distance) = 0;
	DEFMETHOD(set_instance_lod_range)(INSTANCE_INDEX inst_index, S32 lod, float min_distance, float max_distance) = 0;

	// get_archetype_statistics for a given level instead of a distance. The
	// render component is handed a lod_fraction of one.
	//
	DEFMETHOD_(BOOL32, get_archetype_lod_statistics)(ARCHETYPE_INDEX arch_index, S32 lod, StatType statistic, DACOM_VARIANT out_value) = 0;

	// The archetype flags (RENDER_ARCH_FLAG_*). The manager does not look at
	// the second argument; Freelancer passes -1 when it sets the flags.
	//
	DEFMETHOD(set_archetype_flags)(ARCHETYPE_INDEX arch_index, U32 unknown, U32 flags) = 0;
	DEFMETHOD(set_instance_flags)(INSTANCE_INDEX inst_index, U32 unknown, U32 flags) = 0;
	DEFMETHOD(get_archetype_flags)(ARCHETYPE_INDEX arch_index, U32 unknown, U32* out_flags) = 0;
	DEFMETHOD(get_instance_flags)(INSTANCE_INDEX inst_index, U32 unknown, U32* out_flags) = 0;
};

#endif // IRENDERER_H
