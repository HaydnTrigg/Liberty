#pragma once

#ifndef ISPHEREMESH_H
#define ISPHEREMESH_H

#include <DACOM.h>

/*
 * ISphereMesh.h
 *
 * The interface of a SphereMesh instance (a planet), as rendcomp.dll hands it
 * out through IEngine::query_instance_interface.
 *
 * There is no older header for it: the slot order, the calling convention and
 * the argument sizes are those of the vtable in the shipped rendcomp.dll, the
 * names describe what each method does there. Freelancer.exe uses
 * set_pixel_error and set_max_tessellation_level for its detail setting.
 *
 * The interface is not reference counted: AddRef and Release do nothing and
 * QueryInterface does not add a reference. The pointer stays valid until the
 * engine instance is destroyed.
 */

struct IMaterial;

#define IID_ISphereMesh DACOM_MAKE_IID("ISphereMesh")
DACOM_INTERFACE(ISphereMesh, IID_ISphereMesh);

struct DACOM_NO_VTABLE ISphereMesh : public IDAComponent
{
	// How far the tessellated surface may be from the true sphere, in pixels on
	// screen. The tessellation level is chosen from it each time the sphere is
	// drawn. Starts at 1.5.
	DEFMETHOD(set_pixel_error)(float pixel_error) = 0;
	DEFMETHOD(get_pixel_error)(float* out_pixel_error) = 0;

	// Two slots that do nothing and succeed. Each takes one 32-bit argument;
	// where they sit, they would be the setter and the getter of the lowest
	// tessellation level (which is fixed at 3).
	DEFMETHOD(unknown5)(U32 value) = 0;
	DEFMETHOD(unknown6)(U32 value) = 0;

	// The highest tessellation level the sphere is drawn with. A side of the
	// cube the sphere is made from has 2^(level + 1) triangles. Starts at 9.
	DEFMETHOD(set_max_tessellation_level)(S32 level) = 0;
	DEFMETHOD(get_max_tessellation_level)(S32* out_level) = 0;

	// Radius the sphere is tessellated with. Starts as the radius of the
	// archetype, which stays the one the bounding sphere and the culling of
	// the sides use.
	DEFMETHOD(set_radius)(float radius) = 0;
	DEFMETHOD(get_radius)(float* out_radius) = 0;

	// The sides are the materials of the archetype ("Sides" in the sphere
	// file); their number cannot be changed: the setter fails with GR_GENERIC.
	DEFMETHOD(set_num_sides)(U32 num_sides) = 0;
	DEFMETHOD(get_num_sides)(U32* out_num_sides) = 0;

	// Material of one side. Both fail with GR_GENERIC when there is no such
	// side; the getter adds a reference for the caller.
	DEFMETHOD(set_side_material)(U32 side, IMaterial* material) = 0;
	DEFMETHOD(get_side_material)(U32 side, IMaterial** out_material) = 0;
};

#endif // ISPHEREMESH_H
