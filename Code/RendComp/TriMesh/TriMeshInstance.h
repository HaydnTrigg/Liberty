#pragma once

#ifndef TRIMESHINSTANCE_H
#define TRIMESHINSTANCE_H

#include "TriMeshArchetype.h"

/*
 * TriMeshInstance.h
 *
 * An instance of a TriMesh archetype: what the TriMesh render component keeps
 * for an engine instance that draws a triangle mesh.
 *
 * Other modules reach it through IRenderComponent::query_instance_interface
 * only. Its IMesh and IMatHookUp are the ones of the archetype it draws;
 * ITriMeshAnim plays the archetype's texture coordinate animation, for which
 * an instance of an animated archetype has UV0s of its own. Like the
 * archetype it is not reference counted.
 *
 * Ported from the shipped rendcomp.dll (dalibs Src/RendComp/TriMesh/
 * TriMeshInstance.h; an older version is in the Conquest tree).
 */

struct ICamera;

// IMaterial::render flags the component uses besides the ones IMaterial.h
// names.
#define TM_RF_DONT_CLIP		0x0002	// IM_RF_DONT_CLIP in the older DA headers
#define TM_RF_NO_VB			0x0080	// the vertices are not put in a vertex buffer first

struct TriMeshInstance final : public IMesh, public IMatHookUp, public ITriMeshAnim
{
	TriMeshInstance();
	~TriMeshInstance();

	// *** IDAComponent methods ***

	// No reference is added: the interfaces live as long as the instance.
	DEFMETHOD(QueryInterface)(const C8* interface_name, void** instance) override;
	DEFMETHOD_(U32, AddRef)(void) override;
	DEFMETHOD_(U32, Release)(void) override;

	// *** IMesh methods ***

	DEFMETHOD(initialize)(void) override;
	DEFMETHOD(verify)(void) override;
	DEFMETHOD(optimize)(IM_OPTIMIZE_FLAG_BIT operations_mask) override;
	DEFMETHOD(acquire_unique)(U32 flags) override;
	DEFMETHOD(release_unique)(void) override;
	DEFMETHOD(get_num_facegroups)(U32* out_num_facegroups) override;
	DEFMETHOD(lock_facegroup)(U32 facegroup_num, IM_LOCK_MODE lock_mode) override;
	DEFMETHOD(unlock_facegroup)(void) override;
	DEFMETHOD(add_facegroup)(D3DPRIMITIVETYPE primitive_type) override;
	DEFMETHOD(remove_facegroup)(U32 facegroup_num) override;
	DEFMETHOD(get_facegroup_primitive_type)(D3DPRIMITIVETYPE* out_primitive_type) override;
	DEFMETHOD(get_facegroup_material)(IMaterial** out_material) override;
	DEFMETHOD(set_facegroup_material)(IMaterial* material) override;
	DEFMETHOD(get_facegroup_material_context)(void** out_extended_context) override;
	DEFMETHOD(set_facegroup_material_context)(void* extended_context) override;
	DEFMETHOD(lock_facegroup_data)(IM_ELEMENT element_mask) override;
	DEFMETHOD(unlock_facegroup_data)(void) override;
	DEFMETHOD(lock_facegroup_indices)(IM_ELEMENT element_mask) override;
	DEFMETHOD(unlock_facegroup_indices)(void) override;
	DEFMETHOD(get_facegroup_data)(IM_ELEMENT element_bit, void const** out_data, U32* out_stride, U32* out_size, U32* out_count) override;
	DEFMETHOD(set_facegroup_data)(IM_ELEMENT element_bit, const void* data, U32 stride, U32 size, U32 count) override;
	DEFMETHOD(get_facegroup_indices)(IM_ELEMENT element_bit, U16 const** out_indices, U32* out_count) override;
	DEFMETHOD(set_facegroup_indices)(IM_ELEMENT element_bit, const U16* indices, U32 count) override;
	DEFMETHOD(get_facegroup_indices_count)(IM_INDEX_TYPE index_type, U32* out_num_indices) override;
	DEFMETHOD(set_facegroup_indices_count)(IM_INDEX_TYPE index_type, U32 num_indices) override;
	DEFMETHOD(add_elements)(IM_ELEMENT element_bits) override;
	DEFMETHOD(remove_elements)(IM_ELEMENT element_bits) override;

	// *** IMatHookUp methods ***

	DEFMETHOD(hook_up)(void) override;

	// *** ITriMeshAnim methods ***

	void update(float dt) override;

	// *** Used by the TriMesh component ***

	GENRESULT initialize(TriMeshArchetype* loaded_archetype, INSTANCE_INDEX inst_index);
	GENRESULT cleanup(void);

	// Draws the mesh where the engine has the instance, seen through the
	// camera. rf_flags are IMaterial::render flags. material, when not NULL, is
	// used in place of the materials of the face groups.
	bool render(ICamera* camera, U32 rf_flags, const Transform* transform, IMaterial* material);

	TriMeshArchetype*		loaded_archetype;
	TriMeshArchetype*		current_archetype;	// may or may not be the same as loaded_archetype

	VertexBufferItemDesc*	uv0s;				// the animated UV0s, when the archetype has an animation
	float					uv0_time;			// where the animation is, in seconds

	INSTANCE_INDEX			inst_index;
};

#endif // TRIMESHINSTANCE_H
