#pragma once

#ifndef CHANNELARCH_H
#define CHANNELARCH_H

#include "EngBase.h"
#include "IChannel2.h"
#include "PersistChannel.h"

/*
 * ChannelArch.h
 *
 * The DACOM "ChannelArchetype" component: the frames of one animation
 * channel, implementing IChannel2. A frame is a float, a vector, a
 * quaternion, a vector and a quaternion, or (for an event channel) the
 * offset of the event's data behind the frames; a channel that is not
 * sampled at a fixed rate has the time in front of every frame.
 *
 * Ported from the shipped engbase.dll (dalibs Src/Channel/channel.cpp).
 * Against the Conquest component the frames of a file can be packed (see
 * PersistChannel.h); they are expanded when the channel loads, so that the
 * rest of the component and its clients only ever see plain frames.
 */

struct ChannelArch : public IChannel2
{
	BEGIN_DACOM_MAP_INBOUND(ChannelArch)
	DACOM_INTERFACE_ENTRY2(IID_IChannel2,IChannel2)
	END_DACOM_MAP()

	ChannelArch (void);
	~ChannelArch (void);

	GENRESULT init (DACOMDESC*);

	// IChannel2
	DEFMETHOD(load) (IFileSystem*) override;

	DEFMETHOD(get_duration) (SINGLE&) const override;
	DEFMETHOD(get_data_type) (U32&) const override;

	//input range [0..get_duration ()]
	DEFMETHOD(get_data_pair) (SINGLE, const void*&, const void*&, SINGLE& ratio) const override;
	DEFMETHOD(get_timed_data_pair) (SINGLE, const void*&, const void*&, SINGLE& basetime, SINGLE& nexttime, SINGLE& ratio) const override;

	DEFMETHOD(get_data_at_extreme) (bool end, const void*&) const override;

	DEFMETHOD(get_events) (SINGLE t0, SINGLE t1, EventIterator::Event[], U32 entries, U32& eventcnt) const override;
	DEFMETHOD(get_events_at_time) (SINGLE, EventIterator::Event[], U32 entries, U32& eventcnt) const override;

protected:

	PersistChannelHeader header;

	void* data;

	//including time value for non-periodic data, in bytes
	size_t frame_size;

	//in seconds
	float duration;

	const void* get_frame_data (unsigned int) const;
	const void* get_event_data (unsigned int) const;
	SINGLE get_frame_time (unsigned int i) const;
	unsigned int get_num_frames (void) const;

	//are the frames in the file something else than plain floats, vectors and quaternions
	bool is_packed (void) const;

	//the first frame after 'time'
	unsigned int find_frame (SINGLE time) const;

	//makes plain frames of the packed ones in 'packed'. Leaves data alone if it cannot.
	void unpack (const void* packed);

	//packed frames are read into this buffer, which all archetypes share.
	static void* read_buffer;
	static size_t read_buffer_size;
	static int instances;
};

#endif // CHANNELARCH_H
