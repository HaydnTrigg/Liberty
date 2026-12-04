#pragma once

#ifndef TRANODE_H
#define TRANODE_H

#include "Common.h"
#include "RDLNode.h"
#include "TextRenderAttributes.h"

/*
 * TRANode.h
 *
 * A node that sets text render attributes: Execute takes the bits of the
 * mask from the node's attributes and those of the default mask from the
 * context's default attributes.
 */

class COMMON_DEC TRANode : public RDLNode
{
public:
	TRANode(const TextRenderAttributes& new_attributes, unsigned int new_mask, unsigned int new_default_mask);
	TRANode();
	virtual ~TRANode();

	virtual RDLNode* Clone() const;
	virtual void Execute(TextRenderContext& context, bool render);
	virtual void GetElementPos(int element, TextRenderContext& context, int& pos) const;
	virtual void GetElementSize(int& size) const;
	virtual void GetVisualSize(const TextRenderContext& context, VisualSize& size) const;
	virtual bool SplitAtSize(const TextRenderContext& context, int size, unsigned int flags, RDLNode*& first,
		RDLNode*& second) const;
	virtual void Update(float delta);

	const TextRenderAttributes& get_attributes();
	unsigned int get_default_mask();
	unsigned int get_mask();

	virtual operator TRANode*();
	virtual operator const TRANode*() const;

	void set_attributes(const TextRenderAttributes& new_attributes, unsigned int new_mask);
	void set_default_mask(unsigned int new_default_mask);
	void set_mask(unsigned int new_mask);

	TextRenderAttributes attributes;	// masked as they are set
	unsigned int mask;
	unsigned int defaultMask;
};

#endif // TRANODE_H
