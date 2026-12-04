#pragma once

#ifndef SPHEREMESHINSTANCE_H
#define SPHEREMESHINSTANCE_H

#include <list>
#include <vector>

#include "RendComp.h"
#include "IMesh.h"				// IMatHookUp
#include "ISphereMesh.h"
#include "SphereFaceGroup.h"

/*
 * SphereMeshInstance.h
 *
 * An instance of the SphereMesh render component: one planet in the scene.
 *
 * The instance holds a copy of the side materials of its archetype (they can
 * be replaced per instance through ISphereMesh) and the vertices of one cube
 * face tessellated onto the sphere, at a level that follows the size of the
 * planet on screen. Drawing turns that patch onto each face of the cube that
 * can be seen and then, when the archetype has one, does the same for the
 * atmosphere shell.
 *
 * SphereMesh::query_instance_interface answers with the interfaces of this
 * object: ISphereMesh (the first vtable, as in the shipped DLL) and
 * IMatHookUp. It is not reference counted; the component owns it.
 */

struct SphereMeshArchetype;

struct SphereMeshInstance final : public ISphereMesh, public IMatHookUp
{
	SphereMeshInstance();
	~SphereMeshInstance();

	// *** IDAComponent methods ***

	DEFMETHOD(QueryInterface)(const C8* interface_name, void** instance) override;
	DEFMETHOD_(U32, AddRef)(void) override;
	DEFMETHOD_(U32, Release)(void) override;

	// *** ISphereMesh methods ***

	DEFMETHOD(set_pixel_error)(float pixel_error) override;
	DEFMETHOD(get_pixel_error)(float* out_pixel_error) override;
	DEFMETHOD(unknown5)(U32 value) override;
	DEFMETHOD(unknown6)(U32 value) override;
	DEFMETHOD(set_max_tessellation_level)(S32 level) override;
	DEFMETHOD(get_max_tessellation_level)(S32* out_level) override;
	DEFMETHOD(set_radius)(float radius) override;
	DEFMETHOD(get_radius)(float* out_radius) override;
	DEFMETHOD(set_num_sides)(U32 num_sides) override;
	DEFMETHOD(get_num_sides)(U32* out_num_sides) override;
	DEFMETHOD(set_side_material)(U32 side, IMaterial* material) override;
	DEFMETHOD(get_side_material)(U32 side, IMaterial** out_material) override;

	// *** IMatHookUp methods ***

	// Has the archetype look its materials up again and takes them over,
	// dropping any material set through set_side_material.
	DEFMETHOD(hook_up)(void) override;

	// *** Internal methods ***

	// Makes this an instance of the archetype (NULL for none), with the
	// materials of the archetype and the default tessellation settings.
	GENRESULT initialize(SphereMeshArchetype* archetype, INSTANCE_INDEX inst_index);
	GENRESULT cleanup(void);

	// Draws the sphere as the camera sees it. material_override, when not
	// NULL, is used for every side and the atmosphere is left out. transform
	// has no effect on what is drawn (see the function). Returns false when
	// there is nothing to draw.
	bool render(ICamera* camera, const Transform* transform, IMaterial* material_override);

protected:

	enum
	{
		SMI_TESSELLATED	= 0x01,		// the vertex arrays hold a tessellation
		SMI_DIRTY		= 0x02		// tessellate again whatever the level
	};

	typedef std::list<SphereFaceGroup> FACEGROUP_LIST;

	// The side with the given number, NULL when there is none.
	SphereFaceGroup* find_side(U32 side);

	// Picks the tessellation level for a surface error of 'error' world units
	// and tessellates again when the level changed or the instance is dirty.
	void update_tessellation(float error);

	// Sends one side through a material.
	void draw_side(IMaterial* material, MaterialContext* context, const SphereFaceGroup& geometry);

	U32						flags;				// SMI_*
	float					radius;				// radius the sphere is tessellated with
	SphereMeshArchetype*	archetype;
	INSTANCE_INDEX			inst_index;
	float					pixel_error;		// see ISphereMesh::set_pixel_error
	S32						min_level;
	S32						max_level;
	U32						unknown24;			// set to zero by initialize, never read
	S32						current_level;		// level of the tessellation held, -1 for none
	FACEGROUP_LIST			facegroups;			// one for each side of the archetype

	// The tessellated patch: points, normals and one set of texture
	// coordinates, as the vertex buffer manager and the materials take them.
	VertexBufferDesc		vertices;
	std::vector<Vector>		points;
	std::vector<Vector>		normals;
	std::vector<float>		texture_coords;		// two floats a vertex

	bool					has_atmosphere;		// the archetype has more than six sides
};

#endif // SPHEREMESHINSTANCE_H
