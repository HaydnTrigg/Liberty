#pragma once

#ifndef STYLENODE_H
#define STYLENODE_H

#include "Common.h"
#include "RDLNode.h"

/*
 * StyleNode.h
 *
 * Switches to a text style of the StyleCollection (by id).
 */

class COMMON_DEC StyleNode : public RDLNode
{
public:
	StyleNode(unsigned short new_style_id);
	StyleNode();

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

	unsigned short get_style_id();
	void set_style_id(unsigned short new_style_id);

	virtual operator StyleNode*()
	{
		return this;
	}

	virtual operator const StyleNode*() const
	{
		return this;
	}

private:
	unsigned short style_id;
};

#endif // STYLENODE_H
