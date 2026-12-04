#pragma once

#ifndef POSITIONNODE_H
#define POSITIONNODE_H

#include "Common.h"
#include "RDLNode.h"

/*
 * PositionNode.h
 *
 * Moves the text position, horizontally and vertically, each to a position or
 * by an offset (relative).
 */

class COMMON_DEC PositionNode : public RDLNode
{
public:
	PositionNode();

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

	float get_pos_h()
	{
		return h;
	}

	float get_pos_v()
	{
		return v;
	}

	bool is_rel_h();
	bool is_rel_v();
	void set_pos(float new_h, float new_v);

	void set_pos_h(float new_h)
	{
		h = new_h;
	}

	void set_pos_v(float new_v)
	{
		v = new_v;
	}

	void set_rel_h(bool relative);
	void set_rel_v(bool relative);

	virtual operator PositionNode*()
	{
		return this;
	}

	virtual operator const PositionNode*() const
	{
		return this;
	}

private:
	bool rel_h;
	bool rel_v;
	float v;
	float h;
};

#endif // POSITIONNODE_H
