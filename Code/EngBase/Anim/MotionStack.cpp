#include "EngBase.h"

#include "MotionStack.h"

/*
 * MotionStack.cpp
 *
 * The motion stack and what the nodes of a motion list do when they are
 * updated and evaluated. See MotionStack.h and MotionNode.h.
 */

using namespace Channel;

//

// A transition goes from one motion to the other along half a cosine wave:
// slow at both ends. 't' is how far the transition is, in 255ths.
//
static float Ramp(int t)
{
	static float RampTable[256];
	static bool init = false;

	if (!init)
	{
		float * r = RampTable;
		for (int i = 0; i < 256; i++, r++)
		{
			float d = (float) (3.14159 * i / 255);
			*r = (float) ((1.0 - cos((double) d)) / 2.0);
		}

		init = true;
	}

	// (the shipped code indexes the table with whatever it is given)
	return RampTable[Tclamp(0, 255, t)];
}

//

void MotionStack::push(MotionStackNode * node)
{
	// (the shipped code does not look whether there is room)
	if (index < MAX_STACK_ENTRIES)
		list[index++] = node;
}

//

MotionStackNode * MotionStack::pop(void)
{
	MotionStackNode * result;
	if (index)
	{
		index--;
		result = list[index];
	}
	else
	{
	// Stack empty.
		result = NULL;
	}
	return result;
}

//

void MotionStack::evaluate(void * dst)
{
	MotionStackNode * node = pop();
	if (node)
	{
		node->evaluate(dst, *this);
	}
}

//

int ChannelNode::update(float dt)
{
	return object->update(dt);
}

//

void ChannelNode::evaluate(void * dst, MotionStack &) const
{
	object->get_last_result(dst);
}

//

int TransitionNode::update(float dt)
{
	time += dt;
	int result = (time >= duration ? ANIMATION_COMPLETE : 0);
	return result;
}

// What two poses blend to: a position and an orientation between two others (the data of a
// FullStream), or just an orientation (the data of a QuatStream).
//
static void BlendFull(float * dst, const float * u0, const float * u1, float t)
{
	*((Vector *) &dst[0]) = lerp(*((const Vector *) &u0[0]), *((const Vector *) &u1[0]), t);
	*((Quaternion *) &dst[3]) = slerp(*((const Quaternion *) &u0[3]), *((const Quaternion *) &u1[3]), t);
}

static void BlendQuat(float * dst, const float * u0, const float * u1, float t)
{
	*((Quaternion *) dst) = slerp(*((const Quaternion *) u0), *((const Quaternion *) u1), t);
}

//
// Recursively evaluate transitions.
//
void TransitionNode::evaluate(void * dst, MotionStack & stack) const
{
	MotionStackNode * m1 = stack.pop();
	MotionStackNode * m0 = stack.pop();

	// (see MotionList::remove_transition)
	if (!m0 || !m1)
		return;

	float u0[7], u1[7];

	m0->evaluate(u0, stack);
	m1->evaluate(u1, stack);

// BLEND.
	int param = (duration > 0) ? (int) floor(time * inv_duration * 255) : 255;
	float t = Ramp(param);

	ChannelNode * chan = (ChannelNode *) ((m1->type == MSN_CHANNEL) ? m1 : ((m0->type == MSN_CHANNEL) ? m0 : NULL));

	if (chan)
	{
	// do normal blend to get orientation:
		chan->object->blend(dst, u0, u1, t);

		if (special_blend)
		{
		// The position follows the velocity that leads from the one motion to
		// the other, except along the axis of the flag, where it stays what
		// the blend made of it.
			Vector * v = (Vector *) dst;
			float height = 0.0f;
			if (chan->object->flags & XLAT_BLEND_X)
			{
				height = v->x;
			}
			else if (chan->object->flags & XLAT_BLEND_Y)
			{
				height = v->y;
			}
			else if (chan->object->flags & XLAT_BLEND_Z)
			{
				height = v->z;
			}

			Vector offset = time * (v0 + 0.5 * dv * inv_duration * time);

			*v = pstart + offset;

			if (chan->object->flags & XLAT_BLEND_X)
			{
				v->x = height;
			}
			else if (chan->object->flags & XLAT_BLEND_Y)
			{
				v->y = height;
			}
			else if (chan->object->flags & XLAT_BLEND_Z)
			{
				v->z = height;
			}
		}
	}
	else if (m0->type == MSN_POSE && m1->type == MSN_POSE)
	{
	// BLEND BETWEEN 2 POSE NODES.
		PoseNode * p0 = (PoseNode *) m0;
		PoseNode * p1 = (PoseNode *) m1;

		switch (p0->data_size)
		{
			case 1:
				*((float *) dst) = Interpolate (p0->data[0], p1->data[0], t);
				break;
			case 3:
				*((Vector *) dst) = lerp(*((Vector *) p0->data), *((Vector *) p1->data), t);
				break;
			case 4:
				BlendQuat((float *) dst, p0->data, p1->data, t);
				break;
			case 7:
				BlendFull((float *) dst, p0->data, p1->data, t);
				break;
		}
	}
}

//

PoseNode::PoseNode(const Target & t)
{
	type = MSN_POSE;
	data_size = 0;
	memset (data, 0, sizeof (data));

	switch (t.type)
	{
		case JOINT:
		{
			const JointInfo *ji;
			if( (ji = g_engine->get_joint_info( t.joint )) != NULL ) {
				data_size = ji->get_state_vector_size();
				g_engine->get_joint_state( t.joint, IE_JST_BASIC, data );
			}
			break;
		}
		case OBJECT:
			data_size = 7;
			*((Vector *) data) = g_engine->get_position(t.object);
			*((Quaternion *) (data+3)) = Quaternion(g_engine->get_orientation(t.object));
			break;
		default:
			break;
	}
}

//

int PoseNode::update(float)
{
	return 0;
}

//

void PoseNode::evaluate(void * dst, MotionStack &) const
{
	if (data_size)
	{
		memcpy(dst, data, data_size * sizeof(float));
	}
}
