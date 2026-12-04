#pragma once

#ifndef TEXTPTRNODE_H
#define TEXTPTRNODE_H

#include "Common.h"
#include "RDLNode.h"

/*
 * TextPtrNode.h
 *
 * Text the node does not own: a pointer and the length (-1: up to the
 * terminating zero).
 */

class COMMON_DEC TextPtrNode : public RDLNode
{
public:
	TextPtrNode(const unsigned short* new_text, int new_length);
	TextPtrNode();

	virtual RDLNode* Clone() const;
	virtual void Execute(TextRenderContext& context, bool render);
	virtual void GetElementPos(int element, TextRenderContext& context, int& pos) const;
	virtual void GetElementSize(int& size) const;
	virtual void GetVisualSize(const TextRenderContext& context, VisualSize& size) const;
	virtual bool SplitAtSize(const TextRenderContext& context, int size, unsigned int flags, RDLNode*& first,
		RDLNode*& second) const;

	virtual void Update(float delta)
	{
	}

	const unsigned short* get_text() const
	{
		return text;
	}

	int get_text_length() const
	{
		return length;
	}

	void set_text(const unsigned short* new_text, int new_length);

	virtual operator TextPtrNode*()
	{
		return this;
	}

	virtual operator const TextPtrNode*() const
	{
		return this;
	}

private:
	const unsigned short* text;
	int length;
};

#endif // TEXTPTRNODE_H
