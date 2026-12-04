#pragma once

#ifndef MOTIONSTACK_H
#define MOTIONSTACK_H

#include "EngBase.h"
#include "MotionNode.h"

/*
 * MotionStack.h
 *
 * Evaluates the motion list of an animation target: the nodes are pushed in
 * the order of the list, and the node on top is asked for the result. A
 * channel or a pose has its own; a transition pops the two motions under it
 * and blends theirs.
 *
 * Ported from the shipped engbase.dll (dalibs Src/Anim/mstack.h).
 */

#define MAX_STACK_ENTRIES	256

//

struct MotionStack
{
	MotionStackNode *	list[MAX_STACK_ENTRIES];
	int					index;

	MotionStack(void)
	{
		index = 0;
	}

	void push(MotionStackNode * node);
	MotionStackNode * pop(void);

	void evaluate(void * dst);

	bool is_empty(void) const
	{
		return (index == 0);
	}
};

#endif // MOTIONSTACK_H
