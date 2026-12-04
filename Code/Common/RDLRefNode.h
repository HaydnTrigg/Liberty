#pragma once

#ifndef RDLREFNODE_H
#define RDLREFNODE_H

#include "Common.h"
#include "RDLNode.h"

/*
 * RDLRefNode.h
 *
 * A reference to another display list: Execute, Update and the element
 * members forward to it. It has no assignment.
 */

class RenderDisplayList;

class COMMON_DEC RDLRefNode : public RDLNode
{
public:
	RDLRefNode(RenderDisplayList& display_list) : list(display_list)
	{
	}

	virtual RDLNode* Clone() const;
	virtual void Execute(TextRenderContext& context, bool render);
	virtual void GetElementPos(int element, TextRenderContext& context, int& pos) const;
	virtual void GetElementSize(int& size) const;

	// As shipped: leaves the size as it is.
	virtual void GetVisualSize(const TextRenderContext& context, VisualSize& size) const
	{
	}

	virtual bool SplitAtSize(const TextRenderContext& context, int size, unsigned int flags, RDLNode*& first,
		RDLNode*& second) const
	{
		second = nullptr;
		first = nullptr;
		return false;
	}

	virtual void Update(float delta);

	const RenderDisplayList& get_list()
	{
		return list;
	}

	virtual operator RDLRefNode*()
	{
		return this;
	}

	virtual operator const RDLRefNode*() const
	{
		return this;
	}

private:
	RenderDisplayList& list;
};

#endif // RDLREFNODE_H
