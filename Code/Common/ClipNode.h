#pragma once

#ifndef CLIPNODE_H
#define CLIPNODE_H

#include <windows.h>

#include "Common.h"
#include "RDLNode.h"

/*
 * ClipNode.h
 *
 * Sets the clip rectangle of the context.
 */

class COMMON_DEC ClipNode : public RDLNode
{
public:
	ClipNode(const RECT& new_rect);
	ClipNode();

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

	const RECT& get_rect()
	{
		return rect;
	}

	void set_rect(const RECT& new_rect);

	virtual operator ClipNode*()
	{
		return this;
	}

	virtual operator const ClipNode*() const
	{
		return this;
	}

private:
	RECT rect;
};

#endif // CLIPNODE_H
