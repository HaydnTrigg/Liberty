#pragma once

#ifndef ATTRIBSTACKNODE_H
#define ATTRIBSTACKNODE_H

#include "Common.h"
#include "RDLNode.h"

/*
 * AttribStackNode.h
 *
 * Pushes, pops or clears the default text attributes of the context.
 */

class COMMON_DEC AttribStackNode : public RDLNode
{
public:
	// What Execute does with the default attributes: 0 push, 1 pop, 2 clear
	// (3 by default: nothing).
	enum Op : int
	{
	};

	AttribStackNode(Op new_op);
	AttribStackNode();

	virtual RDLNode* Clone() const;
	virtual void Execute(TextRenderContext& context, bool render);

	virtual void GetElementPos(int element, TextRenderContext& context, int& pos) const
	{
		pos = 0;
	}

	virtual void GetElementSize(int& size) const
	{
		size = 0;
	}

	virtual void GetVisualSize(const TextRenderContext& context, VisualSize& size) const
	{
		size.width = 0;
		size.height = 0;
		size.ascent = 0;
		size.descent = 0;
	}

	virtual bool SplitAtSize(const TextRenderContext& context, int size, unsigned int flags, RDLNode*& first,
		RDLNode*& second) const
	{
		second = nullptr;
		first = nullptr;
		return false;
	}

	virtual void Update(float delta)
	{
	}

	Op get_operation();
	void set_operation(Op new_op);

	virtual operator AttribStackNode*()
	{
		return this;
	}

	virtual operator const AttribStackNode*() const
	{
		return this;
	}

private:
	Op op;
};

#endif // ATTRIBSTACKNODE_H
