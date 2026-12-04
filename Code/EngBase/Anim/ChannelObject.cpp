#include "EngBase.h"

#include "ChannelObject.h"

/*
 * ChannelObject.cpp
 *
 * The instances of animation channels. See ChannelObject.h.
 */

using namespace Channel;

//

void Object::init(void)
{
	root = INVALID_INSTANCE_INDEX;
	playback_head = 0.0;
	flags = 0;
	time_scale = 1.0;
	weight = 1.0;
	suspended = false;
	finished = false;
	updated = false;
	active = false;
	translation_scale = 1.0;
}

//

Object::Object (IChannel2* _archetype) : ctrl(NULL), archetype(_archetype)
{
	init();
}

//

Object::Object (IVirtualChannel * _ctrl) : ctrl(_ctrl), archetype(NULL)
{
	init();
}

//

Object::~Object (void)
{
}

//

U32 Object::get_data_type (void) const
{
	return DT_EVENT;
}

//

bool Object::start (const StartParms& parms)
{
	bool result = legal_start_parms_p (parms);

	if (result)
		start_without_error_check (parms);

	return result;
}

//

bool Object::set_target (const Target& tgt, INSTANCE_INDEX _root)
{
	target = tgt;
	root = _root;

	bool result;

	if (ctrl)
	{
		result = true;
	}
	else
	{
		result = false;
		//verify that the outputs of this animation are appropriate for the
		//object that is being controlled.

		U32 data_type;
		archetype->get_data_type (data_type);

		if (target.type == JOINT && g_engine)
		{
			S32 data_size = 0;
			const JointInfo *ji;

			if( (ji = g_engine->get_joint_info( target.joint )) != NULL ) {
				data_size = ji->get_state_vector_size();
			}

			result = (data_size * sizeof (SINGLE) == GetFrameSize (data_type));
		}
		else if (target.type == EVENT)
			result = (data_type == DT_EVENT);
		else
			result = (GetFrameSize (data_type) == (sizeof (Quaternion) + sizeof (Vector)));
	}

	return result;
}

//

void Object::start_without_error_check (const StartParms& parms)
{
	flags = parms.flags;
	time_scale = parms.time_scale;
	weight = parms.weight;
	translation_scale = parms.translation_scale;

	set_current_time (parms.start_time);

	suspended = finished = 0;
}

//

bool Object::legal_start_parms_p (const StartParms& parms)
{
	//is the specified starting time between the beginning and ending points of the animation?

	if (parms.start_time != Animation::END &&
		parms.start_time != Animation::BEGIN &&
		parms.start_time != Animation::CUR)
	{
		//(a virtual channel has no archetype to ask; the shipped code asks it anyway)
		if (!archetype)
			return parms.start_time >= 0.0f;

		SINGLE dur;
		archetype->get_duration (dur);

		return parms.start_time <= dur && parms.start_time >= 0.0f;
	}
	else
		return true;
}

//

bool Object::set_current_time (float t)
{
	bool result = true;

	if (t == Animation::END)
	{
		//(as above: nothing to ask for a virtual channel)
		if (archetype)
			playback_head = get_duration ();
	}
	else if (t == Animation::BEGIN)
		playback_head = 0.0;
	else if (t == Animation::CUR)
	{
		// the head stays where it is
	}
	else if (t < 0.0f)
		result = false;
	else
		playback_head = t;

	return result;
}

//

void Object::suspend(void)
{
	suspended = 1;

	if (archetype)
	{
		U32 data_type;
		archetype->get_data_type (data_type);

		if (data_type != DT_EVENT)
		{
		// Be sure current stored result is correct.
			float ratio;

			const void* baseval;
			const void* nextval;

			float time = playback_head;

			if (finished)
			{
				if (is_backwards ())
					time = 0;
				else
				{
					SINGLE dur;
					archetype->get_duration (dur);

					time = dur;
				}
			}

			//(the shipped code uses whatever is in the pointers if the time is
			//not one of the channel's)
			if (archetype->get_data_pair (time, baseval, nextval, ratio) == GR_OK)
				interpolate_and_store(baseval, nextval, ratio);
		}
	}
}

//

// The archetype counts the events it had no room for as well. They are lost:
// 'cnt' never goes past the buffer. (The shipped code adds them up and goes on
// to write behind the buffer.)
//
int Object::deal_with_events(float t0, float t1, unsigned int incl, EventIterator::Event events[], unsigned int buflen, U32& cnt)
{
	//EMAURER does the end of the tape have to be dealt with

	int result = 0;

	float dur;
	archetype->get_duration (dur);

	bool xition = (is_backwards ()) ? (t1 <= 0.0) : (t1 >= dur);

	if (xition)
	{
		//EMAURER how far it is to the end of the tape
		float to_end;
		if (is_backwards())
		{
			to_end = 0.0f - t0;
		}
		else
		{
			to_end = dur - t0;
		}

		U32 addnl = 0;

		//EMAURER should event reporting include the end times?
		if (incl & INCL_T0)
		{
			archetype->get_events_at_time (t0, events, buflen, addnl);

			cnt = Tmin (cnt + addnl, (U32) buflen);
		}

		//EMAURER could be starting at end of tape and playing forwards
		if (to_end != 0.0f)
		{
			float local_end = t0 + to_end;

			archetype->get_events (t0, local_end, events + cnt, buflen - cnt, addnl);

			cnt = Tmin (cnt + addnl, (U32) buflen);

			if (incl & INCL_T1)
			{
				archetype->get_events_at_time (local_end, events + cnt, buflen - cnt, addnl);

				cnt = Tmin (cnt + addnl, (U32) buflen);
			}
		}

		if (flags & LOOP)
		{
			addnl = 0;

			if (is_backwards ())
				deal_with_events (dur, dur + t1, INCL_T1|INCL_T0, events + cnt, buflen - cnt, addnl);
			else
				deal_with_events (0.0, t1 - dur, INCL_T0|INCL_T1, events + cnt, buflen - cnt, addnl);

			cnt = Tmin (cnt + addnl, (U32) buflen);
		}
		else if (flags & OSCILLATE)
		{
			t0 = (is_backwards ()) ? 0.0 : dur;
			t1 = t0 - t1;

			//EMAURER reverse direction.
			time_scale = -time_scale;

			addnl = 0;
			deal_with_events (t0, t1, INCL_T1, events + cnt, buflen - cnt, addnl);
			cnt = Tmin (cnt + addnl, (U32) buflen);
		}
		else
		{
			//EMAURER set to exact end.  this is important.  if client asks to restart channel
			//from current time (perhaps reverse an animation), current time should be
			//a legal value
			playback_head = (is_backwards ()) ? 0.0 : dur;

			finished = 1;
			result = ANIMATION_COMPLETE;
		}
	}
	else
	{
		//EMAURER simplest case, no tape boundaries crossed.

		U32 addnl = 0;

		if (incl & INCL_T0)
		{
			archetype->get_events_at_time (t0, events, buflen, addnl);

			cnt = Tmin (cnt + addnl, (U32) buflen);
		}

		if (t0 != t1)
		{
			addnl = 0;

			archetype->get_events (t0, t1, events + cnt, buflen - cnt, addnl);

			cnt = Tmin (cnt + addnl, (U32) buflen);

			if (incl & INCL_T1)
			{
				addnl = 0;

				archetype->get_events_at_time (t1, events + cnt, buflen - cnt, addnl);

				cnt = Tmin (cnt + addnl, (U32) buflen);
			}
		}

		playback_head = t1;
	}

	return result;
}

//

int Object::update (float dt)
{
	int result = 0;

	updated = 1;

	if (suspended || finished)
	{
		return result;
	}

// STORE Previous as well as current time.
	float t_prev = playback_head;

	//'advance' the playback head, time_scale < 0 indicates reverse playback.
	playback_head += dt * time_scale;

	if (ctrl)
	{
		result = ctrl->update(get_result_ptr(), (CHANNEL_INSTANCE_INDEX)this, target, playback_head);
	}
	else
	{
		U32 dtype;
		archetype->get_data_type (dtype);
		if (dtype == DT_EVENT)
		{
		// Events are treated a bit differently from normal data channels, which
		// only need to know which 2 keyframes we're currently between.
		// Events need to catch ALL keyframes since the last update.
		// Hence the different codepaths.

			EventIterator::Event events[EVENT_ITERATOR_MAX_EVENTS];

			//EMAURER have to run 'deal_with_events' even in case of no handler.
			//'deal...' manages playback head correctly and that should probably
			//be correct even in the absence of a handler.

			U32 cnt = 0;
			result = deal_with_events (t_prev, playback_head, INCL_T0|INCL_T1, events, EVENT_ITERATOR_MAX_EVENTS, cnt);

			if (cnt && target.event_handler)
			{
				EventIterator eit (events, cnt);
				target.event_handler->on_event ((CHANNEL_INSTANCE_INDEX)this, target.user_data, eit);
			}
		}
		else
		{
			SINGLE dur;
			archetype->get_duration (dur);

			float from_end = is_backwards () ? (playback_head - 0.0) : (dur - playback_head);

			//EMAURER has the head travelled beyond the end of the stream?
			//If so, behave differently based on the looping flags.
			if (from_end <= 0.0)
			{
				//EMAURER number of whole 'durations' elapsed
				unsigned int times = 0;

				if (dur)
					times = abs(int(from_end / dur));

				float remainder = fabs(from_end) - times * dur;

				if (flags & LOOP)
				{
					Transform T(false);

					if (target.type == OBJECT)
					{
					// Set last frame, call on_loop(), then restart.
						const void* val;

						archetype->get_data_at_extreme (!is_backwards (), val);

					// Instead of interpolating and setting position/orientation directly, compute
					// a transform which we pass to on_loop(), which modifies it as necessary.
					// We then pass it as a transform in StartParms as usual.

						interpolate_and_store(val, val, dt);

						// (a channel with an object for a target is a FullStream)
						FullStream * fs = static_cast<FullStream *> (this);
						T.set_position(fs->last_result_v);
						T.set_orientation(fs->last_result_q);

						if (target.event_handler)
						{
							target.event_handler->on_loop((CHANNEL_INSTANCE_INDEX)this, T, target.user_data);
						}
					}

					StartParms parms;
				// start at beginning (or end), then adjust playback head.
				//EMAURER why adjust playback_head later?
					parms.start_time = (is_backwards()) ? dur : 0;
					parms.time_scale = time_scale;
					parms.weight = weight;
					parms.flags = flags;
					parms.translation_scale = translation_scale;
					if (target.type == OBJECT)
					{
						parms.xform = &T;
					}

					start_without_error_check (parms);

					if (dur)
						playback_head = (is_backwards ()) ? (dur - remainder) : remainder;
				}
				else if (flags & OSCILLATE)
				{
					StartParms parms;

					//does the elapse of dt cause to run past the end of the tape
					//an even number of times? implies new direction.
					parms.time_scale = (times & 1) ? time_scale : -time_scale;

					parms.start_time = (parms.time_scale < 0) ? (dur - remainder) : remainder;
					parms.weight = weight;
					parms.flags = flags;
					parms.translation_scale = translation_scale;

					start_without_error_check (parms);
				}
				else
				{
					//set to exact end.  this is important.  if client asks to restart channel
					//from current time (perhaps reverse an animation), current time should be
					//a legal value

					playback_head = (is_backwards ()) ? 0.0 : dur;

					finished = 1;

					if (!suspended)
					{
						result = ANIMATION_COMPLETE;
					}
				}
			}
			//EMAURER no ending transition madness necessary.

			const void* baseval;
			const void* nextval;

			SINGLE ratio;

			//(the shipped code uses whatever is in the pointers if the time is
			//not one of the channel's)
			if (archetype->get_data_pair (playback_head, baseval, nextval, ratio) == GR_OK)
				interpolate_and_store(baseval, nextval, ratio);
		}
	}

	return result;
}

//

void Object::interpolate_rel(void *, const void*, const void*, double) const
{
}

void Object::interpolate_and_store(const void *, const void *, double)
{
}

void Object::blend(void *, const void *, const void *, double)
{
}

//

bool FloatStream::set_target (const Target& tgt, INSTANCE_INDEX _root)
{
	bool result = Object::set_target (tgt, _root);

	if (result)
	{
		const JointInfo *ji;

		if( (ji = g_engine->get_joint_info( tgt.joint )) != NULL ) {
			target_joint_type = ji->type;
		}
	}

	return result;
}

//

U32 FloatStream::get_data_type (void) const
{
	return DT_FLOAT;
}

//

void FloatStream::interpolate_and_store(const void* baseval, const void* nextval, double ratio)
{
	blend(&last_result, baseval, nextval, ratio);
}

//

void FloatStream::blend(void * dst, const void * baseval, const void * nextval, double ratio)
{
	float* r = (float*) dst;

	if (JT_REVOLUTE == target_joint_type)
	{
		//if the joint is revolute, interpolate along the smaller of
		//the two possible arcs.

		*r = InterpolateArc (*(const float*)baseval, *(const float*)nextval, (SINGLE) ratio);
	}
	else
		*r = Interpolate (*(const float*)baseval, *(const float*)nextval, (SINGLE) ratio);

	*r *= weight;
}

//

U32 QuatStream::get_data_type (void) const
{
	return DT_QUATERNION;
}

//

void QuatStream::interpolate_and_store(const void* baseval, const void* nextval, double ratio)
{
	blend(&last_result, baseval, nextval, ratio);
}

//

void QuatStream::blend(void * dst, const void * baseval, const void * nextval, double ratio)
{
	Quaternion* r = (Quaternion*) dst;

	*r = slerp (*(const Quaternion*)baseval, *(const Quaternion*)nextval, (SINGLE) ratio);

	if (weight != 1.0f)
	{
		Quaternion I; I.set_identity();
		*r = slerp(I, *r, weight);
	}
}

//

void FullStream::interpolate_rel(void * dst, const void* baseval, const void* nextval, double ratio) const
{
	float * result = (float *) dst;

	(const_cast<FullStream*> (this))->blend(result, baseval, nextval, ratio);

	if (weight != 1.0f)
	{
		Quaternion I; I.set_identity();
		*((Quaternion *) &result[3]) = slerp(I, *((Quaternion *) &result[3]), weight);
	}
}

//

void FullStream::interpolate_and_store(const void* baseval, const void* nextval, double ratio)
{
	float u[7];
	interpolate_rel(u, baseval, nextval, ratio);

	Vector * p = (Vector *) &u[0];
	Quaternion * o = (Quaternion *) &u[3];

	if (target.type == OBJECT)
	{
		Vector offset = *p * (translation_scale * weight);
		last_result_v = start_ornt * offset + start_pos;
		last_result_q =  Quaternion(start_ornt) * *o;
	}
	else if (target.type == JOINT)
	{
		last_result_v = *p;
		last_result_q = *o;
	}
}

//

void FullStream::blend(void * dst, const void * base, const void * next, double ratio)
{
	float * u = (float *) dst;
	const float * u0 = (const float *) base;
	const float * u1 = (const float *) next;

	*((Vector *) &u[0]) = lerp(*((const Vector *) &u0[0]), *((const Vector *) &u1[0]), (float) ratio);
	*((Quaternion *) &u[3]) = slerp(*((const Quaternion *) &u0[3]), *((const Quaternion *) &u1[3]), (SINGLE) ratio);
}

//

Vector FullStream::get_translation(float dt) const
{
// compute amount of translation over duration:

	dt *= time_scale;	// correct?

	float dur;
	archetype->get_duration(dur);

	Vector total_xlat(0, 0, 0);

	float t0 = playback_head;
	float t1 = (is_backwards()) ? t0 - dt : t0 + dt;

	bool overrun;
	if (is_backwards())
	{
		overrun = t1 < 0;
	}
	else
	{
		overrun = t1 > dur;
	}

	Vector offset0, offset1;

	const void* baseval;
	const void* nextval;
	SINGLE ratio;

	//(the shipped code only looks at the result of the last of these requests)
	if (archetype->get_data_pair (t0, baseval, nextval, ratio) != GR_OK)
		return total_xlat;

	offset0 = *(const Vector*)baseval + (*(const Vector*)nextval - *(const Vector*)baseval) * ratio;
	offset0 *= weight * translation_scale;

	if (overrun && (flags & LOOP))
	{
	// ASSUMES MOTION WON'T LOOP MULTIPLE TIMES DURING TRANSITION.
	// probably wrong.

		const void* data;

		archetype->get_data_at_extreme (!is_backwards (), data);

		const Vector * last_val = (const Vector *)data;
		{
			Vector intermediate0 = *last_val * weight * translation_scale;
			total_xlat = intermediate0 - offset0;

			archetype->get_data_at_extreme (is_backwards (), data);

			const Vector * first_val = (const Vector *)data;

			Vector intermediate1 = *first_val * weight * translation_scale;

			if (is_backwards())
			{
				t1 = dur - t1;
			}
			else
			{
				t1 -= dur;
			}

			if (archetype->get_data_pair (t1, baseval, nextval, ratio) == GR_OK)
			{
				offset1 = *(const Vector*)baseval + (*(const Vector*)nextval - *(const Vector*)baseval) * ratio;
				offset1 *= weight * translation_scale;

				total_xlat += offset1 - intermediate1;
			}
		}
	}
	else
	{
		if (archetype->get_data_pair (t1, baseval, nextval, ratio) == GR_OK)
		{
			offset1 = *(const Vector*)baseval + ((*(const Vector*)nextval - *(const Vector*)baseval) * ratio);
			offset1 *= weight * translation_scale;

			total_xlat = offset1 - offset0;
		}
		else
		{
			total_xlat.set(0,0,0);	//zero length anim or problems
		}
	}

	Vector result = start_ornt * total_xlat;
	return result;
}

//

void FullStream::start_blend(float duration)
{
// compute velocity based on amount of translation over duration:
	float t0 = playback_head;
	float t1 = (is_backwards()) ? t0 - duration : t0 + duration;

	Vector p0, p1;

	const void* baseval;
	const void* nextval;

	SINGLE ratio;

	if (archetype->get_data_pair (t0, baseval, nextval, ratio) != GR_OK)
		return;

	{
		Vector p (*(const Vector*)baseval + ((*(const Vector*)nextval - *(const Vector*)baseval) * ratio));
		p *= weight * translation_scale;
		p0 = start_pos + start_ornt * p;
	}

	if (archetype->get_data_pair (t1, baseval, nextval, ratio) != GR_OK)
		return;

	{
		Vector p (*(const Vector*)baseval + ((*(const Vector*)nextval - *(const Vector*)baseval) * ratio));
		p *= weight * translation_scale;
		p1 = start_pos + start_ornt * p;
	}

	blend_velocity = (p1 - p0) / duration;
}

//

void FullStream::get_current_offset(float * abs, float * rel)
{
// Find data at current time...

	const void* baseval;
	const void* nextval;

	SINGLE ratio;

	if (finished)
	{
		if (archetype->get_data_at_extreme (!is_backwards (), baseval) != GR_OK)
			return;

		nextval = baseval;
		ratio = 0;
	}
	else
	{
		if (archetype->get_data_pair (playback_head, baseval, nextval, ratio) != GR_OK)
			return;
	}

	float u[7];
	interpolate_rel(u, baseval, nextval, ratio);

	Vector * offset = (Vector *) u;
	Vector * vrel = (Vector *) rel;
	*vrel = *offset;

	Vector * vabs = (Vector *) abs;
	*vabs = start_pos + start_ornt * *vrel;
}

//

void FullStream::adjust_start_position(const Vector & dp)
{
	start_pos += dp;
	if (suspended)
	{
	// Recompute last data based on new start position:
		suspend();
	}
}

//

void FullStream::start_without_error_check(const StartParms& parms)
{
	Object::start_without_error_check(parms);

	if (target.type == OBJECT)
	{
		const void* baseval;
		const void* nextval;

		SINGLE ratio;

		if ((parms.start_time == 0.0f) || (parms.flags & NO_XLAT_OFFSET) ||
			archetype->get_data_pair (playback_head, baseval, nextval, ratio) != GR_OK)
		{
		// used for root animation
			if (parms.xform)
			{
				start_ornt = parms.xform->get_orientation();
				start_pos = parms.xform->get_position();
			}
			else
			{
				start_ornt = g_engine->get_orientation(target.object);
				start_pos = g_engine->get_position(target.object);
			}
		}
		else
		{
		// Need to deal with translation if starting somewhere other than beginning of motion.

		// Get relative position and orientation at start time:

			Vector poffset;
			Quaternion qoffset;

			float data[7];
			interpolate_rel(data, baseval, nextval, ratio);
			poffset = *((Vector *) data) * (translation_scale * weight);
			qoffset = *((Quaternion *) (data+3));

			if (parms.xform)
			{
			// THIS SHOULD PROBABLY BE CONFIGURABLE? ???
			//
			// USING transform that someone has given us, so assume it's a heading matrix.
			// In which case we don't want to adjust by final frame's orientation.

				start_ornt = parms.xform->get_orientation();
				start_pos = parms.xform->get_position() - start_ornt * poffset;
			}
			else
			{
			// AND THIS???
				start_ornt = g_engine->get_orientation(target.object) * Matrix(qoffset).get_transpose();
				start_pos = g_engine->get_position(target.object) - start_ornt * poffset;
			}
		}
	}
	else
	{
		start_ornt.set_identity();
		start_pos.zero();
	}
}

//

void FullStream::change_position(const Vector & new_pos)
{
// Change start position.
	if (target.type == OBJECT)
	{
		Vector offset;

	// instead of using the actual position here, we should be using the
	// theoretical position based on this motion's parameters only.
		const void* baseval;
		const void* nextval;

		SINGLE ratio;

		if (archetype->get_data_pair (playback_head, baseval, nextval, ratio) != GR_OK)
			return;

		Vector p (*(const Vector*)baseval + ((*(const Vector*)nextval - *(const Vector*)baseval) * ratio));
		offset = p * weight * translation_scale;

		start_pos = new_pos - start_ornt * offset;

		last_result_v = new_pos;
	}
}

//

void FullStream::change_orientation(const Matrix & R)
{
// Change start orientation.
	if (target.type == OBJECT)
	{
		const void* baseval;
		const void* nextval;

		SINGLE ratio;

		if (archetype->get_data_pair (playback_head, baseval, nextval, ratio) != GR_OK)
			return;

		float f[7];
		interpolate_rel(f, baseval, nextval, ratio);

		Vector poffset = *((Vector *) &f[0]);
		Quaternion qoffset = *((Quaternion *) &f[3]);

	//
	// THIS CODE is complicated by the fact that the current root orientation may be the result
	// of a blend between multiple channels, as opposed to the result of this channel alone.
	//
	// Compute relative orientation as difference between current root orientation (maybe blended) and
	// desired root orientation.
	//
		Matrix Rrel = R * g_engine->get_orientation(target.object).get_transpose();

	//
	// Apply this relative orientation to the channel's current start orientation.
	//
		Matrix new_start_ornt = Rrel * start_ornt;

	//
	// Compute new start position to get it to its current position but with the
	// new orientation. Again, this is based on the current channel only, not the
	// root's global position.
	//
		Vector pos = start_pos + start_ornt * poffset;
		Vector new_start_pos = pos - new_start_ornt * poffset;

		start_pos	= new_start_pos;
		start_ornt	= new_start_ornt;

	//
	// Store results based on new start position & orientation.
	//
		last_result_v = start_pos + start_ornt * poffset;
		last_result_q = Quaternion(new_start_ornt * Matrix(qoffset));
	}
}

//

U32 FullStream::get_data_type (void) const
{
	return DT_QUATERNION | DT_VECTOR;
}

//

void VectorStream::interpolate_and_store(const void* baseval, const void* nextval, double ratio)
{
	blend(&last_result, baseval, nextval, ratio);
}

//

void VectorStream::blend(void * dst, const void * baseval, const void * nextval, double ratio)
{
	Vector* r = (Vector*) dst;

	*r = (*(const Vector*)baseval + ((*(const Vector*)nextval - *(const Vector*)baseval) * (float) ratio));
	*r *= weight * translation_scale;
}

//

U32 VectorStream::get_data_type (void) const
{
	return DT_VECTOR;
}
