#pragma once

#ifndef PARAGRAPHNODE_H
#define PARAGRAPHNODE_H

#include "Common.h"
#include "RDLNode.h"

/*
 * ParagraphNode.h
 *
 * A paragraph break: its visual size is one text cell high.
 */

class COMMON_DEC ParagraphNode : public RDLNode
{
public:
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

	virtual void GetVisualSize(const TextRenderContext& context, VisualSize& size) const;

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

	virtual operator ParagraphNode*()
	{
		return this;
	}

	virtual operator const ParagraphNode*() const
	{
		return this;
	}
};

#endif // PARAGRAPHNODE_H
