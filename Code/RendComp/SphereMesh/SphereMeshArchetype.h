#pragma once

#ifndef SPHEREMESHARCHETYPE_H
#define SPHEREMESHARCHETYPE_H

#include <string>
#include <vector>

#include "RendComp.h"
#include "IMesh.h"		// IMatHookUp

/*
 * SphereMeshArchetype.h
 *
 * The archetype of the SphereMesh render component: what a "Sphere" directory
 * of a model file describes. A sphere has a radius and a list of materials
 * ("sides"): one for each of the six faces of the cube the sphere is
 * tessellated from, and optionally a seventh, an AtmosphereMaterial, for the
 * shell drawn around the planet.
 *
 * The address of this object is the RENDER_ARCHETYPE the component hands to
 * the RenderManager; query_archetype_interface answers with its interfaces
 * (IMatHookUp only). It is not reference counted: the component deletes it in
 * destroy_archetype.
 */

struct SphereMeshInstance;

struct SphereMeshArchetype final : public IMatHookUp
{
	// One material of the sphere.
	struct Side
	{
		Side() : has_name(false), material(NULL) {}

		std::string	material_name;	// lowercased
		bool		has_name;		// false when the file has no name for the side
		IMaterial*	material;		// reference held; NULL when the library has no such material
	};

	SphereMeshArchetype();
	~SphereMeshArchetype();

	// *** IDAComponent methods ***

	DEFMETHOD(QueryInterface)(const C8* interface_name, void** instance) override;
	DEFMETHOD_(U32, AddRef)(void) override;
	DEFMETHOD_(U32, Release)(void) override;

	// *** IMatHookUp methods ***

	// Looks every side material up in the material library again, by the CRC
	// of its name. Fails when the archetype has no library or a material is
	// missing (the others are still connected).
	DEFMETHOD(hook_up)(void) override;

	// *** Internal methods ***

	GENRESULT initialize(void);
	GENRESULT cleanup(void);

	// Reads the "Sphere" directory of the file system and connects the
	// materials. Fails when there is no such directory. Of the services only
	// the material library is used.
	GENRESULT load(IFileSystem* filesys, IRenderPipeline8B* renderpipeline, IVertexBufferManager* vbuffermanager, IMaterialLibrary* material_library);

	// Not implemented for spheres: both fail without producing an archetype.
	GENRESULT clone(SphereMeshArchetype** out_archetype);
	GENRESULT split(const Vector& plane_normal, float plane_d, U32 split_flags, SphereMeshArchetype** out_archetype_0, SphereMeshArchetype** out_archetype_1) const;

	GENRESULT create_instance(INSTANCE_INDEX inst_index, SphereMeshInstance** out_instance);

	// The bounds take in the atmosphere shell. Without a radius (nothing
	// loaded) the box is empty and the call fails.
	GENRESULT get_bounding_box(float* out_box);
	GENRESULT get_bounding_sphere(Vector* out_center, float* out_radius);
	GENRESULT get_centroid(Vector* out_centroid);

	// The tessellation depends on the view, so there is nothing to count.
	U32 get_num_mesh_faces(void);
	U32 get_num_mesh_vertices(void);

	std::vector<Side>			sides;				// "Sides" entries: "M0", "M1", ...
	float						radius;				// "Radius"; negative while nothing is loaded
	float						atmosphere_scale;	// atmosphere radius / radius; 1 without an atmosphere
	COMPTR<IMaterialLibrary>	material_library;
};

#endif // SPHEREMESHARCHETYPE_H
