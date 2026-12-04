#pragma once

#ifndef __ICHANNEL_H
#define __ICHANNEL_H

#include <DACOM.h>

#include "AnimTypes.h"

/*
 * IChannel.h
 *
 * The instances of animation channels. A channel instance plays the data of
 * a channel archetype (IChannel2), or of a virtual channel the client
 * implements, onto one target: a joint, an object or an event handler. The
 * Animation component of engbase.dll implements the interface; it is queried
 * off of the engine.
 *
 * Conquest's <IChannel.h>. Against the Conquest interface both
 * create_channel_instance methods take the root of the compound as well.
 */

struct IFileSystem;
struct IChannel2;

#define IID_IChannel DACOM_MAKE_IID("IChannel")
DACOM_INTERFACE(IChannel, IID_IChannel);

//

struct DACOM_NO_VTABLE IChannel : public IDAComponent
{
	//the newly created channel is guaranteed to have it's playback head placed at time = 0;
	//'root' is the root of the compound object that the target is a part of.
	//
	//(The two overloads have to stay in this order. The compiler puts them into
	//the vtable together and in reverse: the IVirtualChannel one is first.)
	DEFMETHOD_(CHANNEL_INSTANCE_INDEX, create_channel_instance)(IChannel2*, const Animation::Target&, INSTANCE_INDEX root) = 0;
	DEFMETHOD_(CHANNEL_INSTANCE_INDEX, create_channel_instance)(Animation::IVirtualChannel * ctrl, unsigned int data_type, const Animation::Target&, INSTANCE_INDEX root) = 0;

	DEFMETHOD(destroy_channel_instance)(CHANNEL_INSTANCE_INDEX idx) = 0;

	//EMAURER increments ref count of output parm. Release () should be called on IChannel2.
	DEFMETHOD(get_channel_archetype)(CHANNEL_INSTANCE_INDEX idx, IChannel2*&) = 0;

	DEFMETHOD_(bool, start)(CHANNEL_INSTANCE_INDEX idx, Animation::StartParms* parms) = 0;
	DEFMETHOD_(bool, stop)(CHANNEL_INSTANCE_INDEX idx) = 0;

	DEFMETHOD_(float, get_current_time)(CHANNEL_INSTANCE_INDEX idx) const = 0;

	//EMAURER Animation::BEGIN or END can be used as a parameter here.
	DEFMETHOD_(bool, set_current_time)(CHANNEL_INSTANCE_INDEX idx, float time) = 0;

	DEFMETHOD_(void, set_weight)(CHANNEL_INSTANCE_INDEX idx, float weight) = 0;
	DEFMETHOD_(float, get_weight)(CHANNEL_INSTANCE_INDEX idx) const = 0;

	DEFMETHOD_(void, change_position)(CHANNEL_INSTANCE_INDEX idx, const class Vector & p) = 0;
	DEFMETHOD_(void, change_orientation)(CHANNEL_INSTANCE_INDEX idx, const class Matrix & R) = 0;

	DEFMETHOD_(bool, channel_in_use)(CHANNEL_INSTANCE_INDEX idx) const = 0;
	DEFMETHOD_(Animation::Target, get_channel_target)(CHANNEL_INSTANCE_INDEX idx) const = 0;

// SPECIAL-PURPOSE function used by IRootData::get_root_offset(). Needs to be fleshed out for
// general use.
	DEFMETHOD_(void, adjust_start_position)(CHANNEL_INSTANCE_INDEX idx, const Vector & dp) = 0;

	DEFMETHOD(is_forward)(CHANNEL_INSTANCE_INDEX idx, bool&) const = 0;
};

#endif // __ICHANNEL_H
