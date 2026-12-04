#pragma once

#ifndef __ICHANNEL2_H
#define __ICHANNEL2_H

#include <DACOM.h>

#include <x86math/3dMath.h>		// Vector, Quaternion, slerp

#include "EventIterator.h"

/*
 * IChannel2.h
 *
 * The archetype of an animation channel: the key frames of one target, read
 * from a file system. The ChannelArchetype component of engbase.dll
 * implements it. Channel archetypes are reference counted: the ones
 * IAnimation::enumerate_channels and IChannel::get_channel_archetype hand out
 * have to be released.
 *
 * Conquest's <IChannel2.h>. Against the Conquest interface get_timed_data_pair
 * is new. Channel files can hold their frames in packed forms too; a channel
 * archetype unpacks them when it loads, so that the data types below are all
 * its clients ever see.
 */

struct IFileSystem;

typedef U32 Offset;

const unsigned int DT_FLOAT = 1;
const unsigned int DT_VECTOR = 2;
const unsigned int DT_QUATERNION = 4;
const unsigned int DT_EVENT = 8;

#define CLSID_ChannelArchetype "ChannelArchetype"
#define IID_IChannel2 DACOM_MAKE_IID("ChannelArchetype")
DACOM_INTERFACE(IChannel2, IID_IChannel2);

struct DACOM_NO_VTABLE IChannel2 : public IDAComponent
{
	DEFMETHOD(load)(IFileSystem*) = 0;

	DEFMETHOD(get_duration)(SINGLE&) const = 0;
	DEFMETHOD(get_data_type)(U32&) const = 0;

	//input range [0..get_duration ()]
	DEFMETHOD(get_data_pair)(SINGLE, const void*&, const void*&, SINGLE& ratio) const = 0;

	//the same, with the times of the two frames.
	DEFMETHOD(get_timed_data_pair)(SINGLE, const void*&, const void*&, SINGLE& basetime, SINGLE& nexttime, SINGLE& ratio) const = 0;

	DEFMETHOD(get_data_at_extreme)(bool end, const void*&) const = 0;

	//input range [0..get_duration ()], t0 <= t1. does not report events defined at time t0 or t1.
	//'eventcnt' is number of events during elapsed time
	//(may be larger than entries).
	DEFMETHOD(get_events)(SINGLE t0, SINGLE t1, EventIterator::Event[], U32 entries, U32& eventcnt) const = 0;
	DEFMETHOD(get_events_at_time)(SINGLE, EventIterator::Event[], U32 entries, U32& eventcnt) const = 0;
};

// The size of one frame of a channel of the given data type.
inline size_t GetFrameSize (U32 t)
{
	size_t result = 0;

	if (DT_FLOAT & t)
	{
		result += sizeof (SINGLE);
	}
	if (DT_VECTOR & t)
	{
		result += sizeof (Vector);
	}
	if (DT_QUATERNION & t)
	{
		result += sizeof (Quaternion);
	}
	if (DT_EVENT & t)
	{
		result = sizeof (Offset);
	}

	return result;
}

inline SINGLE InterpolateArc (SINGLE b, SINGLE n, SINGLE ratio)
{
	//EMAURER Interpolate along the smaller of the two possible arcs.

	if (n - b < -PI)
		n += 2 * PI;
	else if (n - b > PI)
		n -= 2 * PI;

	return b + (n - b) * ratio;
}

template <typename T> T Interpolate (const T& b, const T& n, SINGLE ratio)
{
	return b + (n - b) * ratio;
}

inline Quaternion Interpolate (const Quaternion& b, const Quaternion& n, SINGLE ratio)
{
	return slerp (b, n, ratio);
}

#endif // __ICHANNEL2_H
