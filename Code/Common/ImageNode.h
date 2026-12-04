#pragma once

#ifndef IMAGENODE_H
#define IMAGENODE_H

#include "Common.h"
#include "RDLNode.h"

/*
 * ImageNode.h
 *
 * An image in the text (made by the context: TextRenderContext::create_image).
 */

class COMMON_DEC ImageNode : public RDLNode
{
public:
	ImageNode(const TextRenderContext::Image* new_image);
	ImageNode();
	virtual ~ImageNode();

	virtual RDLNode* Clone() const;
	virtual void Execute(TextRenderContext& context, bool render);

	virtual void GetElementPos(int element, TextRenderContext& context, int& pos) const
	{
		pos = 0;
	}

	virtual void GetElementSize(int& size) const;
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

	const TextRenderContext::Image* get_image();
	void set_image(const TextRenderContext::Image* new_image);

	virtual operator ImageNode*()
	{
		return this;
	}

	virtual operator const ImageNode*() const
	{
		return this;
	}

private:
	const TextRenderContext::Image* image;
};

#endif // IMAGENODE_H
