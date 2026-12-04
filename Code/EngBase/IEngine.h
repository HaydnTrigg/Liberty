#pragma once

#ifndef IENGINE_H
#define IENGINE_H

#include <cstdint>

#include <DACOM.h>

#include <x86math/3dMath.h>		// Vector, Matrix, Transform

#include "JointInfo.h"

/*
 * IEngine.h
 *
 * The DACOM game engine: IEngine and IEngine2 as the Engine component of
 * engbase.dll implements them, and IEngineInstance, the interface of the
 * object that keeps the state of an instance.
 *
 * Conquest's <Engine.h> and <Engine2.h>. Against the Conquest interfaces:
 *  - archetypes and parts are named by a PartName, the name together with its
 *    CRC; get_archetype_name and get_instance_part_name return one by value;
 *  - render_instance is gone;
 *  - the callback of the archetype enumerations is handed the joint
 *    information as well (what IEngine2::enumerate_archetype_joints2 did);
 *  - instances have no velocities any more: IEngineInstance has lost its four
 *    velocity methods and those of the engine do nothing. Instead an instance
 *    handler keeps a word of flags for its instance and is told when a joint
 *    has moved it;
 *  - IEngine2 extends IEngine (one object answers to both names) and has
 *    other methods.
 *
 * The other side of these interfaces is the game's own machine code: the
 * order of the methods, their calling conventions and the layout of the
 * structures are what the shipped engbase.dll has.
 */

struct IFileSystem;
struct IEngineComponent;

// The engine hands out the addresses of its own objects as indices, so they
// are as wide as a pointer. They are opaque to its clients; only the invalid
// value means something.
//
typedef intptr_t ARCHETYPE_INDEX;	// ARCHETYPE_INDEX = index to created archetype
typedef intptr_t INSTANCE_INDEX;	// INSTANCE_INDEX  = index to created instance
typedef INSTANCE_INDEX JOINT_INDEX;	// JOINT_INDEX  = index to created instance

#define INVALID_ARCHETYPE_INDEX ((ARCHETYPE_INDEX)-1)
#define INVALID_INSTANCE_INDEX  ((INSTANCE_INDEX)-1)
#define INVALID_JOINT_INDEX		((JOINT_INDEX)(INVALID_INSTANCE_INDEX))

//

// PartName
//
// The name of an archetype, of a part of a compound or of a hardpoint,
// together with the CRC of the name. The engine finds things by the CRC; a
// CRC of zero stands for "no name". Methods that take a PartName can be
// called with a plain string.
//
// A PartName only points at its string and is good for as long as the string
// is. The string of one the engine returns belongs to the engine.
//
struct PartName
{
	const C8 *name;
	U32 crc;

	PartName( const C8 *_name )
	{
		name = _name;
		crc = DACOM_CRC::GetCRC32( _name );
	}

	PartName( const C8 *_name, U32 _crc )
	{
		name = _name;
		crc = _crc;
	}
};

//

// Render Flags
//
// Pass a combination of these flags to IRenderer::render_instance().
//
typedef U32 RenderFlags;
const RenderFlags	RF_RELATIVE_LOD				= 0x0008;	// interpret lod_fraction as a scale for switching distances
const RenderFlags	RF_TRANSLATE_FIRST			= 0x0010;	// apply Transform translation before it's rotation (default is rotation first)
const RenderFlags	RF_TRANSFORM_LOCAL			= 0x0020;	// apply Transform in local (object) coord system (default is in world)
const RenderFlags	RF_DONT_RECURSE_TRANSFORM	= 0x0040;	// used internally by render manager
const RenderFlags	RF_SAME_LOD					= 0x0080;	// don't recompute lod
const RenderFlags	RF_DONT_CULL_FRUSTUM		= 0x0100;	// don't perform frustum culling
const RenderFlags	RF_DONT_CULL_FACES			= 0x0200;	// don't perform backface culling
const RenderFlags	RF_DONT_RELIGHT				= 0x0400;	// don't recalculate lighting (use cache)
const RenderFlags	RF_CLAMP_COLOR				= 0x0800;	// lighting clamps color preserving intensity (the default is to clamp intensity and preserve color)
const RenderFlags	RF_DONT_CLIP				= 0x1000;	// don't perform polygon clipping; also use RF_DONT_CULL_FRUSTUM w/ this
const RenderFlags	RF_DONT_RENDER_CHILDREN		= 0x2000;	// render the instance alone, not the instances joined to it (not in Conquest)


// Engine Flags
//
// These are passed to a number of IEngine methods to control
// tree recursion and other common behavior.
//
// EN_UPDATE_COMPONENTS has the value of Conquest's EN_UPDATE_WO_COMPONENTS and
// the opposite sense: without it update_instance() only moves the instances
// to where their joints put them.
//

typedef U32	EngineFlags;
const EngineFlags EN_DONT_RECURSE			= 0x0001; // don't recurse down the compound hierarchy (default is to recurse)
const EngineFlags EN_UPDATE_COMPONENTS		= 0x0002; // update_instance: reflect the update call to the components
const EngineFlags EN_UPDATE_WO_DERIVATIVES	= 0x0004; // don't update linear and angular velocities of children (ignored: there are no velocities)
const EngineFlags EN_UPDATE_WO_ANCESTORS	= 0x0008; // update_instance: don't first update the joints above the instance (not in Conquest)


// Joint State Type
//
// Used in calls to get/set_joint_state() to select which state to get.
//
typedef enum
{
	IE_JST_BASIC,
	IE_JST_FIRST_DERIVATIVE
} IE_JOINTSTATETYPE;

// -------------------------------------------------------------------------
//
// IEngineInstance
//
// Clients of IEngine can create components that implement this interface
// to optionally control the implementation of a given engine instance.
//
// The engine never frees a handler a client gave it.
//
struct DACOM_NO_VTABLE IEngineInstance
{
	DEFMETHOD_(void, initialize_instance)(INSTANCE_INDEX index) = 0;
	DEFMETHOD_(void, create_instance)(INSTANCE_INDEX index) = 0;
	DEFMETHOD_(void, destroy_instance)(INSTANCE_INDEX index) = 0;

	DEFMETHOD_(void, set_position)(INSTANCE_INDEX index, const Vector & position) = 0;
	DEFMETHOD_(const Vector &, get_position)(INSTANCE_INDEX index) const = 0;

	DEFMETHOD_(void, set_orientation)(INSTANCE_INDEX index, const Matrix & orientation) = 0;
	DEFMETHOD_(const Matrix &, get_orientation)(INSTANCE_INDEX index) const = 0;

	DEFMETHOD_(void, set_transform)(INSTANCE_INDEX index, const Transform & transform) = 0;
	DEFMETHOD_(const Transform &, get_transform)(INSTANCE_INDEX index) const = 0;

	DEFMETHOD_(void, get_centered_radius)(INSTANCE_INDEX index, SINGLE *r, Vector *center) const = 0;
	DEFMETHOD_(void, set_centered_radius)(INSTANCE_INDEX index, const SINGLE r, const Vector & center) = 0;

	// A word of flags the handler keeps for the instance. The engine does not
	// interpret it: IEngine::set_instance_flags / get_instance_flags hand it
	// through, and it moves along when the handler of an instance is replaced.
	// (Not in Conquest; the original names of these two methods are not known.)
	//
	DEFMETHOD_(void, set_instance_flags)(INSTANCE_INDEX index, U32 flags) = 0;
	DEFMETHOD_(U32, get_instance_flags)(INSTANCE_INDEX index) const = 0;

	// Called after set_transform() when the joint that connects the instance to
	// its parent has moved it. Return true to have the handlers of the
	// instances joined below this one called as well, each deciding in turn
	// for the instances below it.
	// (Not in Conquest; the original name of this method is not known.)
	//
	DEFMETHOD_(bool, joint_changed)(INSTANCE_INDEX index) = 0;
};


#define IID_IEngine DACOM_MAKE_IID("IEngine")
DACOM_INTERFACE(IEngine, IID_IEngine);


// -------------------------------------------------------------------------
//
// IEngine
//
// The IEngine interface allows clients access to a global database of
// archetypes and instances.
//
// Archetypes, instances and their management:
//
// The internal archetype database maintains a reference count for each active
// archetype.  When an archetype is created explicitly using 'create_archetype'
// the reference count for the created archetype is incremented.  An archetype's
// reference count is decrmented for each call to 'release_archetype.'  When
// the count reaches 0, the engine unloads the archetype from memory.
//
// The creation of an instance from an archetype_index causes an archetype's
// reference count to be incremented, and when the instance is deleted, the
// reference count is decremented.  If the reference count ever reaches 0,
// the archetype is unloaded from memory.  An instance that is not created
// using an archetype_index may internally create an archetype that will
// be unloaded at the time of the instance's destruction.
//
// In summary, archetypes that are explicitly loaded must be explicitly
// unloaded in order to free thier associated resources.  Archetypes that are
// created as a byproduct of instance creation need no explicit destruction
// in order to free their resources.  They are freed when the last instance
// that refers to them is destroyed.
//
// The Engine component answers QueryInterface() for the interfaces of the
// components it has aggregated too (IAnimation2, IChannel, IHardpoint, ...),
// which is how they are usually obtained.
//
struct DACOM_NO_VTABLE IEngine : public IDAComponent
{
	// Used in enumeration callbacks
	//
	// joint_info is the description of the joint in enumerate_archetype_joints()
	// and NULL in enumerate_archetype_parts().
	//
	typedef bool (__cdecl *EngineComponentCallback)( const char *component_name, IEngineComponent *engine_component );
	typedef bool (__cdecl *EngineArchetypeCallback)( ARCHETYPE_INDEX parent_arch_index, ARCHETYPE_INDEX child_arch_index, const JointInfo *joint_info, void *user_data );

	// load_engine_components
	//
	// Creates instances of all the components listed in the [Engine]
	// section of the DACOM profile and aggregates those components into
	// this Engine component container.
	//
	// The components listed in the [Engine] section do not necessarily
	// have to implement IEngineComponent, but only those that do will
	// be available via the enumerate_engine_components() call below.  The other
	// aggregated components (as are engine components) are available via
	// QueryInterface()
	//
	// Returns GR_OK on success.
	//
	DEFMETHOD(load_engine_components)(struct IDAComponent *system) = 0;

	// enumerate_engine_components
	//
	// Calls the requested callback for each component aggregated into the
	// engine contained that implements IEngineComponent.  If callback returns false
	// subsequent components will NOT get called. If callback
	// is NULL, only the count is returned.
	//
	// Returns the number of components that implement IEngineComponent.
	//
	DEFMETHOD_(int, enumerate_engine_components)(EngineComponentCallback callback) = 0;

	// update
	//
	// Notify each aggregated engine component to update the simulation for
	// all instances by the delta time specified.
	//
	DEFMETHOD_(void, update)(SINGLE dt) = 0;


	// set_search_path
	//
	// Sets the path to be searched when creating a filesystem via create_file_system()
	//
	DEFMETHOD_(void, set_search_path)(const char *path) = 0;

	// get_search_path
	//
	// Retrieves the current path to be searched when creating a filesystem
	// via create_file_system().  If out_path is NULL, only the length of the
	// string is returned.
	//
	// Returns the length of the string [to be] copied into out_path.
	//
	DEFMETHOD_(U32, get_search_path)(char *out_path, U32 max_path_len) const = 0;


	// set_search_path2
	//
	// Sets the component to use as the filesystem factory to be used when
	// creating a filesystem via create_file_system.
	//
	// fileFactory can be one of the following:
	// a) NULL					-- sets the search path to the current directory.
	// b) The DACOM ICOManager	-- sets the search path to the current directory.
	// c) An IFileSystem		-- sets the search path to the current directory of the IFilesystem.
	// d) An ISearchPath		-- sets the search path to the given search path.
	//
	DEFMETHOD_(void, set_search_path2)(struct IComponentFactory * fileFactory) = 0;

	// get_search_path2
	//
	// Returns the filesystem factory used when creating a filesystem via
	// create_file_system();
	//
	DEFMETHOD_(void, get_search_path2)(struct IComponentFactory **fileFactory) const = 0;

	// create_file_system
	//
	// Creates a filesystem components from the given filename.  If the filename
	// does not exist and cannot be found in the current search path, an error
	// is returned.
	//
	// Returns GR_OK on success.
	//
	DEFMETHOD(create_file_system)(const char *filename, IFileSystem **out_filesystem, IComponentFactory *filesystem_factory = 0) = 0;

	// allocate_archetype
	//
	// Allocate an archetype entry and name it arch_name.
	//
	// if arch_name has no name (NULL, or a CRC of zero), an anonymous name
	// will be generated for you.
	//
	// Returns the new archtype index on success, if no archetype can be
	// created, returns INVALID_ARCHETYPE_INDEX
	//
	DEFMETHOD_(ARCHETYPE_INDEX, allocate_archetype)(const PartName & arch_name) = 0;

	// create_archetype
	//
	// Allocate an archetype entry and name it arch_name, then load the
	// archetype from the given filesys.
	//
	// This function may be called to ensure that subsequent create_instance() calls
	// do not involve disk accesses or any other time-consuming operations.  For
	// instance, this function may be called once for all types of objects used
	// in a mission, to help avoid pauses when instances of those objects are
	// created during gameplay.
	//
	// Use of this function is optional.  If the app doesn't call this
	// function, the necessary archetype will be created the first time an
	// instance is requested.
	//
	// If the archetype is created and loaded successfully, the archetype's
	// reference count is incremented and the new archetype index is returned.
	//
	// Both arch_name and filesys must be valid.
	//
	// If none of the aggregated components successfully create archetype
	// data, the archetype is destroyed and INVALID_ARCHETYPE_INDEX is
	// returned.
	//
	DEFMETHOD_(ARCHETYPE_INDEX, create_archetype)(const PartName & arch_name, IFileSystem *filesys) = 0;

	// duplicate_archetype
	//
	// Duplicates all of the archetype related data for the given archetype
	// and names the new archetype new_arch_name.
	//
	// If the duplication succeeds, the new archetype index is returned.
	// If the duplication fails, INVALID_ARCHETYPE_INDEX is returned.
	//
	DEFMETHOD_(ARCHETYPE_INDEX, duplicate_archetype)(ARCHETYPE_INDEX arch_index, const PartName & new_arch_name) = 0;

	// hold_archetype
	//
	// Increments the archetype reference count.
	//
	DEFMETHOD_(void, hold_archetype)(ARCHETYPE_INDEX arch_index) = 0;

	// release_archetype
	//
	// Decrements the archetype reference count.  When the reference count
	// reaches zero (0), the archetype is destroyed.
	//
	DEFMETHOD_(void, release_archetype)(ARCHETYPE_INDEX arch_index) = 0;

	// get_archetype_name
	//
	// Returns the name of the given archetype index and its CRC.  If
	// arch_index is not a valid archetype, the name is NULL.
	//
	DEFMETHOD_(PartName, get_archetype_name)(ARCHETYPE_INDEX arch_index) const = 0;

	// get_archetype_by_name
	//
	// Returns the archetype index of the given archetype name.  If the
	// given name is not a valid archetype, INVALID_ARCHETYPE_INDEX is returned.
	//
	DEFMETHOD_(ARCHETYPE_INDEX, get_archetype_by_name)(const PartName & arch_name) = 0;

	// query_archetype_interface
	//
	// Retrieves a particular interface from the given archetype.
	//
	DEFMETHOD(query_archetype_interface)(ARCHETYPE_INDEX arch_index, const char *iid, IDAComponent **out_iif) = 0;

	// is_archetype_compound
	//
	// Determines whether the given archetype is compound or not.
	//
	// If arch_index is invalid, not in the archetypes database, or
	// not a compound archetype this method returns FALSE.
	//
	// Returns TRUE is archetype is a compound archetype
	//
	DEFMETHOD_(BOOL32, is_archetype_compound)(ARCHETYPE_INDEX arch_index) const = 0;

	// enumerate_archetype_joints
	//
	// enumerate all joints that make up the connectivity of an archetype as long as callback is
	// returning true.
	// The given callback is called for each joint in the archetype.  In the call,
	// parent_arch_index is the archetype index of the joint parent and
	// child_arch_index is the joint child, and joint_info is the joint info.
	//
	// If arch_index does not exist in the database, this method returns GR_GENERIC.
	//
	// If arch_index references a non-compound archetype, callback will never be
	// called and this method will return GR_OK.
	//
	// user_data is completely opaque and simply passed through during calls to the
	// callback.
	//
	DEFMETHOD(enumerate_archetype_joints)(ARCHETYPE_INDEX arch_index, EngineArchetypeCallback callback, void *user_data) const = 0;

	// enumerate_archetype_parts
	//
	// enumerate all of the parts that make up an archetype as long as callback is
	// returning true. The given callback
	// is called for each part in the archetype (including the "root" part).  In
	// the call, parent_arch_index is the archetype index of **compound** archetype
	// and is equal to the value passed in as 'arch_index'. child_arch_index is
	// the index of the archetype referenced by this part.  joint_info is NULL.
	//
	// If arch_index does not exist in the database, this method returns GR_GENERIC.
	//
	// If arch_index references a non-compound archetype, callback will never be
	// called and this method will return GR_OK.
	//
	// user_data is completely opaque and simply passed through during calls to the
	// callback.
	//
	DEFMETHOD(enumerate_archetype_parts)(ARCHETYPE_INDEX arch_index, EngineArchetypeCallback callback, void *user_data) const = 0;


	// create_instance
	//
	// Create an instance of the given archetype (named arch_name).  If the archetype
	// has not yet been created, the archetype will be created (and named arch_name)
	// and then loaded from the given filesystem.
	//
	// arch_name can not be NULL.
	//
	// If the call succeeds, the new instance index is returned.
	// If the call fails, INVALID_INSTANCE_INDEX is returned.
	//
	DEFMETHOD_(INSTANCE_INDEX, create_instance)(const PartName & arch_name, IFileSystem *filesys, IEngineInstance *UserInstance) = 0;

	// create_instance2
	//
	// Create an instance of the given archetype and set the instance handler to
	// the given IEngineInstance interface.  If UserInstance is NULL, the internal
	// instance handler is used.
	//
	// arch_index can not be INVALID_ARCHETYPE_INDEX.
	//
	// If the call succeeds, the new instance index is returned.
	// If the call fails, INVALID_INSTANCE_INDEX is returned.
	//
	DEFMETHOD_(INSTANCE_INDEX, create_instance2)(ARCHETYPE_INDEX arch_index, IEngineInstance *UserInstance) = 0;

	// destroy_instance
	//
	// Destroys the given instance and decrements the instance's archetype
	// reference count.
	//
	DEFMETHOD_(void, destroy_instance)(INSTANCE_INDEX inst_index) = 0;

	// get_instance_archetype
	//
	// Returns the archetype index of the given instance. If the instance references
	// a valid archetype, the archetype reference is incremented. Call release_archetype()
	// to decrement the reference count when you are finished with the reference.
	//
	DEFMETHOD_(ARCHETYPE_INDEX, get_instance_archetype)(INSTANCE_INDEX inst_index) = 0;

	// get_instance_part_name
	//
	// returns the part name (and its CRC) of the given instance if the instance
	// is part of a compound instance, or a NULL name otherwise.
	//
	DEFMETHOD_(PartName, get_instance_part_name)(INSTANCE_INDEX inst_index) const = 0;

	// update_instance
	//
	// Brings the given instance up to date:
	//  - unless EN_UPDATE_WO_ANCESTORS is given, the joints from the root down
	//    to the instance put their instances in place;
	//  - with EN_UPDATE_COMPONENTS, each aggregated engine component is notified
	//    to update the simulation for the instance by the delta time specified;
	//  - unless EN_DONT_RECURSE is given, the same is done for the instances
	//    joined below it, each put in place by its joint first.
	//
	DEFMETHOD_(void, update_instance)(INSTANCE_INDEX inst_index, EngineFlags en_f_flags, SINGLE dt) = 0;


	// set_instance_handler
	//
	// Replaces the current instance handler with the specified instance handler.
	// If newUserInstance is NULL, the current instance handler will be replaced
	// with the default Engine instance handler.
	//
	// If the new instance handler is the same as (equality of pointers) the
	// current instance handler, nothing happens and the function simply returns.
	//
	// When replacing the instance handler, the engine will first initialize the
	// new instance handler with initialize_instance( inst_index ), then it will
	// call the following to finish initializing the new instance handler:
	//
	//	new_instance_handler->set_transform( inst_index, old_instance_handler->get_transform( inst_index ) );
	//	old_instance_handler->get_centered_radius( inst_index, &radius, &radius_center );
	//	new_instance_handler->set_centered_radius( inst_index, radius, radius_center );
	//	new_instance_handler->set_instance_flags( inst_index, old_instance_handler->get_instance_flags( inst_index ) );
	//
	// Finally, the old instance handler will get a destroy_instance( inst_index );
	//
	DEFMETHOD_(void, set_instance_handler)(INSTANCE_INDEX inst_index, IEngineInstance *newUserInstance) = 0;

	// get_instance_handler
	//
	// Returns the current instance handler for the given instance.  If
	// the inst_index is not a valid instance, out_UserInstance will be
	// NULL;
	//
	DEFMETHOD_(void, get_instance_handler)(INSTANCE_INDEX inst_index, IEngineInstance **out_UserInstance) = 0;

	// query_instance_interface
	//
	// Retrieves a particular interface from the given instance.
	// Note that there is not necessarily any correlation between whether
	// an archetype and an instance of that archetype respond to
	// the same interface requests in the same manner.  i.e. just because
	// an instance implements a particular interface does not mean that
	// the archetype of that instance does.
	//
	DEFMETHOD(query_instance_interface)(INSTANCE_INDEX inst_index, const char *iid, IDAComponent **out_iif) = 0;


	// set_user_data
	//
	// Sets the client data associated with inst_index to the value in data.
	// Each instance has a pointer's worth of *totally opaque* client data.
	//
	DEFMETHOD_(void, set_user_data)(INSTANCE_INDEX inst_index, intptr_t data) = 0;

	// get_user_data
	//
	// Returns the client data associated with the inst_index.  If the inst_index
	// is not a valid reference, zero (0) is returned.
	//
	DEFMETHOD_(intptr_t, get_user_data)(INSTANCE_INDEX inst_index) const = 0;

	// set_instance_bounding_sphere
	//
	// Sets the bounding sphere (centered radius) of the given instance to the
	// given values.
	//
	DEFMETHOD_(void, set_instance_bounding_sphere)(INSTANCE_INDEX inst_index, EngineFlags en_f_flags, const float radius, const Vector &center) = 0;

	// get_instance_bounding_sphere
	//
	// Gets the bounding sphere (centered radius) of the given instance.
	// If the instance is invalid, the radius will be -1.0f and the center will be (0,0,0)
	//
	DEFMETHOD_(void, get_instance_bounding_sphere)(INSTANCE_INDEX inst_index, EngineFlags en_f_flags, float *radius, Vector *center) const = 0;

	// set_position
	//
	// Sets the current position of the given instance.
	//
	DEFMETHOD_(void, set_position)(INSTANCE_INDEX inst_index, const Vector &position) = 0;

	// get_position
	//
	// Gets the current position of the given instance.
	// If the instance is invalid, the return value is (0,0,0)
	//
	DEFMETHOD_(const Vector &, get_position)(INSTANCE_INDEX inst_index) const = 0;

	// set_orientation
	//
	// Sets the current orientation of the given instance.
	//
	DEFMETHOD_(void, set_orientation)(INSTANCE_INDEX inst_index, const Matrix &orientation) = 0;

	// get_orientation
	//
	// Gets the current orientation of the given instance.
	// If the instance is invalid, the return value is the identity matrix.
	//
	DEFMETHOD_(const Matrix &, get_orientation)(INSTANCE_INDEX inst_index) const = 0;

	// set_transform
	//
	// Set the transform (position and orientation) of the given instance.
	//
	DEFMETHOD_(void, set_transform)(INSTANCE_INDEX inst_index, const Transform &transform) = 0;

	// get_transform
	//
	// Get the transform (position and orientation) of the given instance.
	// If the instance is invalid, the identity transform is returned.
	//
	DEFMETHOD_(const Transform &, get_transform)(INSTANCE_INDEX inst_index) const = 0;

	// set_velocity
	// get_velocity
	// set_angular_velocity
	// get_angular_velocity
	//
	// The engine keeps no velocities any more: setting one does nothing and
	// zero (0,0,0) is returned for every instance.
	//
	DEFMETHOD_(void, set_velocity)(INSTANCE_INDEX inst_index, const Vector &vel) = 0;
	DEFMETHOD_(const Vector &, get_velocity)(INSTANCE_INDEX inst_index) const = 0;
	DEFMETHOD_(void, set_angular_velocity)(INSTANCE_INDEX inst_index, const Vector &ang) = 0;
	DEFMETHOD_(const Vector &, get_angular_velocity)(INSTANCE_INDEX inst_index) const = 0;

	// set_instance_flags
	// get_instance_flags
	//
	// The word of flags the handler of the given instance keeps for it, see
	// IEngineInstance.  If the instance is invalid, zero (0) is returned.
	// (Not in Conquest; the original names of these two methods are not known.)
	//
	DEFMETHOD_(void, set_instance_flags)(INSTANCE_INDEX inst_index, U32 flags) = 0;
	DEFMETHOD_(U32, get_instance_flags)(INSTANCE_INDEX inst_index) const = 0;

	// create_joint
	//
	// Create a joint that connects one instance as a child of another instance.
	//
	// parent_inst_index must be a valid instance index.
	// child_inst_index must be a valid instance index.
	// joint_info describes the properties of the joint to create.
	//
	// If child_inst_index is already connected, this method will return FALSE.
	//
	// Returns TRUE if the child is successfully connected to the parent.
	//
	DEFMETHOD_(BOOL32, create_joint)(INSTANCE_INDEX parent_inst_index, INSTANCE_INDEX child_inst_index, const JointInfo *joint_info) = 0;

	// destroy_joint
	//
	// Destroy the joint connecting two instances.
	//
	// Returns TRUE if the two instances were immediately connected and are
	// no longer connected.
	//
	// Returns FALSE if the two instances were not immediately connected.
	//
	DEFMETHOD_(BOOL32, destroy_joint)(INSTANCE_INDEX parent_inst_index, INSTANCE_INDEX child_inst_index) = 0;

	// get_joint_info
	//
	// Retrieve information about the type of joint between the given
	// instance and its parent instance.
	//
	// Returns non-NULL if the child instance is valid and is connected to a parent instance.
	//
	// Returns NULL if the given instance index is invalid or not connected to a parent.
	//
	DEFMETHOD_(const JointInfo *, get_joint_info)(INSTANCE_INDEX child_inst_index) const = 0;

	// set_joint_state
	//
	// Set information about the current state of the joint connecting
	// the given instance to its parent.
	//
	// Returns TRUE if the information is copied and the joint has been updated
	// correctly.
	//
	// Returns FALSE if the given instance index is not connected to a parent.
	//
	DEFMETHOD_(BOOL32, set_joint_state)(INSTANCE_INDEX child_inst_index, IE_JOINTSTATETYPE state_type, const float *state_vector) const = 0;

	// get_joint_state
	//
	// Get information about the current state of the joint connecting
	// the given instance to its parent.
	//
	// Returns TRUE if the information is retrieved successfully.
	//
	// Returns FALSE if the given instance index is not connected to a parent.
	//
	DEFMETHOD_(BOOL32, get_joint_state)(INSTANCE_INDEX child_inst_index, IE_JOINTSTATETYPE state_type, float *out_state_vector) const = 0;

	// get_root_instance_next
	//
	// Return the next root instance after the given previous root instance.
	//
	// If prev_root_inst_index is INVALID_INSTANCE_INDEX, the first root is returned.
	//
	// If no more roots exist after prev_root_inst_index, INVALID_INSTANCE_INDEX
	// is returned.
	//
	// NOTE: The instance indices returned DO NOT includ simple (non-compound) roots.
	//
	// This replaces 'traverse_roots'
	//
	DEFMETHOD_(INSTANCE_INDEX, get_root_instance_next)(INSTANCE_INDEX prev_root_inst_index = INVALID_INSTANCE_INDEX) const = 0;

	// get_instance_parent
	//
	// Find the immediate parent of the given instance index.
	//
	// If the specified instance does not exist or does not have a parent,
	// this method returns INVALID_INSTANCE_INDEX.
	//
	// child_inst_index must be a valid instance index.
	//
	DEFMETHOD_(INSTANCE_INDEX, get_instance_parent)(INSTANCE_INDEX child_inst_index) const = 0;

	// get_instance_child_next
	//
	// Find the next child of the given instance index "after" prev_child_inst_index.
	//
	// If parent_inst_index is not in the instances database or is INVALID_INSTANCE_INDEX,
	// this method returns INVALID_INSTANCE_INDEX.
	//
	// If prev_child_inst_index is INVALID_INSTANCE_INDEX, the first child is returned.
	//
	// If the specified instance does not have any children or if the instance
	// referred to by prev_child_inst_index is the last child of the parent,
	// this method returns INVALID_INSTANCE_INDEX.
	//
	DEFMETHOD_(INSTANCE_INDEX, get_instance_child_next)(INSTANCE_INDEX parent_inst_index, EngineFlags  en_f_flags, INSTANCE_INDEX prev_child_inst_index) const = 0;

	// get_instance_root
	//
	// Find the instance that is the root of the tree of the given instance.
	//
	// If inst_index is invalid, this method returns INVALID_INSTANCE_INDEX.
	//
	// Otherwise, the instance index of the root instance is returned.  If
	// inst_index *is* a root (or non-compound), then inst_index is returned.
	//
	DEFMETHOD_(INSTANCE_INDEX, get_instance_root)(INSTANCE_INDEX inst_index) const = 0;

};


#define IID_IEngine2 DACOM_MAKE_IID("IEngine2")
DACOM_INTERFACE(IEngine2, IID_IEngine2);


// -------------------------------------------------------------------------
//
// IEngine2
//
// IEngine with two more methods.  The Engine component returns the same
// object for both names.
//
struct DACOM_NO_VTABLE IEngine2 : public IEngine
{
	// get_archetype_part_name2
	//
	// returns the name of the part of the compound archetype arch_index that
	// is made from the archetype part_arch_index, or NULL if arch_index is
	// invalid or has no such part.
	//
	DEFMETHOD_(const C8*, get_archetype_part_name2)(ARCHETYPE_INDEX arch_index, ARCHETYPE_INDEX part_arch_index) const = 0;

	// Not implemented by the engine: takes two 32 bit arguments and returns -1.
	// Its name, the types of its arguments and what it was meant for are not
	// known.
	//
	DEFMETHOD_(S32, IEngine2_reserved)(U32, U32) const = 0;
};

#endif
