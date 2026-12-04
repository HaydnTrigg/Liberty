#pragma once

#ifndef JUSTIFYNODE_H
#define JUSTIFYNODE_H

#include "Common.h"
#include "RDLNode.h"

/*
 * JustifyNode.h
 *
 * Sets the justification of the text that follows (LayoutRichText reads
 * it).
 */

enum TextJustify
{
	JUSTIFY_LEFT = 0,
	JUSTIFY_CENTER = 1,
	JUSTIFY_RIGHT = 2,
};

class COMMON_DEC JustifyNode : public RDLNode
{
public:
	JustifyNode(TextJustify new_justify = JUSTIFY_LEFT);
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

	TextJustify get_justify();
	void set_justify(TextJustify new_justify);

	virtual operator JustifyNode*()
	{
		return this;
	}

	virtual operator const JustifyNode*() const
	{
		return this;
	}

private:
	TextJustify justify;
};

#endif // JUSTIFYNODE_H
