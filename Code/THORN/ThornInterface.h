#pragma once

#ifndef THORNINTERFACE_H
#define THORNINTERFACE_H

#include <DACOM.h>

#include <x86math/3dMath.h>		// Vector, Matrix, Transform, Quaternion
#include <RP9/D3D8Compat.h>			// D3DLIGHT8

/*
 * ThornInterface.h
 *
 * Public interfaces of thorn.dll, the cut-scene scripting system of the DA
 * libraries (dalibs include/ThornInterface.h; the Conquest tree has the
 * header as it was in 1999, this is its Freelancer state).
 *
 * This file describes the interfaces used by the playback engine to control
 * scripted app objects and the interface the app will use to communicate with
 * the playback engine. The app can implement one or more control interfaces
 * for each entity and enable script control by binding the interfaces with
 * the playback engine for each entity. The app can disable script control for
 * any entity by releasing the entity.
 *
 * A script (".thn", Lua source or a compiled Lua 3.2 chunk) defines entities
 * and events. An entity is something the script talks about - a compound, a
 * camera, a light, a sound, a motion path, the scene itself. An event does
 * something to an entity at a time of the script: starts an animation or a
 * sound, moves it along a path, attaches it to another entity, animates its
 * properties. The engine keeps both, and while the script plays it calls the
 * control interfaces of the bound entities.
 *
 * Everything in here crosses the DLL boundary to code that was built against
 * the shipped header: the slot order of the interfaces, the calling
 * conventions and the layout of the structures are those of the shipped DLL.
 * All times are milliseconds unless a comment says otherwise.
 */

struct IFileSystem;
struct IParamCurve;
struct IPersistString;
struct IScriptEngine;
struct ThornEntity;
struct ThornEvent;
struct ThornUserEvent;
struct ThornMotionEvent;
struct ThornSoundEvent;
struct ThornIKEvent;
struct ThornConnectHardpointsEvent;
struct ThornAudioProperties;
struct ThornFogProperties;
struct ScriptFileReader;
struct ScriptFileWriter;

//--------------------------------------------------------------------------//
// Constants
//--------------------------------------------------------------------------//

// The scripts know the types by the names in the comments.
enum ThornEntityType
{
	K_ENTITY_UNKNOWN = 0,					// UNKNOWN_ENTITY
	K_ENTITY_COMPOUND,						// COMPOUND
	K_ENTITY_DEFORMABLE,					// DEFORMABLE
	K_ENTITY_CAMERA,						// CAMERA
	K_ENTITY_MONITOR,						// MONITOR
	K_ENTITY_LIGHT,							// LIGHT
	K_ENTITY_SOUND,							// SOUND
	K_ENTITY_MARKER,						// MARKER
	K_ENTITY_HARDPOINT,						// HARDPOINT
	K_ENTITY_SCENE,							// SCENE
	K_ENTITY_SUB_SCENE,						// SUB_SCENE
	K_ENTITY_MOTION_PATH,					// MOTION_PATH
	K_ENTITY_DELETED,						// DELETED
	K_ENTITY_PSYS,							// PSYS
	K_LAST_ENTITY
};

const U32 K_FIRST_ENTITY = K_ENTITY_COMPOUND;
const U32 K_ENTITY_NUM_ENTITY_TYPES = K_LAST_ENTITY - K_FIRST_ENTITY;

// The order of these events (i.e. their value) determines the order in which
// they are updated. Events which rely on other entities are at the end so
// that any events which might modify those entities will have already been
// updated.
enum ThornEventType
{
	K_EVENT_UNDEFINED = 0,					// UNDEFINED_EVENT
	K_EVENT_USER_EVENT,						// USER_EVENT
	K_EVENT_SET_CAMERA,						// SET_CAMERA: sets the monitor to a camera
	K_EVENT_START_SOUND,					// START_SOUND: start a sound
	K_EVENT_START_LIGHT_PROP_ANIM,			// START_LIGHT_PROP_ANIM: animate an entity's light properties
	K_EVENT_START_CAMERA_PROP_ANIM,			// START_CAMERA_PROP_ANIM: animate an entity's camera properties
	K_EVENT_START_PATH_ANIMATION,			// START_PATH_ANIMATION: start moving an entity along a path to modify position and/or orientation
	K_EVENT_START_SPATIAL_PROP_ANIM,		// START_SPATIAL_PROP_ANIM: animate an entity's spatial properties
	K_EVENT_ATTACH_ENTITY,					// ATTACH_ENTITY: attach this entity to another entity to modify position, orientation and/or lookat
	K_EVENT_CONNECT_HARDPOINTS,				// CONNECT_HARDPOINTS
	K_EVENT_START_MOTION,					// START_MOTION: start an animation
	K_EVENT_START_IK,						// START_IK: start ik on an entity
	K_EVENT_START_SUB_SCENE,				// START_SUB_SCENE: start the script of a sub-scene
	K_EVENT_START_PSYS,						// START_PSYS: start a particle system
	K_EVENT_START_PSYS_PROP_ANIM,			// START_PSYS_PROP_ANIM
	K_EVENT_START_AUDIO_PROP_ANIM,			// START_AUDIO_PROP_ANIM
	K_EVENT_START_FOG_PROP_ANIM,			// START_FOG_PROP_ANIM
	K_EVENT_START_REVERB_PROP_ANIM,			// START_REVERB_PROP_ANIM
	K_EVENT_START_FLR_HEIGHT_ANIM,			// START_FLR_HEIGHT_ANIM
	K_EVENT_SUBTITLE,						// SUBTITLE
	K_LAST_EVENT
};

const U32 K_FIRST_EVENT = K_EVENT_UNDEFINED + 1;
const U32 K_EVENT_NUM_EVENT_TYPES = K_LAST_EVENT - K_FIRST_EVENT;

enum ThornState
{
	K_THORN_INVALID = 0,					// instance created, but not initialized
	K_THORN_DELETED,						// script/entity has been deleted
	K_THORN_READY,							// script/entity ready
	K_THORN_STOPPED,						// script has been stopped
	K_THORN_COMPLETE,						// script has completed and is idle
	K_THORN_PAUSED,							// script has been paused and can be resumed by starting or restarted by stopping and then starting
	K_THORN_PLAYING,						// script is playing
	K_THORN_LOOPING							// script is playing and looping
};

// for ik and lookat (X_AXIS ... NEG_Z_AXIS in a script)
enum Axis
{
	kXAxis = 0,
	kYAxis,
	kZAxis,
	kNXAxis,
	kNYAxis,
	kNZAxis
};

// What the "up" / "front" of a scene hold while the script has not said.
const U32 K_AXIS_UNDEFINED = kNZAxis + 1;

// What a "target_part" of an event names (ROOT, HARDPOINT, PART in a script).
const U32 K_TARGET_ROOT = 0;
const U32 K_TARGET_HARDPOINT = 1;
const U32 K_TARGET_PART = 2;

// thorn flags constants
const U32	THORN_ENTITY_REFERENCE =		0x01;		// ENTITY FLAG: this entity should have been created by another script (REFERENCE)

const U32	THORN_LIT_AMBIENT =				0x02;		// ENTITY FLAG (compounds, particle systems): LIT_AMBIENT
const U32	THORN_LIT_DYNAMIC =				0x04;		// ENTITY FLAG (compounds, particle systems): LIT_DYNAMIC
const U32	THORN_ENTITY_HIDDEN =			0x10;		// ENTITY FLAG: HIDDEN
const U32	THORN_FOG_PROPS_REMOVED =		0x20;		// ENTITY FLAG (scenes): FOG_PROPS_REMOVED

			// sound entity and event flags
			// sound flags that can be set independently from the sound ENTITY FLAGs and interpreted however the app wants
			// a sound entity could be created as a 3d sound but give the app a hint (or an order) to play a specific instance
			// as a non 3D sound.
const U32	THORN_3D_SOUND =				0x02;		// ENTITY OR EVENT: this is a 3d sound (SPATIAL)
const U32	THORN_STREAM_SOUND =			0x04;		// ENTITY OR EVENT: this sound should be streamed (STREAM)
const U32	THORN_LOOP_SOUND =				0x08;		// ENTITY OR EVENT: LOOP

const U32	THORN_USE_SCRIPT_DURATION =		0x01;		// EVENT FLAG: this event's duration is always = the duration of the script

const U32	THORN_LOOP_MOTION =				0x02;		// EVENT FLAG (motions): "loop" in the properties of the event

			// motion path event/attach event flags
const U32	THORN_UPDATE_POSITION =			0x02;		// EVENT FLAG: use the path/entity to determine position (POSITION, PATH_POSITION)
const U32	THORN_UPDATE_ORIENTATION =		0x04;		// EVENT FLAG: use the path/entity to determine orientation (ORIENTATION)
const U32	THORN_LOOK_AT_ENTITY =			0x08;		// EVENT FLAG: use the path/entity to determine orientation by looking at entity (LOOK_AT, LOOKAT_ENTITY)
const U32	THORN_ENTITY_RELATIVE =			0x20;		// EVENT FLAG: the offset of an attachment turns with its target (ENTITY_RELATIVE)
const U32	THORN_PARENT_CHILD =			0x40;		// EVENT FLAG: an attached entity stays where it was relative to its target (PARENT_CHILD)
const U32	THORN_ORIENTATION_RELATIVE =	0x80;		// EVENT FLAG: an attached entity keeps the orientation it had relative to its target (ORIENTATION_RELATIVE)

const U32	THORN_QUATERNION_ORIENTATION =	0x10;		// EVENT FLAG: indicates quaternion orientation was read and should be written

//--------------------------------------------------------------------------//
// Control interfaces: what the app implements for the entities it binds
//--------------------------------------------------------------------------//
//
// IScriptEngine::bind_entity asks the component it is given for the control
// interfaces that make sense for the type of the entity, and the engine then
// drives the entity through the ones the component has. "unknownNN" is a
// method that exists (it has a slot) but that the engine never calls.

struct LightRGB
{
	int r, g, b;
};

// Interface used by THORN to control the position and orientation of objects
// directly. The script engine implements it too: it stands for the place of
// the whole scene.
#define IID_IGeoTransformControl DACOM_MAKE_IID("IGeoTransformControl")
struct IGeoTransformControl : public IDAComponent
{
	DEFMETHOD(set_position)(const Vector& position) = 0;
	DEFMETHOD(set_orientation)(const Matrix& orientation) = 0;
	DEFMETHOD(get_position)(Vector& position) = 0;
	DEFMETHOD(get_orientation)(Matrix& orientation) = 0;
};

// What a script engine offers to a script that plays it as a sub-scene. The
// engine implements it itself: the methods are start / update / stop /
// get_duration of IScriptEngine.
#define IID_IScriptControl DACOM_MAKE_IID("IScriptControl")
struct IScriptControl : public IDAComponent
{
	DEFMETHOD(start_script)(U32 startTime) = 0;
	DEFMETHOD(update_script)(S32 deltaTime) = 0;
	DEFMETHOD(stop_script)(void) = 0;
	DEFMETHOD_(U32, get_script_duration)(void) = 0;
};

// Interface used by THORN to control a bound compound or deformable.
#define IID_ICompoundControl DACOM_MAKE_IID("ICompoundControl")
struct ICompoundControl : public IDAComponent
{
	DEFMETHOD(start_motion)(const ThornMotionEvent& event) = 0;		// start a compound motion
	DEFMETHOD(stop_motion)(const ThornMotionEvent& event) = 0;		// stop a compound motion
	DEFMETHOD(set_floor_height)(SINGLE height) = 0;
	DEFMETHOD(update)(U32 deltaTime) = 0;							// update a compound - only called once for every delta time step (which may be more that once per update())
	DEFMETHOD(connect_hardpoints)(const ThornConnectHardpointsEvent& event) = 0;
	DEFMETHOD(disconnect_hardpoints)(const ThornConnectHardpointsEvent& event) = 0;
	// the transform of the root, a hardpoint or a part (K_TARGET_...) of the compound
	DEFMETHOD(get_part_transform)(U32 target_type, const char* target_part, Transform& transform) = 0;
	DEFMETHOD(get_floor_height)(SINGLE& height) = 0;
	// the frame of the entity (the engine does not call them)
	DEFMETHOD(set_transform)(const Transform& transform) = 0;
	DEFMETHOD(get_transform)(Transform& transform) = 0;
};

// Interface used by THORN to control IK on a bound entity.
// the ik_pos and ik_orient is calculated by thorn and passed to the app every update_ik()
#define IID_IIKControl DACOM_MAKE_IID("IIKControl")
struct IIKControl : public IDAComponent
{
	DEFMETHOD(start_ik)(const ThornIKEvent& event, const Vector& ik_pos, const Matrix& ik_orient) = 0;
	DEFMETHOD(stop_ik)(const ThornIKEvent& event) = 0;
	DEFMETHOD(update_ik)(const ThornIKEvent& event, const Vector& ik_pos, const Matrix& ik_orient) = 0;
};

// Any kind of entity can have user events.
#define IID_IUserEventControl DACOM_MAKE_IID("IUserEventControl")
struct IUserEventControl : public IDAComponent
{
	DEFMETHOD(start_user_event)(const ThornUserEvent& event) = 0;
	DEFMETHOD(stop_user_event)(const ThornUserEvent& event) = 0;
};

// Shows the subtitle of a SUBTITLE event while the event lasts.
#define IID_ISubtitleControl DACOM_MAKE_IID("ISubtitleControl")
struct ISubtitleControl : public IDAComponent
{
	DEFMETHOD(start_subtitle)(U32 strid) = 0;
	DEFMETHOD(stop_subtitle)(U32 strid) = 0;
};

// Interface used by THORN to control the properties of cameras directly.
#define IID_ICameraControl DACOM_MAKE_IID("ICameraControl")
struct ICameraControl : public IDAComponent
{
	DEFMETHOD(set_h_fov)(SINGLE fov) = 0;
	DEFMETHOD(set_v_fov)(SINGLE fov) = 0;
	DEFMETHOD(set_v_to_h_aspect_ratio)(SINGLE aspectRatio) = 0;
	DEFMETHOD(set_near_plane_distance)(SINGLE nearDist) = 0;
	DEFMETHOD(set_far_plane_distance)(SINGLE farDist) = 0;
	DEFMETHOD(get_h_fov)(SINGLE& fov) = 0;
	DEFMETHOD(get_v_fov)(SINGLE& fov) = 0;
	DEFMETHOD(get_v_to_h_aspect_ratio)(SINGLE& aspectRatio) = 0;
	DEFMETHOD(get_near_plane_distance)(SINGLE& nearDist) = 0;
	DEFMETHOD(get_far_plane_distance)(SINGLE& farDist) = 0;
};

// Interface used by THORN to control the properties of lights directly. Also
// what a scene has for its ambient light: only the color is used then.
#define IID_ILightControl DACOM_MAKE_IID("ILightControl")
struct ILightControl : public IDAComponent
{
	DEFMETHOD(set_color)(const LightRGB& color) = 0;
	DEFMETHOD(set_direction)(const Vector& direction) = 0;
	DEFMETHOD(set_range)(SINGLE distance) = 0;
	DEFMETHOD(set_cutoff)(SINGLE angle) = 0;
	DEFMETHOD(set_on)(BOOL32 on) = 0;
	DEFMETHOD(set_infinite)(BOOL32 infinite) = 0;
	DEFMETHOD(get_color)(LightRGB& color) = 0;
	DEFMETHOD(get_direction)(Vector& direction) = 0;
	DEFMETHOD(get_range)(SINGLE& distance) = 0;
	DEFMETHOD(get_cutoff)(SINGLE& angle) = 0;
	DEFMETHOD(get_on)(BOOL32& on) = 0;
	DEFMETHOD(get_infinite)(BOOL32& infinite) = 0;
};

// A light that is driven as a Direct3D light. A light that has both this
// interface and ILightControl is read through this one and set through both.
#define IID_ID3DLightControl DACOM_MAKE_IID("ID3DLightControl")
struct ID3DLightControl : public IDAComponent
{
	DEFMETHOD(set_on)(BOOL32 on) = 0;
	DEFMETHOD(set_light)(const D3DLIGHT8& light) = 0;
	DEFMETHOD(set_direction)(const Vector& direction) = 0;
	DEFMETHOD(get_on)(BOOL32& on) = 0;
	DEFMETHOD(get_light)(D3DLIGHT8& light) = 0;
	DEFMETHOD(get_direction)(Vector& direction) = 0;
};

// Interface used by THORN to control a bound sound.
#define IID_ISoundControl DACOM_MAKE_IID("ISoundControl")
struct ISoundControl : public IDAComponent
{
	// time: the time of the script at which the sound starts
	DEFMETHOD(start_sound)(const ThornSoundEvent& event, U32 time) = 0;
	DEFMETHOD(stop_sound)(const ThornSoundEvent& event) = 0;
	// the volume (dB) and the pan of the sound (the engine does not call them)
	DEFMETHOD(set_attenuation)(SINGLE attenuation) = 0;
	DEFMETHOD(set_pan)(SINGLE pan) = 0;
	DEFMETHOD(get_attenuation)(SINGLE& attenuation) = 0;
	DEFMETHOD(get_pan)(SINGLE& pan) = 0;
	// property_mask: the bits of AudioPropertyIndex
	DEFMETHOD(set_properties)(const ThornAudioProperties& props, U32 property_mask) = 0;
	DEFMETHOD(get_properties)(ThornAudioProperties& props, U32 property_mask) = 0;
};

// The reverb of a scene.
#define IID_IReverbControl DACOM_MAKE_IID("IReverbControl")
struct IReverbControl : public IDAComponent
{
	DEFMETHOD(set_reverb)(U32 env, SINGLE vol, SINGLE decay, SINGLE damping) = 0;
	DEFMETHOD(get_reverb)(U32& env, SINGLE& vol, SINGLE& decay, SINGLE& damping) = 0;
};

// The fog of a scene.
#define IID_IFogControl DACOM_MAKE_IID("IFogControl")
struct IFogControl : public IDAComponent
{
	DEFMETHOD(set_fog_on)(bool on) = 0;
	DEFMETHOD(get_fog_on)(bool& on) = 0;
	DEFMETHOD(set_fog_color)(const LightRGB& color) = 0;
	DEFMETHOD(get_fog_color)(LightRGB& color) = 0;
	DEFMETHOD(set_fog_range)(SINGLE start, SINGLE end, SINGLE density) = 0;
	DEFMETHOD(get_fog_range)(SINGLE& start, SINGLE& end, SINGLE& density) = 0;
	DEFMETHOD(set_fog_mode)(bool table, U32 mode) = 0;
	DEFMETHOD(get_fog_mode)(bool& table, U32& mode) = 0;
	DEFMETHOD(set_fog_properties)(const ThornFogProperties& props) = 0;
	DEFMETHOD(get_fog_properties)(ThornFogProperties& props) = 0;
};

// Interface used by THORN to control a bound particle system.
#define IID_IPSysControl DACOM_MAKE_IID("IPSysControl")
struct IPSysControl : public IDAComponent
{
	DEFMETHOD(start_psys)(void) = 0;
	DEFMETHOD(stop_psys)(void) = 0;
	DEFMETHOD(update_psys)(U32 deltaTime) = 0;						// only called once for every delta time step, as ICompoundControl::update
	DEFMETHOD(set_sparam)(SINGLE sparam) = 0;
	DEFMETHOD(get_sparam)(SINGLE& sparam) = 0;
};

// Keeps the strings of the user events of a script: the engine has no room
// for them. The app hands one to the engine (set_user_event_strings); the
// script reader stores the "user_event_string" of an event through it and the
// script writer fetches it back. The interface has no name of its own (the
// engine is never asked for it), this one is made up.
struct IUserEventStrings : public IDAComponent
{
	DEFMETHOD(set_user_event_string)(const ThornEvent& event, const char* string) = 0;
	DEFMETHOD(get_user_event_string)(const ThornEvent& event, char* buffer, U32 buffer_size) = 0;
	// the size of the buffer the string of the event takes, 0 if it has none
	DEFMETHOD_(U32, get_user_event_string_size)(const ThornEvent& event) = 0;
};

//--------------------------------------------------------------------------//
// The script engine
//--------------------------------------------------------------------------//

// Created with an AGGDESC naming the component.
#define CLSID_ScriptEngine "IScriptEngine"

#define IID_IScriptEngine DACOM_MAKE_IID("IScriptEngine")
struct IScriptEngine : public IComponentFactory
{
	// read/write from/to a passed in IFileSys
	DEFMETHOD(read_script_file)(IFileSystem* file) = 0;
	DEFMETHOD(write_script_file)(IFileSystem* file) = 0;

	// entity releated methods
	DEFMETHOD_(U32, get_entity_count)(void) = 0;										// how many entities the script has
	DEFMETHOD_(S32, get_entity_id)(U32 index) = 0;										// the ENTITY_ID of the Nth entity, K_ENTITY_INVALID_INDEX past the end
	// get_entity_data... methods return a pointer which may be cast to the appropriate entity type if the the entity_type is correct
	DEFMETHOD_(const ThornEntity*, get_entity_data_by_index)(U32 index) = 0;			// get entity data by INDEX
	DEFMETHOD_(const ThornEntity*, get_entity_data)(S32 entity_id) = 0;					// get entity data by ENTITY_ID
	// where the script put the entity, in the space of the app
	DEFMETHOD(get_entity_position)(S32 entity_id, Vector& position) = 0;
	DEFMETHOD(get_entity_orientation)(S32 entity_id, Matrix& orientation) = 0;
	// bind/release entity interfaces
	DEFMETHOD(bind_entity)(U32 index, IDAComponent* entityInterface) = 0;				// bind the interfaces that the app wants thorn to control
	DEFMETHOD(release_entity)(U32 index) = 0;											// release all bound interfaces (thorn will no longer control the entity)

	// methods to look at the script events
	DEFMETHOD_(U32, get_event_count)(void) = 0;											// get the event count
	DEFMETHOD_(const ThornEvent*, get_event_data_by_index)(U32 index) = 0;				// get event data by INDEX
	DEFMETHOD_(const ThornEvent*, get_event_data)(S32 event_id) = 0;					// get event data by EVENT_ID

	// general script control methods
	DEFMETHOD_(U32, get_duration)(void) = 0;											// get the script duration
	// all updating will stop when the duration is reached, no pending events will happen
	DEFMETHOD(set_duration)(U32 newDuration) = 0;										// set the duration
	DEFMETHOD_(U32, get_current_time)(void) = 0;										// get the script's current time
	virtual GENRESULT set_looping(bool state) = 0;										// loop the entire script (not DACOM_API, as shipped)
	DEFMETHOD_(ThornState, get_current_state)(void) = 0;								// get the state of the script
	DEFMETHOD(start)(U32 startTime = 0) = 0;											// start playing the script with offset startTime
	DEFMETHOD(stop)(void) = 0;															// stop the script (doesn't reset the script)
	DEFMETHOD(pause)(void) = 0;															// pause the script (resume will continue at the point pause was called)
	DEFMETHOD(resume)(U32 resumeTime) = 0;												// resume playback
	DEFMETHOD(update)(S32 deltaTime) = 0;												// update the script to time (get_current_time() + deltaTime)

	// these methods set/get user data that can be read from the script and/or added at runtime by the app
	// float properties: there are none any more. The counts are 0 and the calls fail.
	DEFMETHOD_(U32, get_entity_user_value_count)(U32 entityIndex) = 0;
	DEFMETHOD_(const char*, get_entity_user_value_name)(U32 entityIndex, U32 propertyIndex) = 0;
	DEFMETHOD(get_entity_user_value)(U32 entityIndex, const char* propertyName, SINGLE& value) = 0;
	DEFMETHOD(set_entity_user_value)(U32 entityIndex, const char* propertyName, SINGLE value) = 0;
	// string properties (the "userprops" of an entity; the names do not care about case)
	DEFMETHOD_(U32, get_entity_user_string_count)(U32 entityIndex) = 0;										// get the number of user strings
	DEFMETHOD_(const char*, get_entity_user_string_name)(U32 entityIndex, U32 propertyIndex) = 0;			// get the name of the Nth user string
	DEFMETHOD(get_entity_user_string)(U32 index, const char* propertyName, const char*& string) = 0;		// get a named string for this entity
	DEFMETHOD(set_entity_user_string)(U32 index, const char* propertyName, const char* string) = 0;			// set a named string for this entity

	// entity editing methods
	//	add/remove thorn entities
	//	existing events cannot reference added events, new events can reference all existing (loaded + added) entities
	DEFMETHOD(add_entity)(ThornEntity& entity, S32& entity_id) = 0;						// add an entity to thorn
	//	removing an entity will remove all existing events that reference the removed entity
	DEFMETHOD(remove_entity)(S32 entity_id) = 0;										// remove an entity
	DEFMETHOD(set_entity_data)(U32 entity_id, ThornEntity& entity) = 0;					// set entity specific data

	// methods to manipulate the script events
	DEFMETHOD(add_event)(ThornEvent& event, S32& event_id) = 0;							// add a new event
	DEFMETHOD(remove_event)(S32 event_id) = 0;											// remove an event

	// where the strings of the user events are kept (the engine counts a reference)
	DEFMETHOD(set_user_event_strings)(IUserEventStrings* strings) = 0;

	// methods to control (extend) reading/writing of thorn files
	DEFMETHOD(set_script_reader)(ScriptFileReader* parser) = 0;							// provide a new object thorn will use to read a script
	DEFMETHOD(set_script_writer)(ScriptFileWriter* writer) = 0;							// provide a new object thorn will use to write a script

	// load/save the file creating a filesys from a file name
	DEFMETHOD(load_script)(const char* string) = 0;
	DEFMETHOD(save_script)(const char* string) = 0;
};

//--------------------------------------------------------------------------//
// Structure definitions: entities
//--------------------------------------------------------------------------//

// structure passed to app from thorn containing entity data
// structure passed to thorn from app when creating a new entity
// (the struct of the entity type, which starts with this one)

const S32 K_ENTITY_INVALID_INDEX = -1;
struct ThornEntity
{
	ThornEntityType		m_entityType;		// type
	U32					m_thornFlags;		// thorn specific flags, ENTITY FLAG:s are part of the event data
	Vector				m_position;			// current position
	Matrix				m_orientation;		// current orientation
	const char*			m_label;			// name
	const char*			m_templateName;		// name of the database template used for this entity
	U8					m_lightGroup;		// "lt_grp"
	S8					m_sortGroup;		// "srt_grp"
	U8					m_userFlag;			// "usr_flg"
};

// K_ENTITY_MARKER and K_ENTITY_HARDPOINT are plain ThornEntity.

// K_ENTITY_COMPOUND, K_ENTITY_DEFORMABLE
struct ThornCompoundEntity : public ThornEntity
{
	SINGLE				floor_height;
};

// used to create an entity and for initial properties
struct ThornCameraProperties
{
	float h_fov;							// horizontal FOV
	float near_plane;						// near plane distance.
	float far_plane;						// far plane distance.
	float hvaspect;							// near_plane_w / near_plane_h
};

// K_ENTITY_CAMERA, K_ENTITY_MONITOR
struct ThornCameraEntity : public ThornEntity
{
	ThornCameraProperties props;
};

// light property_mask bit positions correspond to these indices
enum LightPropertyIndex
{
	K_LIGHT_COLOR = 0,
	K_LIGHT_DIRECTION,
	K_LIGHT_RANGE,
	K_LIGHT_CUTOFF,
	K_LIGHT_ON,
	K_LIGHT_INFINITE,
	K_LIGHT_ATTEN,
	K_LIGHT_THETA,
	K_LIGHT_TYPE,
	K_LIGHT_SPECULAR,
	K_LIGHT_AMBIENT,
	K_LIGHT_DIFFUSE,
	K_LIGHT_NUM_PROPERTIES
};

// used to create an entity and for initial properties: the properties of
// ILightControl, and the Direct3D light they stand for
struct ThornLightProperties
{
	LightRGB color;							// 0 - 255
	Vector direction;
	SINGLE range;
	SINGLE cutoff;							// degrees; negative: a point light
	BOOL32 on;
	BOOL32 infinite;
	D3DLIGHT8 d3d_light;
};

// K_ENTITY_LIGHT
struct ThornLightEntity : public ThornEntity
{
	ThornLightProperties props;
};

// audio property_mask bit positions correspond to these indices
enum AudioPropertyIndex
{
	K_AUDIO_ATTENUATION = 0,
	K_AUDIO_PAN,
	K_AUDIO_DMIN,
	K_AUDIO_DMAX,
	K_AUDIO_AIN,
	K_AUDIO_AOUT,
	K_AUDIO_ATOUT,
	K_AUDIO_RMIX,
	K_AUDIO_NUM_PROPERTIES
};

// (the members go by the names the scripts have for them)
struct ThornAudioProperties
{
	SINGLE attenuation;
	SINGLE pan;
	SINGLE dmin;
	SINGLE dmax;
	U32 ain;
	U32 aout;
	SINGLE atout;
	SINGLE rmix;
};

// K_ENTITY_SOUND
struct ThornSoundEntity : public ThornEntity
{
	ThornAudioProperties props;
};

// fog property_mask bit positions correspond to these indices
enum FogPropertyIndex
{
	K_FOG_ON = 0,
	K_FOG_TABLE,
	K_FOG_COLOR,
	K_FOG_MODE,
	K_FOG_START,
	K_FOG_END,
	K_FOG_DENSITY,
	K_FOG_NUM_PROPERTIES
};

// (the members go by the names the scripts have for them)
struct ThornFogProperties
{
	bool fogon;
	bool fogtable;
	LightRGB fogcolor;						// 0 - 255
	U32 fogmode;							// F_NONE 0, F_EXP 1, F_EXP2 2, F_LINEAR 3
	SINGLE fogstart;
	SINGLE fogend;
	SINGLE fogdensity;
};

struct SceneEntityProperties
{
	LightRGB ambient;
	U32 duration;							// the duration of the script
	U32 start_time;
	Axis up;								// K_AXIS_UNDEFINED while the script has not said
	Axis front;
	ThornFogProperties fog;
};

// K_ENTITY_SCENE, K_ENTITY_SUB_SCENE
struct ThornSceneEntity : public ThornEntity
{
	SceneEntityProperties props;
};

// The path itself is a component (see SplinePath.h). The engine counts a
// reference on it for as long as it keeps the properties.
struct MotionPathProps
{
	const char* path_type;					// the CLSID of the path component
	IPersistString* path;
};

// K_ENTITY_MOTION_PATH
struct ThornMotionPathEntity : public ThornEntity
{
	MotionPathProps props;
};

// K_ENTITY_PSYS
struct ThornPSysEntity : public ThornEntity
{
	SINGLE				sparam;
};

//--------------------------------------------------------------------------//
// Structure definitions: events
//--------------------------------------------------------------------------//

// structure passed to app from thorn containing event data
// structure passed to thorn from app when creating a new event
// (the struct of the event type, which starts with this one; the engine makes
// its own copy, with the strings)

const S32 K_EVENT_INVALID_INDEX = -1;
struct ThornEvent
{
	ThornEventType		event_type;			// type of event
	U32					event_time;			// starting time
	U32					thorn_flags;		// thorn specific flags
	U32					event_flags;		// event_type specific flags
	U32					user_info;			// this is persisted over the life of the event and can be set and retrieved by the user
	S32					event_id;			// unique id of an event instance
	S32					duration;			// duration
	S32					entity_index1;		// entity index (unique id) that the app can use to refernce the entity
	S32					entity_index2;		// entity index (unique id) that the app can use to refernce the entity
	IParamCurve*		param_curve;		// how the event progresses over its duration; NULL: evenly (counted by the engine)
	int					pcurve_period;		// > 0: the curve is a table of this many steps of one millisecond, played over and over
};

struct ThornUserEvent : public ThornEvent
{
	U32					unknown2C;			// always 0 in the events of a script
};

struct ThornSetCameraEvent : public ThornEvent
{
};

struct ThornSoundEvent : public ThornEvent
{
	U32					start_time;			// ms offset to start sample with
};

struct ThornMotionEvent : public ThornEvent
{
	float				start_time;			// starting offset into this motion
	float				transition_duration;// transition duration
	float				time_scale;			// time scale
	float				weight;				//
	const char*			script_name;		// name of motion to start
	// Compound Specific data
	bool				overlay;			//
	// Deformable Specific data
	float				heading;			//
	const char*			locked_bone;		//
	// Compound Specific data
	float				translation_scale;	//
	const Transform*	start_xform;
};

struct ThornIKEvent : public ThornEvent
{
	U32					ik_id;				// id used to identify a specific ik event (so that start_ik, update_ik, and stop_ik can determine which ik is being referenced)
	U32					count_to_root;		// how far up the chain to modify w/ the ik_event
	Axis				up;					// which Axis is up
	Axis				front;				// which Axis is front
	SINGLE				damping_factor;		// damping factor
	bool				point_at;			// should this ik motion affect the end_effector by looking at the target OR
	bool				move_to;			// by moving to the target
	SINGLE				transition_duration;// transition duration
	const char*			end_effector;		// end effector of this ik chain
	const char*			target_part;		// what of the target entity the chain goes for, if not the entity itself
	U32					target_type;		// K_TARGET_...
	Transform			end_effector_xform;	// where the end effector was at the last step, in the space of the scene

	ThornIKEvent(void)
	{
		ik_id = (U32)(size_t)this;
		count_to_root = 0;
		up = kYAxis;
		front = kNZAxis;
		damping_factor = 1.0f;
		point_at = false;
		move_to = false;
		transition_duration = 1.0f;
		end_effector = 0;
		target_part = 0;
		target_type = K_TARGET_ROOT;
	}
};

struct ThornAttachEntityEvent : public ThornEvent
{
	Vector				offset;				// position offset from the target for the attached entity
	U32					target_type;		// K_TARGET_...
	Axis				up;					// for lookat
	Axis				front;
	const char*			target_part;		// what of the target entity to attach to, if not the entity itself
};

struct ThornConnectHardpointsEvent : public ThornEvent
{
	const char*			hardpoint;
	const char*			parent_hardpoint;
};

struct ThornPathAnimEvent : public ThornEvent
{
	SINGLE				start_percent;		// starting path percent
	SINGLE				stop_percent;		// stop path percent
	SINGLE				length;				// percent length of animation (stop_percent - start_percent)
	Vector				offset;				// position offset from the path for the connected entity
	Axis				up;					// for lookat
	Axis				front;
};

struct ThornSubSceneEvent : public ThornEvent
{
	float				start_time;			// where in its script the sub-scene starts
};

struct ThornPSysEvent : public ThornEvent
{
};

struct ThornSubtitleEvent : public ThornEvent
{
	U32					strid;				// the string resource to show
};

struct ThornFloorHeightAnimEvent : public ThornEvent
{
	SINGLE				floor_height;		// the height to go to
	const char*			target_part;		// with a second entity: what of it gives the height, if not the entity itself
	U32					target_type;		// K_TARGET_...
};

// Property animations go from the value a property has when the event starts
// to the target of the event.
struct ThornPropertyAnimEvent : public ThornEvent
{
	U32 property_mask;						// masks indicates the properties that will be animated
};

// property animation event affecting light properties
struct ThornLightPropertyAnimEvent : public ThornPropertyAnimEvent
{
	ThornLightProperties target_props;
};

// camera property_mask bit positions correspond to these indices
enum CameraPropertyIndex
{
	K_CAMERA_HFOV = 0,
	K_CAMERA_NEAR,
	K_CAMERA_FAR,
	K_CAMERA_ASPECT,
	K_CAMERA_NUM_PROPERTIES
};

struct ThornCameraPropertyAnimEvent : public ThornPropertyAnimEvent
{
	ThornCameraProperties target_props;
};

// spatial property_mask bit positions correspond to these indices
enum SpatialPropertyIndex
{
	K_SPATIAL_POSITION = 0,
	K_SPATIAL_ORIENTATION,
	K_SPATIAL_AXIS_ROTATION,
	K_SPATIAL_NUM_PROPERTIES
};

struct ThornSpatialProperties
{
	Transform xform;			// position and orientation in std form
	Quaternion orientation;		// orientation in quaternions
};

// Spatial property animation event
// SET this events thorn_flags to include THORN_QUATERNION_ORIENTATION if you want ThornSpatialProperties.orientation value to be used
struct ThornSpatialPropertyAnimEvent : public ThornPropertyAnimEvent
{
	ThornSpatialProperties target_props;
	SINGLE				axisrot_angle;		// K_SPATIAL_AXIS_ROTATION: how far to turn, degrees,
	Axis				axisrot_axis;		// and around which axis (of the scene; a negative one: of the entity)
	const char*			target_part;		// with a second entity: what of it to go for, if not the entity itself
	U32					target_type;		// K_TARGET_...
};

// (mask bit 0: sparam)
struct ThornPSysPropertyAnimEvent : public ThornPropertyAnimEvent
{
	SINGLE				sparam;
};

struct ThornAudioPropertyAnimEvent : public ThornPropertyAnimEvent
{
	ThornAudioProperties target_props;
};

struct ThornFogPropertyAnimEvent : public ThornPropertyAnimEvent
{
	ThornFogProperties target_props;
};

// reverb property_mask bit positions correspond to these indices
enum ReverbPropertyIndex
{
	K_REVERB_ENV = 0,
	K_REVERB_VOL,
	K_REVERB_DECAY,
	K_REVERB_DAMPING,
	K_REVERB_NUM_PROPERTIES
};

// (the members go by the names the scripts have for them)
struct ThornReverbProperties
{
	U32 env;
	SINGLE vol;
	SINGLE decay;
	SINGLE damping;
};

struct ThornReverbPropertyAnimEvent : public ThornPropertyAnimEvent
{
	ThornReverbProperties target_props;
};

//--------------------------------------------------------------------------//
// Reading and writing script files
//--------------------------------------------------------------------------//

// What reads a script file for the engine. The engine makes one of its own
// (for Lua scripts) for the duration of read_script_file unless the app has
// provided another with set_script_reader.
struct ScriptFileReader
{
	ScriptFileReader(void)
	{
		entity_count = 0;
		event_count = 0;
		duration = 0;
	}

	virtual ~ScriptFileReader(void)
	{
	}

	virtual U32 get_entity_count(void)
	{
		return entity_count;
	}

	virtual U32 get_event_count(void)
	{
		return event_count;
	}

	virtual U32 get_duration(void)
	{
		return duration;
	}

	// reads the file and counts what is in it
	virtual GENRESULT read(IFileSystem* file) = 0;

	// hands the entities and then the events of the script to the engine
	// (add_entity, add_event); reads the file first if that has not happened
	virtual GENRESULT parse(IFileSystem* file, IScriptEngine* engine, IUserEventStrings* strings) = 0;

protected:

	U32		entity_count;
	U32		event_count;
	U32		duration;
};

// What writes a script file for the engine. The engine makes one of its own
// (which writes a Lua script) for the duration of write_script_file unless
// the app has provided another with set_script_writer. It tells the writer
// the three numbers and then has it write.
struct ScriptFileWriter
{
	ScriptFileWriter(void)
	{
		entity_count = 0;
		event_count = 0;
		duration = 0;
	}

	virtual void set_entity_count(U32 count) = 0;
	virtual void set_event_count(U32 count) = 0;
	virtual void set_duration(U32 ms) = 0;
	virtual GENRESULT write(IFileSystem* file, IScriptEngine* engine, IUserEventStrings* strings) = 0;

protected:

	U32		entity_count;
	U32		event_count;
	U32		duration;
};

#endif // THORNINTERFACE_H
