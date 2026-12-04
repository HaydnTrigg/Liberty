#pragma once

#ifndef MOTIONNODE_H
#define MOTIONNODE_H

#include "EngBase.h"
#include "ChannelObject.h"

/*
 * MotionNode.h
 *
 * What is on the motion list of an animation target. The list is an
 * expression in postfix order: a channel or a pose is a value, a transition
 * blends the two values in front of it. A target that is in the middle of a
 * transition from an earlier motion to a newer one has [source]
 * [destination] [transition] on its list, and the source can itself be the
 * result of a transition.
 *
 * Ported from the shipped engbase.dll (dalibs Src/Anim/mnode.h).
 */

using namespace Channel;

struct MotionStack;

//

typedef enum
{
	MSN_CHANNEL,
	MSN_TRANSITION,
	MSN_POSE
} MSNType;

//

struct MotionStackNode
{
	MSNType				type;
	MotionStackNode *	prev;
	MotionStackNode *	next;
	bool				delete_me;

	MotionStackNode(void)
	{
		prev = next = 0;
		delete_me = false;
	}

	virtual ~MotionStackNode(void)
	{
	}

	virtual int update(float dt) = 0;
	virtual void evaluate(void * dst, MotionStack & stack) const = 0;

	bool is_transition(void) const
	{
		return (type == MSN_TRANSITION);
	}

	bool is_transition_source(void) const
	{
		return (next && next->next && next->next->type == MSN_TRANSITION);
	}

	bool is_transition_destination(void) const
	{
		return (next && next->type == MSN_TRANSITION);
	}

	virtual void start_blend(float) {}
	virtual Vector get_translation(float dt) const = 0;
};

// A channel that plays on the target.
//
struct ChannelNode : public MotionStackNode
{
	Object * object;

	ChannelNode(Object * _obj)
	{
		type = MSN_CHANNEL;
		object = _obj;
	}

	int update(float dt) override;
	void evaluate(void * dst, MotionStack & stack) const override;

	void start_blend(float dur) override
	{
		object->start_blend(dur);
	}

	Vector get_translation(float dt) const override
	{
		return object->get_translation(dt);
	}
};

// The blend from the motion two nodes in front of it to the one in front
// of it.
//
struct TransitionNode : public MotionStackNode
{
	float	time;
	float	duration;
	float	inv_duration;

	bool	remove_source:1;

// Hack special-case blending for root translation.
	bool	special_blend:1;
	Vector	pstart;
	Vector	v0, dv;

	TransitionNode(float dur, bool remove = true)
	{
		type = MSN_TRANSITION;
		time = 0;
		duration = dur;
		inv_duration = (float) (1.0/dur);
		remove_source = remove;

		special_blend = false;
	}

	int update(float dt) override;
	void evaluate(void * dst, MotionStack & stack) const override;

	Vector get_translation(float dt) const override
	{
		return prev->get_translation(dt);
	}
};

// What the target was like when a motion started or ended: the state of a
// joint, or the position and the orientation of an object.
//
struct PoseNode : public MotionStackNode
{
// ASSUMES FullStream is as big as it gets:
	int		data_size;
	float	data[7];

	PoseNode(const Animation::Target & t);

	int update(float dt) override;
	void evaluate(void * dst, MotionStack & stack) const override;

	Vector get_translation(float) const override
	{
		return Vector(0, 0, 0);
	}
};

#endif // MOTIONNODE_H
