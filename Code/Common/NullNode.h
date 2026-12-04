#pragma once

#ifndef NULLNODE_H
#define NULLNODE_H

#include "Common.h"
#include "RDLNode.h"

/*
 * NullNode.h
 *
 * A node that does nothing.
 */

class COMMON_DEC NullNode : public RDLNode
{
public:
	NullNode();

	virtual RDLNode* Clone() const;

	virtual void Execute(TextRenderContext& context, bool render)
	{
	}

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

	virtual operator NullNode*()
	{
		return this;
	}

	virtual operator const NullNode*() const
	{
		return this;
	}
};

#endif // NULLNODE_H
