#pragma once

#ifndef _PERSISTCHANNEL_H_
#define _PERSISTCHANNEL_H_

#include "IChannel2.h"		// DT_*, GetFrameSize

/*
 * PersistChannel.h
 *
 * An animation channel as it is stored in a file system: a "Header" and the
 * "Frames". Conquest's <PersistChannel.h> plus the packed frame formats of
 * Freelancer's files, which a channel archetype expands when it loads (see
 * Channel/ChannelArch.cpp). The names of the packed formats are not the
 * original ones.
 */

struct PersistChannelHeader
{
	U32 frames;

		//will be < 0.0 if data is not periodic
	SINGLE capture_rate;	//32 bit quantity

		//describes the type of data.  may be an event stream or dof data.
	U32 type;
};

/*
	If the capture rate is less than 0.0 then the data is not periodic.
	In that case, each frame consists of a time value of type SINGLE and
	the position or event data for the frame.
*/

// Frame data that is not in the file as plain floats. Bits of the header's
// type next to DT_FLOAT ... DT_EVENT; a loaded channel has none of them.
const unsigned int DT_VECTOR_NONE = 0x10;			// no positions in the file: every frame is (0,0,0)
const unsigned int DT_QUATERNION_NONE = 0x20;		// no orientations in the file: every frame is the identity
const unsigned int DT_QUATERNION_3S = 0x40;			// x, y, z as 16 bit fractions; w is what makes it a unit quaternion
const unsigned int DT_QUATERNION_3S_ANGLE = 0x80;	// a vector of 16 bit fractions along the axis of rotation;
													// its length is the half angle as a fraction of 90 degrees
const unsigned int DT_QUATERNION_4S = 0x100;		// w, x, y, z as 16 bit fractions

const unsigned int DT_PACKED = DT_VECTOR_NONE | DT_QUATERNION_NONE | DT_QUATERNION_3S | DT_QUATERNION_3S_ANGLE | DT_QUATERNION_4S;

// The size of one frame of the given type in the file (without the time in
// front of the frames of a channel that is not periodic).
inline size_t GetFileFrameSize (U32 t)
{
	size_t result = GetFrameSize (t);

	if (DT_QUATERNION_3S & t)
	{
		result += 3 * sizeof (S16);
	}
	if (DT_QUATERNION_3S_ANGLE & t)
	{
		result += 3 * sizeof (S16);
	}
	if (DT_QUATERNION_4S & t)
	{
		result += 4 * sizeof (S16);
	}

	return result;
}

#endif // _PERSISTCHANNEL_H_
