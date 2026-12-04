#pragma once

#ifndef IDEFORMABLE_H
#define IDEFORMABLE_H

#include <DACOM.h>

#include <x86math/3dMath.h>		// Vector, Matrix, Quaternion
#include <EngBase/IEngine.h>	// INSTANCE_INDEX, IEngineInstance
#include <EngBase/IAnim.h>		// SCRIPT_INST, SCRIPT_SET_ARCH, Animation::IEventHandler
#include <RendComp/ICamera.h>	// vis_state

/*
 * IDeformable.h
 *
 * The interface of the "Deformable" engine component (deformable2.dll):
 * skinned meshes - the characters - built from parts (body, head, hands),
 * each a skeleton of engine instances with the levels of detail of its mesh.
 * The engine aggregates the component, so the interface is queried off the
 * engine.
 *
 * Ported from Conquest's <IDeformable.h> and reconciled against the vtable of
 * the shipped deformable2.dll. Against the Conquest interface: a part is
 * described by its file and its levels of detail, and create() reports what
 * it loaded, which is why a third create() takes the description by non-const
 * reference; render() takes the material and the flags of
 * IRenderer::render_instance and returns the visibility; the surface pixel
 * error methods (patches) are gone, and four methods follow
 * get_face_vertex_counts.
 *
 * A good half of the methods is not implemented by the shipped component and
 * returns GR_GENERIC without touching its arguments; they are marked below.
 */

struct IFileSystem;
struct IMaterial;

//--------------------------------------------------------------------------//
// Creation
//--------------------------------------------------------------------------//

// One level of detail of a part.
struct DeformPartMeshDesc
{
	IFileSystem*	mesh_parent;	// with mesh_name: the file of the part, when DeformPartDesc::file_name is NULL
	const char*		mesh_name;
	float			lod_fraction;	// filled in by create(): the "Fractions" entry of a "MultiLevel" part, 1 otherwise
};

// DeformPartDesc::flags
#define DPD_SKIP_HIGH_LODS		0x0001	// load the first level of detail only
#define DPD_SKIP_FIRST_LOD		0x0002	// leave out the first level of detail

struct DeformPartDesc
{
	int					num_meshes;			// in: the most levels to load (the length of meshes); out: how many were loaded
	DeformPartMeshDesc*	meshes;
	IFileSystem*		skeleton_parent;	// not used
	const char*			file_name;			// the file of the part, opened through DACOM; NULL: meshes[0] names it
	U32					flags;				// DPD_*
	U32					num_dynamic_lods;	// that many of the first levels follow the bones; the others stay in the pose they were loaded in
};

struct DeformDesc
{
	int				num_parts;
	DeformPartDesc*	parts;
};

//--------------------------------------------------------------------------//
// Queries
//--------------------------------------------------------------------------//

struct ActiveScriptDesc
{
	SCRIPT_INST	instance;
};

struct DeformableStatistics
{
	U32	num_parts;
	U32	min_lod;				// the most detailed level of detail a part is set to
	U32	num_vertices;			// of the meshes in use
	U32	num_indices;
	U32	num_points;
	U32	num_skinned_points;		// what the last update of the vertices had to skin ...
	U32	num_bones;
	U32	num_skinned_bones;		// ... and for how many bones
	U32	num_rendered;			// face groups the last render moved the texture coordinates of (the eyes)
};

// The hardpoints of a deformable are those of its bones.
typedef void (__cdecl* DEFORM_HARDPOINT_CALLBACK)(INSTANCE_INDEX bone, const char* hardpoint_name, void* context);

//--------------------------------------------------------------------------//
// Aiming
//--------------------------------------------------------------------------//

//
// Set position and/or orientation independently.
//
struct AimDesc
{
// "name" is for user reference only; it is completely ignored by DeformableObject code.
	const char*		name;

// root of aim motion, e.g. shoulder or neck, NOT root of skeleton.
	INSTANCE_INDEX	root;
	INSTANCE_INDEX	end_effector;

	enum
	{
	// For single-joint aiming, use POINT or DIRECTION, then
	// specify which local axis should point in that direction.
	// Local axes vary by skeleton, so may require some trial and error.
		AD_POINT			= 0x01,		// treat target as point.
		AD_DIRECTION		= 0x02,		// treat target as direction vector.
		AD_AIM_I			= 0x04,		// orient end effector's i-vector toward point.
		AD_AIM_J			= 0x08,		// orient end effector's j-vector toward point.
		AD_AIM_K			= 0x10,		// orient end effector's k-vector toward point.

	// For multi-joint positioning/aiming, you've got to come up with the position/orientation
	// on the app side.
		AD_EE_POS			= 0x20,
		AD_EE_ORIENT		= 0x40,

	// Joint limits are enforced by default. You can disable them with the following flag.
		AD_IGNORE_LIMITS	= 0x80,

	// Utilize the overlay flag of the anim system
		AD_OVERLAY			= 0x100
	};

	U32				flags;

// The aim keeps these two references and reads the target through them for
// as long as it runs: what they refer to has to outlive the aim.
	const Vector&	target;
	const Matrix&	R;

	float			damping_factor;
	int				num_locked_children;
	INSTANCE_INDEX	locked_children[16];

	AimDesc(const char* _name, INSTANCE_INDEX _root, INSTANCE_INDEX _end_eff, const Vector* _target_pos, const Matrix* _target_R) : target(*_target_pos), R(*_target_R)
	{
		name = _name;
		root = _root;
		end_effector = _end_eff;
		damping_factor = 1.0;
		num_locked_children = 0;
	}

	void set_damping(float damp)
	{
		damping_factor = damp;
	}

// Specify child object that won't move relative to its parent.
	void lock_child(INSTANCE_INDEX child)
	{
		locked_children[num_locked_children++] = child;
	}
};

//--------------------------------------------------------------------------//
// IDeformable
//--------------------------------------------------------------------------//

#define IID_IDeformable DACOM_MAKE_IID("IDeformable")
DACOM_INTERFACE(IDeformable, IID_IDeformable);

struct DACOM_NO_VTABLE IDeformable : public IDAComponent
{
	typedef enum {POS_X, NEG_X, POS_Y, NEG_Y, POS_Z, NEG_Z} Axis;

// The create() of the Conquest interface. Does what the general create()
// below does, writing into 'desc' all the same.
	DEFMETHOD(create)		(
							HANDLE& dh,									// resulting deformable handle.
							const struct DeformDesc& desc,				// creation description
							Animation::IEventHandler* callback = NULL,	// optional event callback.
							void* user_data = NULL,						// optional user data passed into callback.
							IEngineInstance* user_instance = NULL		// option user instance for skeleton root.
							) = 0;

// Simple create() for simple deformables, i.e. single part, single mesh.
// Not implemented.
	DEFMETHOD(create)		(
							HANDLE& dh,									// resulting Deformable handle.
							IFileSystem* mesh_parent,					// parent IFileSystem where mesh is located.
							const char* mesh_name,						// name of mesh file (DFM).
							IFileSystem* skeleton_parent,				// parent file system where skeleton CMP is located.
							Animation::IEventHandler* callback = NULL,	// optional event callback.
							void* user_data = NULL,						// optional user data passed to callback.
							IEngineInstance* user_instance = NULL		// optional IEngineInstance for skeleton root.
							) = 0;

// General create() for complicated deformables, i.e. multiple parts and/or
// multiple meshes per part. Writes the number of levels of detail it loaded
// and their lod fractions into 'desc'. GR_INVALID_PARMS for a description
// without parts; 'user_instance' is not used.
	DEFMETHOD(create)		(
							HANDLE& dh,
							struct DeformDesc& desc,
							Animation::IEventHandler* callback = NULL,
							void* user_data = NULL,
							IEngineInstance* user_instance = NULL
							) = 0;

	DEFMETHOD(destroy)		(HANDLE dh) = 0;

	DEFMETHOD(start_motion)	(
							HANDLE dh,

						// return parameter. Fills in the SCRIPT_INST of the motion
							SCRIPT_INST& inst,

						// animation script set & name.
							SCRIPT_SET_ARCH script_set, const char* script_name,

						// start_time: Animation::BEGIN, Animation::CUR, Animation::END, or positive number
						// indicating time from beginning of motion.
							float start_time,

						// transition_duration: length of transition from previous motion/pose to new motion.
							float transition_duration,

						// time_scale: scalar applied to time passage for this motion.
							float time_scale = 1.0f,

						// weight: scalar applied to motion's effect on objects/joints.
							float weight = 1.0f,

						// flags: can be any valid combination of Animation flags. See AnimTypes.h.
							unsigned int flags = Animation::FORWARD,

						// heading: start heading for motion. MUST BE POSITIVE, 0 <= heading <= 2PI.
						// negative number means use current heading.
							float heading = -1.0f,

						//per motion user data that will overide this->user_data
							void* user_data = NULL
							) = 0;

	DEFMETHOD(start_motion_locked)	(	HANDLE dh,
										SCRIPT_INST& inst, // return parameter.
										SCRIPT_SET_ARCH set, const char* script_name,
										float start_time,
										float transition_duration,
										float time_scale,
										float weight,
										unsigned int flags,
										float heading,
										INSTANCE_INDEX locked_bone) = 0;

	DEFMETHOD(stop_motion)	(HANDLE dh) = 0;
	DEFMETHOD(stop_single_motion)	(HANDLE dh, const SCRIPT_INST inst) = 0;

// Start IK aim. aim_handle is return parameter.
	DEFMETHOD(start_aim)	(HANDLE dh, HANDLE& aim_handle, const struct AimDesc& desc, float transition_duration) = 0;

// stop IK aim, using handles of deformable & aim.
	DEFMETHOD(end_aim)		(HANDLE dh, HANDLE aim_handle) = 0;

// Not implemented.
	DEFMETHOD(pause)		(HANDLE dh) = 0;
	DEFMETHOD(resume)		(HANDLE dh) = 0;

// mesh_index: the level of detail to use for every part; a part whose index
// is out of range is not drawn.
	DEFMETHOD(update)		(HANDLE dh, float dt, const int* mesh_index) = 0;

// Draws the parts with their own materials and, through the renderer, what
// is attached to the bones with 'material' and 'flags' (RF_*). 'vis' is the
// visibility of the whole; mesh_index is not used, the levels are those of
// the last update().
	DEFMETHOD(render)		(HANDLE dh, struct ICamera* camera, const int* mesh_index, struct IMaterial* material, vis_state& vis, U32 flags) = 0;

// Not implemented.
	DEFMETHOD(render_alpha)	(HANDLE dh, struct ICamera* camera, const int* mesh_index, U8 alpha) = 0;

	DEFMETHOD(get_root)		(HANDLE dh, INSTANCE_INDEX& index) const = 0;

	DEFMETHOD(set_position)		(HANDLE dh, const Vector& p) = 0;
	DEFMETHOD(set_orientation)	(HANDLE dh, const Matrix& R) = 0;

// Not implemented: a deformable stands on the x-z plane and looks along k.
	DEFMETHOD(set_heading_axis)	(HANDLE dh, Axis ax) = 0;
	DEFMETHOD(set_up_axis)		(HANDLE dh, Axis ax) = 0;

// returns a quaternion representing the deformable's heading angle about the up axis.
// Not implemented.
	DEFMETHOD(get_heading_quat)	(HANDLE dh, Quaternion& q) const = 0;

	DEFMETHOD(set_floor_height)	(HANDLE dh, float height) = 0;

// Not implemented.
	DEFMETHOD(visible_rect)		(HANDLE dh, BOOL32& vis, RECT& rect, struct ICamera* camera) = 0;

	DEFMETHOD(get_num_active_scripts)	(HANDLE dh, U32& num_active_scripts) const = 0;

// Fills in user-owned array of ActiveScriptDesc structs. Use get_num_active_scripts() immediately before
// calling to make sure your array is long enough.
	DEFMETHOD(describe_active_scripts)	(HANDLE dh, struct ActiveScriptDesc* desc) const = 0;

// Not implemented.
	DEFMETHOD(get_num_bones)	(HANDLE dh, U32& num_bones) const = 0;

// Not implemented.
	DEFMETHOD(intersect_ray)	(
								HANDLE dh,
								BOOL32& hit,				// TRUE if ray intersects deformable, FALSE if not.
								Vector& intersection,		// point of intersection, if any.
								Vector& normal,				// surface normal at intersection.

								const Vector& origin,		// ray origin.
								const Vector& direction,	// ray direction.

								int& num_bones_hit,			// number of bones hit.
								INSTANCE_INDEX* bones_hit,	// list of bones hit. Can be NULL, but if not, list
															// must be long enough to hold number of bones hit by ray,
															// use get_num_bones().

								const int* mesh_index		// list of integer indices of mesh to test for each part,
															// just like update() & render().
								) const = 0;

// Gives you a const pointer to an IDeformable-owned DeformableObject struct. Modify at your own risk.
// Not implemented.
	DEFMETHOD(get_DeformableObject)	(HANDLE dh, const struct DeformableObject*& do_ptr) const = 0;

// Not implemented; see enumerate_hardpoints.
	DEFMETHOD(get_num_hardpoints)	(HANDLE dh, U32& num_hardpoints) const = 0;
	DEFMETHOD(get_hardpoints)		(HANDLE dh, const struct HardpointDesc*& hardpoints) const = 0;

//
// Fills in list of bone indices. Stops at array_length. Use get_num_bones() to make sure the array is long enough.
// Not implemented.
//
	DEFMETHOD(get_bone_indices)		(HANDLE dh, INSTANCE_INDEX* bone_indices, int array_length) const = 0;

// get number of faces and vertices last rendered
// Not implemented; see get_statistics.
	DEFMETHOD(get_face_vertex_counts)	(HANDLE dh, const int* mesh_index, int** faces, int** vertices) const = 0;

	DEFMETHOD(get_floor_height)		(HANDLE dh, float& height) const = 0;

// Calls 'callback' for every hardpoint of every bone, part by part and bone
// by bone.
	DEFMETHOD(enumerate_hardpoints)	(HANDLE dh, DEFORM_HARDPOINT_CALLBACK callback, void* context) = 0;

// GR_GENERIC for a deformable without parts.
	DEFMETHOD(get_statistics)		(HANDLE dh, struct DeformableStatistics* stats) const = 0;

// A sphere around all the parts in world space, as they were loaded (the
// pose is not taken into account). GR_GENERIC, with nothing written, when
// there is none.
	DEFMETHOD(get_bounding_sphere)	(HANDLE dh, float* radius, Vector* center) const = 0;
};

#endif // IDEFORMABLE_H
