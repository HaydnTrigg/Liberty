#include "EngBase.h"

#include "ChannelArch.h"

/*
 * ChannelArch.cpp
 *
 * The ChannelArchetype component. See ChannelArch.h.
 */

void* ChannelArch::read_buffer = NULL;
size_t ChannelArch::read_buffer_size = 0;
int ChannelArch::instances = 0;

//

ChannelArch::ChannelArch (void) : data (NULL), frame_size (0), duration (0.0f)
{
	header.frames = 0;
	header.capture_rate = 0.0f;
	header.type = 0;

	instances++;
}

//

ChannelArch::~ChannelArch (void)
{
	if (data)
		free (data);

	if (--instances == 0)
	{
		if (read_buffer)
		{
			free (read_buffer);
			read_buffer = NULL;
			read_buffer_size = 0;
		}
	}
}

//

GENRESULT ChannelArch::init (DACOMDESC*)
{
	return GR_OK;
}

//

inline unsigned int ChannelArch::get_num_frames (void) const
{
	return header.frames;
}

//

inline bool ChannelArch::is_packed (void) const
{
	return (header.type & DT_PACKED) != 0;
}

//

inline SINGLE ChannelArch::get_frame_time (unsigned int i) const
{
	SINGLE result;

	if (header.capture_rate >= 0.0f)
		result = (i * header.capture_rate);
	else
		result = *(SINGLE*)((const char*)data + (frame_size * i));

	return result;
}

//

const void* ChannelArch::get_frame_data (unsigned int i) const
{
	return (const char*)data + ((frame_size * i) + ((header.capture_rate < 0.0) ? sizeof (SINGLE) : 0));
}

//

GENRESULT ChannelArch::get_data_type (U32& out) const
{
	out = header.type;
	return GR_OK;
}

//

GENRESULT ChannelArch::get_duration (SINGLE& out) const
{
	out = duration;
	return GR_OK;
}

//

unsigned int ChannelArch::find_frame (SINGLE time) const
{
	unsigned int result;

	if (header.capture_rate > 0.0f)
	{
		//periodic data: no search needed.

		unsigned int last = get_num_frames () - 1;
		unsigned int next = (unsigned int)(time / header.capture_rate) + 1;

		result = Tmin (next, last);
	}
	else
	{
		unsigned int low = 0;
		unsigned int high = get_num_frames () - 1;
		unsigned int mid = high / 2;

		while (low < high)
		{
			if (get_frame_time (mid) <= time)
				low = mid + 1;
			else
				high = mid;

			mid = (low + high) / 2;
		}

		result = mid;
	}

	return result;
}

//

GENRESULT ChannelArch::load (IFileSystem* fs)
{
	if (!fs)
		return GR_INVALID_PARMS;

	DWORD bytes_read;

	DAFILEDESC desc ("Header");
	desc.lpImplementation = "DOS";

	HANDLE hndl;
	hndl = fs->OpenChild (&desc);

	if (hndl == INVALID_HANDLE_VALUE)
		return GR_FILE_ERROR;

	PersistChannelHeader hdr;

	BOOL r = fs->ReadFile (hndl, &hdr, sizeof (hdr), &bytes_read);

	fs->CloseHandle (hndl);

	if (!r || (bytes_read != sizeof (hdr)))
		return GR_FILE_ERROR;

	header = hdr;

	frame_size = GetFileFrameSize (header.type);

	//if the capture rate is less than 0.0 then the data is not periodic.
	//in that case each frame consists of a time value of type float and
	//the data.
	if (header.capture_rate < 0.0)
		frame_size += sizeof (SINGLE);

	desc.lpFileName = "Frames";

	hndl = fs->OpenChild (&desc);

	if (INVALID_HANDLE_VALUE == hndl)
		return GR_FILE_ERROR;

	unsigned int malloc_size = fs->GetFileSize (hndl);

	//sanity check on the data size
	if ((header.type != DT_EVENT) &&
		(malloc_size != frame_size * header.frames))
	{
		fs->CloseHandle (hndl);
		return GR_GENERIC;
	}

	if (data)
	{
		free (data);
		data = NULL;
	}

	//packed frames are read into the shared buffer and expanded from there;
	//plain ones are read into their place.

	void* raw;

	if (is_packed ())
	{
		if (malloc_size > read_buffer_size)
		{
			read_buffer = realloc (read_buffer, malloc_size);
			read_buffer_size = read_buffer ? malloc_size : 0;
		}

		raw = read_buffer;
	}
	else
		raw = data = malloc (malloc_size);

	if (!raw)
	{
		fs->CloseHandle (hndl);
		return GR_OUT_OF_MEMORY;
	}

	r = fs->ReadFile (hndl, raw, malloc_size, &bytes_read);

	fs->CloseHandle (hndl);

	if (!r || (bytes_read != malloc_size))
		return GR_FILE_ERROR;

	if (is_packed ())
	{
		unpack (raw);

		//(the shipped code carries on with the shared buffer as the frames of
		//a channel it could not expand, and frees the buffer with the channel)
		if (!data)
			return GR_GENERIC;
	}

	if (header.capture_rate < 0.0f )
	{
		//(the shipped code reads the time in front of the frames of a channel that has none)
		duration = get_num_frames () ? get_frame_time (get_num_frames () - 1) : 0.0f;
	}
	else
	{
		duration = (get_num_frames () - 1) * header.capture_rate;
	}

	return GR_OK;
}

//

#define FRACTION_16 (1.0f / 32767.0f)

// The packed frames of a file hold the same as plain ones, a position and /
// or an orientation, with either of them left out or the orientation in 16 bit
// fractions. After this the channel has plain DT_VECTOR / DT_QUATERNION
// frames, with a time in front of each one if the channel is not sampled at a
// fixed rate.
//
void ChannelArch::unpack (const void* packed)
{
	if (header.type & (DT_FLOAT | DT_EVENT))
	{
		GENERAL_FATAL ("Cannot uncompress data other than vectors and quaternions");
		return;
	}

	bool timed = (header.capture_rate < 0.0);

	//
	// what the frames have for a position
	//

	bool vector_stored = (header.type & DT_VECTOR) != 0;
	bool vector_none = (header.type & DT_VECTOR_NONE) != 0;
	bool has_vector = vector_stored || vector_none;

	if (vector_stored && vector_none)
	{
		GENERAL_FATAL ("Inconsistent specification for vector data");
		return;
	}

	//
	// what the frames have for an orientation: it is in the file as it is,
	// not at all, or packed in one way
	//

	bool quat_stored = (header.type & DT_QUATERNION) != 0;
	bool quat_none = (header.type & DT_QUATERNION_NONE) != 0;
	bool quat_3s = (header.type & DT_QUATERNION_3S) != 0;
	bool quat_3s_angle = (header.type & DT_QUATERNION_3S_ANGLE) != 0;
	bool quat_4s = (header.type & DT_QUATERNION_4S) != 0;
	bool has_quat = quat_stored || quat_none || quat_3s || quat_3s_angle || quat_4s;

	if ((int) quat_stored + (int) quat_none + (int) quat_3s + (int) quat_3s_angle + (int) quat_4s > 1)
	{
		GENERAL_FATAL ("Inconsistent specification for quaternion data");
		return;
	}

	//
	// room for the plain frames:
	//
	//	[time]					1 float, if the channel has no fixed rate
	//	[position]				3 floats
	//	[orientation]			4 floats, w first
	//

	unsigned int floats = 0;

	if (timed)
		floats = 1;

	if (has_vector)
		floats += 3;

	if (has_quat)
		floats += 4;

	SINGLE* plain = (SINGLE*) malloc (header.frames * floats * sizeof (SINGLE));

	if (!plain)
		return;

	//
	// what the channel is from here on.
	//

	header.type &= ~DT_PACKED;

	if (has_vector)
		header.type |= DT_VECTOR;

	if (has_quat)
		header.type |= DT_QUATERNION;

	frame_size = GetFrameSize (header.type);

	if (timed)
		frame_size += sizeof (SINGLE);

	//
	// frame by frame. 'src' goes through the packed frames, 'dst' through
	// the plain ones.
	//

	SINGLE* dst = plain;
	const char* src = (const char*) packed;

	auto next_float = [&src] (void)
	{
		SINGLE value;
		memcpy (&value, src, sizeof (value));
		src += sizeof (value);
		return value;
	};

	auto next_fraction = [&src] (void)
	{
		S16 value;
		memcpy (&value, src, sizeof (value));
		src += sizeof (value);
		return value * FRACTION_16;
	};

	for (unsigned int i = 0; i < header.frames; i++)
	{
		if (timed)
		{
			*dst++ = next_float ();
		}

		// position

		if (vector_stored)
		{
			*dst++ = next_float ();
			*dst++ = next_float ();
			*dst++ = next_float ();
		}
		else if (vector_none)
		{
			*dst++ = 0.0f;
			*dst++ = 0.0f;
			*dst++ = 0.0f;
		}

		// orientation

		if (quat_stored)
		{
			*dst++ = next_float ();
			*dst++ = next_float ();
			*dst++ = next_float ();
			*dst++ = next_float ();
		}
		else if (quat_none)
		{
			*dst++ = 1.0f;
			*dst++ = 0.0f;
			*dst++ = 0.0f;
			*dst++ = 0.0f;
		}
		else if (quat_3s)
		{
			//
			// the vector part is in the file; the scalar part
			// is what is missing to unit length.
			//

			SINGLE x = next_fraction ();
			SINGLE y = next_fraction ();
			SINGLE z = next_fraction ();

			//
			// w is never negative; a quaternion and its negative
			// are the same orientation.
			//

			SINGLE w = 0.0f;
			SINGLE m = z * z + y * y + x * x;

			if (m < 1.0f)
				w = sqrt (1.0f - m);

			*dst++ = w;
			*dst++ = x;
			*dst++ = y;
			*dst++ = z;
		}
		else if (quat_3s_angle)
		{
			//
			// a vector along the axis of rotation is in the
			// file. Its length is the half angle, as a
			// fraction of 90 degrees.
			//

			SINGLE x = next_fraction ();
			SINGLE y = next_fraction ();
			SINGLE z = next_fraction ();

			SINGLE w;
			SINGLE m = z * z + y * y + x * x;

			if (m > 0.0f)
			{
				m = sqrt (m);

				//
				// the vector part of the quaternion has the
				// length of the sine of the half angle.
				//

				SINGLE sine = (SINGLE) sin (PI * m * 0.5);
				SINGLE scale = sine / m;

				w = (SINGLE) sqrt (1.0 - sine * sine);

				x *= scale;
				y *= scale;
				z *= scale;
			}
			else
			{
				//
				// no rotation at all
				//

				w = 1.0f;
			}

			*dst++ = w;
			*dst++ = x;
			*dst++ = y;
			*dst++ = z;
		}
		else if (quat_4s)
		{
			//
			// all four are in the file.
			//

			SINGLE w = next_fraction ();
			SINGLE x = next_fraction ();
			SINGLE y = next_fraction ();
			SINGLE z = next_fraction ();

			//
			// 16 bits leave it a little off unit length;
			// one step towards it:
			//
			//	q' = q * (3 - |q|^2) / 2
			//

			SINGLE scale = (3.0f - (z * z + y * y + x * x + w * w)) * 0.5f;

			*dst++ = scale * w;
			*dst++ = scale * x;
			*dst++ = scale * y;
			*dst++ = scale * z;
		}
	}

	data = plain;
}

//

GENRESULT ChannelArch::get_data_pair (SINGLE time,
									const void*& baseval,
									const void*& nextval,
									SINGLE& ratio) const
{
	GENRESULT result = GR_INVALID_PARMS;

	SINGLE dur;
	get_duration (dur);

	if ((time >= 0.0) && (time <= dur))
	{
		unsigned int base = find_frame (time);

		float ft1 = get_frame_time (base);

		//base points to a frame that has time > frame_time, unless there is none

		if (!(ft1 > time))
		{
			baseval = nextval = get_frame_data (base);
			ratio = 0.0f;
		}
		else
		{
			float ft0 = get_frame_time(base - 1);

			ratio = (time - ft0) / (ft1 - ft0);

			baseval = get_frame_data(base - 1);
			nextval = get_frame_data(base);
		}

		result = GR_OK;
	}

	return result;
}

//

GENRESULT ChannelArch::get_timed_data_pair (SINGLE time,
									const void*& baseval,
									const void*& nextval,
									SINGLE& basetime,
									SINGLE& nexttime,
									SINGLE& ratio) const
{
	GENRESULT result = GR_INVALID_PARMS;

	SINGLE dur;
	get_duration (dur);

	if ((time >= 0.0) && (time <= dur))
	{
		unsigned int base = find_frame (time);

		float ft1 = get_frame_time (base);

		if (!(ft1 > time))
		{
			baseval = nextval = get_frame_data (base);
			basetime = nexttime = get_frame_time (base);
			ratio = 0.0f;
		}
		else
		{
			basetime = get_frame_time(base - 1);
			nexttime = ft1;

			ratio = (time - basetime) / (ft1 - basetime);

			baseval = get_frame_data(base - 1);
			nextval = get_frame_data(base);
		}

		result = GR_OK;
	}

	return result;
}

//

GENRESULT ChannelArch::get_data_at_extreme (bool end, const void*& val) const
{
	GENRESULT result;

	int pos = 0;

	if (end)
		pos = get_num_frames () - 1;

	if (pos < 0)
		result = GR_GENERIC;
	else
	{
		val = get_frame_data (pos);
		result = GR_OK;
	}

	return result;
}

//

GENRESULT ChannelArch::get_events_at_time (SINGLE t, EventIterator::Event out[], U32 entries, U32& eventcnt) const
{
	GENRESULT result = GR_GENERIC;

	eventcnt = 0;

	if (header.type == DT_EVENT)
	{
		result = GR_OK;

		for (unsigned int pos = 0; pos < get_num_frames (); pos++)
		{
			//EMAURER report all events generated for this time
			SINGLE valid_time = get_frame_time (pos);

			if (t == valid_time)
			{
				if (eventcnt < entries)
				{
					out[eventcnt].time = t;
					out[eventcnt].data = get_event_data (pos);
				}
				else
					result = GR_GENERIC;

				eventcnt++;
			}
		}
	}

	return result;
}

//

// The frame of an event is the offset of its data behind the frames.
const void* ChannelArch::get_event_data (unsigned int frame) const
{
	int offset = *(int*)get_frame_data (frame);

	return (const char*)data + (frame_size * header.frames) + offset;
}

//EMAURER events defined at t0 or t1 are not reported.

#define EVENT_TIME_TOLERANCE 1.0e-7f

GENRESULT ChannelArch::get_events (SINGLE t0,
									SINGLE t1,
									EventIterator::Event out[],
									U32 entries,
									U32& eventcnt) const
{
	GENRESULT result = GR_GENERIC;

	eventcnt = 0;

	if (header.type == DT_EVENT)
	{
		result = GR_INVALID_PARMS;

		SINGLE dur;
		get_duration (dur);

		SINGLE end = dur + EVENT_TIME_TOLERANCE;

		//EMAURER are the times different and in range
		if ((t0 >= -EVENT_TIME_TOLERANCE) && (t0 <= end) &&
			(t1 >= -EVENT_TIME_TOLERANCE) && (t1 <= end) &&
			(t0 != t1))
		{
			int base;
			int next;
			int add;

			//(the shipped code leaves base and next unset when no frame
			//qualifies and then walks off the frames; here they stand for "the
			//frame in front of the first" / "behind the last".)

			if (t0 < t1)
			{
				add = 1;
				base = next = -1;
				int cur = 0;

				while (true)
				{
					if (cur >= (int)get_num_frames ())
						break;
					else
					{
						float ft = get_frame_time (cur);

						if (ft <= t0)
							base = cur;

						if (ft < t1)
							next = cur;
						else
							break;

						cur++;
					}
				}

				//EMAURER base is greatest frame that is <= t0
				//EMAURER next is greatest frame that is < t1

				base++;
				next++;
			}
			else
			{
				add = -1;
				base = next = (int)get_num_frames ();
				int cur = get_num_frames () - 1;

				while (true)
				{
					if (cur < 0)
						break;
					else
					{
						float ft = get_frame_time (cur);

						if (ft >= t0)
							base = cur;

						if (ft > t1)
							next = cur;
						else
							break;

						cur--;
					}
				}

				base--;
				next--;
			}

			for (int i = base; i != next; i += add, eventcnt++)
			{
				if (eventcnt < entries)
				{
					out[eventcnt].time = get_frame_time (i);
					out[eventcnt].data = get_event_data (i);
				}
			}

			result = GR_OK;
		}
	}

	return result;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_channelArchetypeFactory = nullptr;

extern "C"
{
	/*
	 * Registers the ChannelArchetype component factory with the component
	 * manager. A channel archetype is not an aggregate: it is created with a
	 * plain DACOMDESC.
	 */
	void Register_ChannelArchetype()
	{
		IComponentFactory* factory = new DAComponentFactory<DAComponent<ChannelArch>, DACOMDESC>(CLSID_ChannelArchetype);

		ICOManager* DACOM = DACOM_Acquire();
		if (DACOM != NULL)
		{
			if (DACOM->RegisterComponent(factory, CLSID_ChannelArchetype, DACOM_NORMAL_PRIORITY) == GR_OK)
			{
				g_channelArchetypeFactory = factory;
			}
		}

		// The manager keeps its own reference.
		factory->Release();
	}

	/*
	 * Unregisters the ChannelArchetype component factory.
	 */
	void Shutdown_ChannelArchetype()
	{
		if (g_channelArchetypeFactory != nullptr)
		{
			ICOManager* DACOM = DACOM_Acquire();
			if (DACOM != NULL)
			{
				DACOM->UnregisterComponent(g_channelArchetypeFactory, CLSID_ChannelArchetype);
			}
			g_channelArchetypeFactory = nullptr;
		}
	}
}
