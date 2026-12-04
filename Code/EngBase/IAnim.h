#pragma once

#ifndef __IANIM_H
#define __IANIM_H

#include <DACOM.h>

#include <x86math/3dMath.h>		// Vector, Matrix, Transform

#include "AnimTypes.h"
#include "IChannel.h"

/*
 * IAnim.h
 *
 * The animation system of engbase.dll: script set archetypes (the animation
 * scripts of a file), script instances (one script playing on one compound
 * object) and the root motion of a script. The Animation component implements
 * IAnimation2 (and with it IAnimation), IChannel and IRootData; they are
 * queried off of the engine. It is not an engine component: the application
 * calls update() / update_instance() itself.
 *
 * Conquest's <IAnim.h>. Against the Conquest interfaces:
 *  - IAnimation has script_resume and script_suspend in front of script_stop;
 *  - IAnimation2 extends IAnimation instead of standing next to it, has taken
 *    over the method of IAnimation3 (which is gone) and has three methods to
 *    keep instances out of scripts;
 *  - IRootData is new.
 * Everything that uses the animation system asks for IAnimation2.
 */

struct IFileSystem;

// The animation system hands out the address of its script set as archetype
// (0 is as invalid as INVALID_SCRIPT_SET_ARCH), so it is as wide as a
// pointer, and a running number as instance.
typedef intptr_t SCRIPT_SET_ARCH;
typedef int SCRIPT_INST;

const SCRIPT_SET_ARCH INVALID_SCRIPT_SET_ARCH = -1;
const SCRIPT_INST INVALID_SCRIPT_INST = -1;

//

typedef void (__cdecl * SCRIPT_ENUM_CALLBACK)(const char* script_name, void* misc);
typedef void (__cdecl * CHANNEL_ENUM_CALLBACK) (IChannel2* obj, void* user);
typedef bool (__cdecl * CHANNEL_INSTANCE_ENUM_CALLBACK) (CHANNEL_INSTANCE_INDEX obj, void* user);

#define IID_IAnimation DACOM_MAKE_IID("IAnimation")
DACOM_INTERFACE(IAnimation, IID_IAnimation);

// The methods have to stay in this order, the overloaded ones too: the
// compiler puts overloads into the vtable together, at the place of the first
// one and in reverse (get_duration(SCRIPT_INST) is the third method).
struct DACOM_NO_VTABLE IAnimation : public IDAComponent
{
	DEFMETHOD_(SCRIPT_SET_ARCH, create_script_set_arch)(IFileSystem* fs) = 0;
	DEFMETHOD_(void, release_script_set_arch)(SCRIPT_SET_ARCH arch) = 0;

	DEFMETHOD_(float, get_duration)(SCRIPT_SET_ARCH, const char* arch_name) const = 0;

	DEFMETHOD_(void, enumerate_scripts)(SCRIPT_ENUM_CALLBACK, SCRIPT_SET_ARCH, void* misc=0) const = 0;

	//you must call Release () on all IChannel2 ptrs you receive.
	DEFMETHOD(enumerate_channels)(CHANNEL_ENUM_CALLBACK, SCRIPT_SET_ARCH, const char* name, void* user) const = 0;

	DEFMETHOD_(SCRIPT_INST, create_script_inst)(SCRIPT_SET_ARCH arch,
												INSTANCE_INDEX root,
												const char* name,
												Animation::IEventHandler * call_back = 0,
												void* user_data = 0) = 0;

	DEFMETHOD_(void, release_script_inst)(SCRIPT_INST inst) = 0;

	//EMAURER returns 0 on success, 1 if data incorrect for time submitted (such
	//as playing a script backwards that contains channels of variable length)
	//ANIMATION STILL STARTS, -1 on some other failure.

	DEFMETHOD_(int, script_start)(SCRIPT_INST inst,
									unsigned int flags=Animation::FORWARD,
									float time=Animation::CUR,
									float time_scale=1.0f,
									float transition_duration=0.0f,
									float weight=1.0f,
									float translation_scale=1.0f,
									const Transform * start_xform = 0) = 0;

	// start the script again where it is, with the flags, the scale and the weight it has.
	// same return values as script_start.
	// (Not in Conquest; the original name of this method is not known.)
	DEFMETHOD_(int, script_resume)(SCRIPT_INST inst) = 0;

	// halt the channels of the script. They keep their place on the targets.
	// (Not in Conquest; the original name of this method is not known.)
	DEFMETHOD_(void, script_suspend)(SCRIPT_INST inst) = 0;

	DEFMETHOD_(void, script_stop)(SCRIPT_INST inst) = 0;

	DEFMETHOD_(void, set_current_time)(SCRIPT_INST, float time) = 0;
	DEFMETHOD_(float, get_current_time)(SCRIPT_INST) const = 0;

// WARNING: script_is_done() is not necessarily the best way to check for the end of
// simple scripts. It takes into account transitions and other complicated situations in
// which a script's duration may have been exceeded, but the channels are still in use
// for some reason.
// For simpler cases, particularly those where you're not destroying the SCRIPT_INST yet,
// it's much cheaper to just check the start time vs. the script's duration.
	DEFMETHOD_(BOOL32, script_is_done)(SCRIPT_INST) const = 0;

	DEFMETHOD_(void, change_script_position)(SCRIPT_INST inst, const Vector & pos) = 0;
	DEFMETHOD_(void, change_script_orientation)(SCRIPT_INST inst, const Matrix & orient) = 0;

	DEFMETHOD_(BOOL32, script_contains_channel)(SCRIPT_INST script_inst, CHANNEL_INSTANCE_INDEX channel_inst) const = 0;

	DEFMETHOD_(BOOL32, get_root_data)(SCRIPT_INST script_inst, Vector & absolute, Vector & offset) const = 0;
	DEFMETHOD_(void, adjust_start_position)(SCRIPT_INST script_inst, const Vector & dpos) = 0;

	DEFMETHOD_(float, get_duration)(SCRIPT_INST inst) const = 0;

	DEFMETHOD_(BOOL32, get_instance_name)(SCRIPT_INST inst, const char *& name) const = 0;

	DEFMETHOD_(BOOL32, get_script_start_height)(SCRIPT_SET_ARCH arch, const char * name, float & start_height) const = 0;
	DEFMETHOD_(BOOL32, get_script_start_height)(SCRIPT_INST inst, float & start_height) const = 0;

// get the channel index controlling a given joint.
	DEFMETHOD_(CHANNEL_INSTANCE_INDEX, find_channel)(SCRIPT_INST inst, Animation::Target & target) = 0;

	DEFMETHOD_(void, update_instance)(INSTANCE_INDEX root, SINGLE dt) = 0;
	DEFMETHOD_(void, update)(SINGLE dt) = 0;
};


// This interface allows the loading of a subset of animations from an animation file, only if the file is in the
// "new" format.
// It extends IAnimation and shares the same archetype idenfication namespace; the Animation component returns
// the same object for both names.

#define IID_IAnimation2 DACOM_MAKE_IID("IAnimation2")
DACOM_INTERFACE(IAnimation2, IID_IAnimation2);

struct DACOM_NO_VTABLE IAnimation2 : public IAnimation
{
	// Creates a script set archive without any animations. Returns INVALID_SCRIPT_SET_ARCH on failure.
	DEFMETHOD_(SCRIPT_SET_ARCH, create_empty_script_set_arch)() = 0;

	// Load and remove scripts from a script set archetype. Loading will only work on "new" style animation files,
	// where the channel information is stored under the directory for each animation and not in a seperate
	// channels directory. Both return GR_OK on success.
	// NOTE: If there are name collisions between new animations and existing animations, the old animation will
	// not be replaced, a notice will be issued, and the function will return GR_OK. Requests to remove animations
	// that don't exist will also generate a notice but return GR_OK.
	DEFMETHOD(load_scripts)(SCRIPT_SET_ARCH arch, IFileSystem *fs, const char *nameList[], int nameCount) = 0;
	DEFMETHOD(remove_scripts)(SCRIPT_SET_ARCH arch, const char *nameList[], int nameCount) = 0;

	// This method will make the callback for each animation in the given filesystem, as long as the file system is
	// of the new format. Returns GR_OK on success.
	DEFMETHOD(enumerate_scripts_in_file)(SCRIPT_ENUM_CALLBACK, IFileSystem* fs, void* misc=0) const = 0;

	// This method returns GR_OK if the given script set archetype contains an animation whose name matches the given
	// name.
	DEFMETHOD(verify_loaded)(SCRIPT_SET_ARCH arch, const char *name) = 0;

	// This method returns the count of scripts in the given script set archetype. Returns GR_OK if the archetype
	// is valid, GR_GENERIC otherwise.
	DEFMETHOD(script_count)(SCRIPT_SET_ARCH arch, unsigned int &count) = 0;

	//EMAURER as long as the callback returns true channels are enumerated.
	DEFMETHOD(enumerate_channels2)(CHANNEL_INSTANCE_ENUM_CALLBACK, SCRIPT_INST, void* misc=0) const = 0;

	// No channel of a script that is created from now on is mapped to an excluded instance (or
	// to the joint above it). GR_GENERIC if the instance is excluded already / was not excluded.
	// (Not in Conquest; the original names of these three methods are not known.)
	DEFMETHOD(exclude_instance)(INSTANCE_INDEX inst) = 0;
	DEFMETHOD(is_instance_excluded)(INSTANCE_INDEX inst, bool& excluded) const = 0;
	DEFMETHOD(include_instance)(INSTANCE_INDEX inst) = 0;
};

// IRootData
//
// Queried off of an object implementing IAnimation.

#define IID_IRootData DACOM_MAKE_IID("IRootData")
DACOM_INTERFACE(IRootData, IID_IRootData);

struct DACOM_NO_VTABLE IRootData : public IDAComponent
{
	// Starts the script with the given parameters (as IAnimation::script_start does) just to learn
	// how far its root has moved by then, and stops it again. Returns false if the script has no root.
	DEFMETHOD_(bool, get_root_offset)(SCRIPT_INST inst,
										Vector & offset,
										unsigned int flags=Animation::FORWARD,
										float time=Animation::CUR,
										float time_scale=1.0f,
										float transition_duration=0.0f,
										float weight=1.0f,
										float translation_scale=1.0f) = 0;
};

#endif // __IANIM_H
