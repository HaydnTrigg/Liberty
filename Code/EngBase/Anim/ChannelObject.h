#pragma once

#ifndef CHANNELOBJECT_H
#define CHANNELOBJECT_H

#include "EngBase.h"
#include "IChannel.h"
#include "IChannel2.h"

/*
 * ChannelObject.h
 *
 * The instances of animation channels: what plays the frames of a channel
 * archetype (or what a virtual channel of the client supplies) onto one
 * target. Channel::Object is an event channel and the base of the channels
 * with data, one class per kind of frame; the address of the object is the
 * CHANNEL_INSTANCE_INDEX the clients of IChannel get.
 *
 * Ported from the shipped engbase.dll (dalibs Src/Anim/channel.h).
 */

using namespace Animation;

// The engine the Animation component is aggregated into (AnimComponent.cpp).
extern IEngine* g_engine;

namespace Channel
{
	int const ANIMATION_COMPLETE = 1;

	const unsigned int INCL_T0 = 1;
	const unsigned int INCL_T1 = 2;

	class Object
	{
		protected:

			IVirtualChannel * ctrl;

			//the object that this instance is controlling
			Target target;

			//the root of the compound object the target is a part of
			INSTANCE_INDEX root;

			//current time in the animation.  when playing backwards
			//this value is decreasing
			float playback_head;

		public:
			unsigned int flags;

			COMPTR<IChannel2> archetype;

			//used to control playback rate.  when negative, playback is backwards.
			float time_scale;

			//used in blending. Defaults to 1.0.
			float weight;
			float translation_scale;

		protected:

			U32 suspended:1;
			U32 finished:1;
			U32 updated:1;

			void init(void);

		// interpolates keyframes, return just the RELATIVE offsets in "dst".
			virtual void interpolate_rel(void * dst, const void * base, const void * next, double ratio) const;

			bool legal_start_parms_p (const StartParms& parms);
			virtual void start_without_error_check (const StartParms& parms);

		// collect all events within the time interval specified.
			int deal_with_events(float t0, float t1, unsigned int incl, EventIterator::Event events[], unsigned int buflen, U32& cnt);

		public:

			//started through IChannel::start (the channels of a script never are)
			bool active:1;

			virtual void interpolate_and_store(const void* base, const void* next, double ratio);
			virtual void blend(void * dst, const void * base, const void * next, double ratio);

			Object (IChannel2* arch);
			Object (IVirtualChannel * _ctrl);
			virtual ~Object (void);

			float get_current_time (void) const;
			virtual bool set_current_time (float nu_t);

			virtual U32 get_data_type (void) const;

			bool start (const StartParms&);

			int update (float dt);
			virtual void get_last_result(void *) {}

			void set_weight(float);
			float get_weight(void) const;

			const Target & get_target(void) const
			{
				return target;
			}

			INSTANCE_INDEX get_root(void) const
			{
				return root;
			}

			virtual bool set_target (const Target&, INSTANCE_INDEX _root);

			void suspend(void);

			bool is_suspended(void) const
			{
				return (suspended == 1);
			}
			void finish(void)
			{
				finished = 1;
			}
			bool is_finished(void) const
			{
				return (finished == 1);
			}

			virtual void change_position(const Vector &) {}
			virtual void change_orientation(const Matrix &) {}
			virtual void adjust_start_position(const Vector &) {}

			void clear_update_flag(void)
			{
				updated = 0;
			}
			bool was_updated(void) const
			{
				return updated;
			}

			virtual void * get_result_ptr(void)
			{
				return NULL;
			}

			virtual void get_current_offset(float *, float *) {}

			virtual void start_blend(float) {}
			virtual Vector get_translation(float) const
			{
				return Vector(0, 0, 0);
			}

			float get_duration (void) const
			{
				SINGLE ret = 0.0f;
				archetype->get_duration (ret);

				return ret;
			}

			//used to determine if playback is forward or backwards.
			bool is_backwards (void) const;
	};

	inline bool Object::is_backwards (void) const
	{
		return (time_scale < 0.0);
	}

	inline float Object::get_current_time (void) const
	{
		return playback_head;
	}

	inline void Object::set_weight(float w)
	{
		weight = w;
	}

	inline float Object::get_weight(void) const
	{
		return weight;
	}

	// One joint variable of a 1-DOF joint.
	class FloatStream : public Object
	{
		protected:

			float last_result;

			JointType target_joint_type;

			void interpolate_and_store(const void * base, const void * next, double ratio) override;
			void blend(void * dst, const void * base, const void * next, double ratio) override;

		public:

			FloatStream (IChannel2* a) : Object (a), last_result (0.0f), target_joint_type (JT_NONE)
			{
			}

			FloatStream (IVirtualChannel * c) : Object (c), last_result (0.0f), target_joint_type (JT_NONE)
			{
			}

			void get_last_result(void * dst) override
			{
				*((float *) dst) = last_result;
			}

			bool set_target (const Target&, INSTANCE_INDEX _root) override;

			void * get_result_ptr(void) override
			{
				return &last_result;
			}
			U32 get_data_type (void) const override;
	};

	// The orientation of a spherical joint.
	class QuatStream : public Object
	{
		protected:

			Quaternion last_result;

			void interpolate_and_store(const void * base, const void * next, double ratio) override;
			void blend(void * dst, const void * base, const void * next, double ratio) override;

		public:

			QuatStream (IChannel2* a) : Object (a), last_result (1.0f, 0.0f, 0.0f, 0.0f)
			{
			}

			QuatStream (IVirtualChannel * c) : Object (c), last_result (1.0f, 0.0f, 0.0f, 0.0f)
			{
			}

			void get_last_result(void * dst) override
			{
				*((Quaternion *) dst) = last_result;
			}

			void * get_result_ptr(void) override
			{
				return &last_result;
			}
			U32 get_data_type (void) const override;
	};

	// The translation of a translational joint.
	class VectorStream : public Object
	{
		protected:

			Vector last_result;

			void interpolate_and_store(const void * base, const void * next, double ratio) override;
			void blend(void * dst, const void * base, const void * next, double ratio) override;

		public:

			VectorStream (IChannel2* a) : Object (a), last_result (0.0f, 0.0f, 0.0f)
			{
			}

			VectorStream (IVirtualChannel * c) : Object (c), last_result (0.0f, 0.0f, 0.0f)
			{
			}

			void get_last_result(void * dst) override
			{
				*((Vector *) dst) = last_result;
			}

			void * get_result_ptr(void) override
			{
				return &last_result;
			}
			U32 get_data_type (void) const override;
	};

	// A position and an orientation: the state of a loose joint, or the
	// motion of an object relative to where it was when the channel started.
	class FullStream : public Object
	{
		protected:

			void interpolate_rel(void * dst, const void * base, const void * next, double ratio) const override;

			void interpolate_and_store(const void * base, const void * next, double ratio) override;
			void blend(void * dst, const void * base, const void * next, double ratio) override;

			void start_without_error_check (const StartParms& parms) override;

			Matrix start_ornt;
			Vector start_pos;

			Vector blend_velocity;

		public:

			// The two results lie behind each other: a position and an
			// orientation, seven floats.
			Vector last_result_v;
			Quaternion last_result_q;

			FullStream (IChannel2* a) : Object (a)
			{
				init_results ();
			}

			FullStream (IVirtualChannel * c) : Object (c)
			{
				init_results ();
			}

			void get_last_result(void * dst) override
			{
				Vector * v = (Vector *) dst;
				*v = last_result_v;
				Quaternion * q = (Quaternion *) (v+1);
				*q = last_result_q;
			}

			void change_position(const Vector & p) override;
			void change_orientation(const Matrix & R) override;

			void * get_result_ptr(void) override
			{
				return &last_result_v;
			}

			void get_current_offset(float * abs, float * rel) override;

			void adjust_start_position(const Vector & dp) override;

			void start_blend(float duration) override;

			Vector get_translation(float dt) const override;
			U32 get_data_type (void) const override;

		private:

			void init_results (void)
			{
				start_ornt.set_identity ();
				start_pos.zero ();
				blend_velocity.zero ();
				last_result_v.zero ();
				last_result_q.set_identity ();
			}
	};
};

#endif // CHANNELOBJECT_H
