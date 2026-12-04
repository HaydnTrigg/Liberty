#pragma once

#ifndef MOTIONLIST_H
#define MOTIONLIST_H

#include "EngBase.h"
#include "MotionNode.h"

/*
 * MotionList.h
 *
 * The motions that affect one animation target, see MotionNode.h. The list
 * owns its nodes.
 *
 * Ported from the shipped engbase.dll (dalibs Src/Anim/mlist.h).
 */

struct MotionList : public LList<MotionStackNode>
{
	MotionList(void)
	{
	}

	MotionList(const MotionList &) = delete;
	MotionList & operator = (const MotionList &) = delete;

	// Takes a transition off the list together with the motion it comes from
	// (and with the one it goes to if remove_dst). The channels of these
	// motions are finished.
	//
// Warning: recursive function.
	void remove_transition(MotionStackNode * node, bool remove_dst)
	{
		// (a transition without its two motions in front of it does not
		// happen; the shipped code does not look)
		MotionStackNode * dst = node->prev;
		MotionStackNode * src = dst ? dst->prev : NULL;

		if (src)
		{
			if (src->type == MSN_TRANSITION)
			{
				remove_transition(src, true);
			}
			else
			{
				if (src->type == MSN_CHANNEL)
				{
					ChannelNode * chan = (ChannelNode *) src;
					chan->object->finish();
				}
				free(src);
			}
		}

		if (dst && remove_dst)
		{
			if (dst->type == MSN_CHANNEL)
			{
				ChannelNode * chan = (ChannelNode *) dst;
				chan->object->finish();
			}
			free(dst);
		}

		free(node);
	}

	~MotionList(void)
	{
		free();
	}
};

#endif // MOTIONLIST_H
