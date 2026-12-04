#pragma once

#ifndef DEFORMABLE_H
#define DEFORMABLE_H

#include "Deformable2.h"
#include "IDeformable.h"

#include <EngBase/IEngineComponent.h>
#include <EngBase/SysConsumerDesc.h>

/*
 * Deformable.h
 *
 * The DACOM "Deformable" component: IDeformable for the application and
 * IEngineComponent for the engine that aggregates it (it is listed in the
 * [Engine] section of the DACOM profile). An aggregate DACOM component (the
 * IDAComponent plumbing is supplied by the DAComponentAggregate<> wrapper);
 * the registration hooks are Register_/Shutdown_Deformable in Deformable.cpp.
 *
 * A deformable handle is a DeformableObject. As an engine component the
 * library has no archetypes and no instances of its own: the bones are plain
 * engine instances, and all it wants from the engine is to be told about them
 * while it instances a skeleton.
 *
 * The component reads "DeformRate" from the [Deformable] section of the DACOM
 * profile: how often per second a deformable skins its vertices again
 * (0, the default: every time it is rendered).
 */

#define CLSID_Deformable "Deformable"	// Class name used for registration and for the ini section

struct Deformable : public IDeformable, public IEngineComponent
{
	BEGIN_DACOM_MAP_INBOUND(Deformable)
	DACOM_INTERFACE_ENTRY(IDeformable)
	DACOM_INTERFACE_ENTRY(IEngineComponent)
	DACOM_INTERFACE_ENTRY2(IID_IDeformable, IDeformable)
	DACOM_INTERFACE_ENTRY2(IID_IEngineComponent, IEngineComponent)
	DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent, IAggregateComponent)
	END_DACOM_MAP()

	Deformable(void);
	~Deformable(void);

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(SYSCONSUMERDESC* desc);

	// Releases the references to the system's components. (The engine's are
	// peers.)
	void close(void);

	// *** IAggregateComponent methods ***

	DEFMETHOD(Initialize)(void) override;

	// *** IEngineComponent methods ***

	DEFMETHOD_(BOOL32, create_archetype)(ARCHETYPE_INDEX arch_index, IFileSystem* filesys) override;
	DEFMETHOD_(void, duplicate_archetype)(ARCHETYPE_INDEX new_arch_index, ARCHETYPE_INDEX old_arch_index) override;
	DEFMETHOD_(void, destroy_archetype)(ARCHETYPE_INDEX arch_index) override;
	DEFMETHOD(query_archetype_interface)(ARCHETYPE_INDEX arch_index, const char* iid, IDAComponent** out_iif) override;
	DEFMETHOD_(BOOL32, create_instance)(INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index) override;
	DEFMETHOD_(void, destroy_instance)(INSTANCE_INDEX inst_index) override;
	DEFMETHOD_(void, update_instance)(INSTANCE_INDEX inst_index, SINGLE dt) override;
	DEFMETHOD(query_instance_interface)(INSTANCE_INDEX inst_index, const char* iid, IDAComponent** out_iif) override;
	DEFMETHOD_(void, update)(SINGLE dt) override;

	// *** IDeformable methods ***

	DEFMETHOD(create)(HANDLE& dh, const DeformDesc& desc, Animation::IEventHandler* callback = NULL, void* user_data = NULL, IEngineInstance* user_instance = NULL) override;
	DEFMETHOD(create)(HANDLE& dh, IFileSystem* mesh_parent, const char* mesh_name, IFileSystem* skeleton_parent, Animation::IEventHandler* callback = NULL, void* user_data = NULL, IEngineInstance* user_instance = NULL) override;
	DEFMETHOD(create)(HANDLE& dh, DeformDesc& desc, Animation::IEventHandler* callback = NULL, void* user_data = NULL, IEngineInstance* user_instance = NULL) override;
	DEFMETHOD(destroy)(HANDLE dh) override;

	DEFMETHOD(start_motion)(HANDLE dh, SCRIPT_INST& inst, SCRIPT_SET_ARCH script_set, const char* script_name,
							float start_time, float transition_duration, float time_scale = 1.0f, float weight = 1.0f,
							unsigned int flags = Animation::FORWARD, float heading = -1.0f, void* user_data = NULL) override;
	DEFMETHOD(start_motion_locked)(HANDLE dh, SCRIPT_INST& inst, SCRIPT_SET_ARCH set, const char* script_name,
									float start_time, float transition_duration, float time_scale, float weight,
									unsigned int flags, float heading, INSTANCE_INDEX locked_bone) override;
	DEFMETHOD(stop_motion)(HANDLE dh) override;
	DEFMETHOD(stop_single_motion)(HANDLE dh, const SCRIPT_INST inst) override;
	DEFMETHOD(start_aim)(HANDLE dh, HANDLE& aim_handle, const AimDesc& desc, float transition_duration) override;
	DEFMETHOD(end_aim)(HANDLE dh, HANDLE aim_handle) override;

	DEFMETHOD(pause)(HANDLE dh) override;
	DEFMETHOD(resume)(HANDLE dh) override;
	DEFMETHOD(update)(HANDLE dh, float dt, const int* mesh_index) override;
	DEFMETHOD(render)(HANDLE dh, struct ICamera* camera, const int* mesh_index, struct IMaterial* material, vis_state& vis, U32 flags) override;
	DEFMETHOD(render_alpha)(HANDLE dh, struct ICamera* camera, const int* mesh_index, U8 alpha) override;
	DEFMETHOD(get_root)(HANDLE dh, INSTANCE_INDEX& index) const override;
	DEFMETHOD(set_position)(HANDLE dh, const Vector& p) override;
	DEFMETHOD(set_orientation)(HANDLE dh, const Matrix& R) override;
	DEFMETHOD(set_heading_axis)(HANDLE dh, Axis ax) override;
	DEFMETHOD(set_up_axis)(HANDLE dh, Axis ax) override;
	DEFMETHOD(get_heading_quat)(HANDLE dh, Quaternion& q) const override;
	DEFMETHOD(set_floor_height)(HANDLE dh, float height) override;
	DEFMETHOD(visible_rect)(HANDLE dh, BOOL32& vis, RECT& rect, struct ICamera* camera) override;
	DEFMETHOD(get_num_active_scripts)(HANDLE dh, U32& num_active_scripts) const override;
	DEFMETHOD(describe_active_scripts)(HANDLE dh, ActiveScriptDesc* desc) const override;
	DEFMETHOD(get_num_bones)(HANDLE dh, U32& num_bones) const override;
	DEFMETHOD(intersect_ray)(HANDLE dh, BOOL32& hit, Vector& intersection, Vector& normal, const Vector& origin, const Vector& direction, int& num_bones_hit, INSTANCE_INDEX* bones_hit, const int* mesh_index) const override;
	DEFMETHOD(get_DeformableObject)(HANDLE dh, const DeformableObject*& do_ptr) const override;
	DEFMETHOD(get_num_hardpoints)(HANDLE dh, U32& num_hardpoints) const override;
	DEFMETHOD(get_hardpoints)(HANDLE dh, const HardpointDesc*& hardpoints) const override;
	DEFMETHOD(get_bone_indices)(HANDLE dh, INSTANCE_INDEX* bone_indices, int array_length) const override;
	DEFMETHOD(get_face_vertex_counts)(HANDLE dh, const int* mesh_index, int** faces, int** vertices) const override;
	DEFMETHOD(get_floor_height)(HANDLE dh, float& height) const override;
	DEFMETHOD(enumerate_hardpoints)(HANDLE dh, DEFORM_HARDPOINT_CALLBACK callback, void* context) override;
	DEFMETHOD(get_statistics)(HANDLE dh, DeformableStatistics* stats) const override;
	DEFMETHOD(get_bounding_sphere)(HANDLE dh, float* radius, Vector* center) const override;
};

#endif // DEFORMABLE_H
