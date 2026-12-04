#pragma once

#ifndef RDLNODE_H
#define RDLNODE_H

#include "Common.h"
#include "TextRenderContext.h"

/*
 * RDLNode.h
 *
 * A node of a rich-text display list (RenderDisplayList): text, styles,
 * attribute changes, positions ... The node kinds derive from it; Clone()
 * copies one. Each kind also has a pair of conversion operators: a node
 * converts to a pointer of its own kind, and to null for every other kind.
 *
 * The node kinds are exported as a whole, with their implicit copy
 * constructors and assignments.
 */

class AttribStackNode;
class ClipNode;
class ImageNode;
class JustifyNode;
class NullNode;
class ParagraphNode;
class PositionNode;
class RDLRefNode;
class StyleNode;
class TRANode;
class TextNode;
class TextPtrNode;

class COMMON_DEC RDLNode
{
public:
	virtual ~RDLNode()
	{
	}

	virtual void Execute(TextRenderContext& context, bool render) = 0;
	virtual void Update(float delta) = 0;
	virtual void GetVisualSize(const TextRenderContext& context, VisualSize& size) const = 0;
	virtual void GetElementSize(int& size) const = 0;
	virtual void GetElementPos(int element, TextRenderContext& context, int& pos) const = 0;
	virtual bool SplitAtSize(const TextRenderContext& context, int size, unsigned int flags, RDLNode*& first,
		RDLNode*& second) const = 0;
	virtual RDLNode* Clone() const = 0;

	virtual operator TextNode*()
	{
		return nullptr;
	}

	virtual operator const TextNode*() const
	{
		return nullptr;
	}

	virtual operator TRANode*()
	{
		return nullptr;
	}

	virtual operator const TRANode*() const
	{
		return nullptr;
	}

	virtual operator PositionNode*()
	{
		return nullptr;
	}

	virtual operator const PositionNode*() const
	{
		return nullptr;
	}

	virtual operator ParagraphNode*()
	{
		return nullptr;
	}

	virtual operator const ParagraphNode*() const
	{
		return nullptr;
	}

	virtual operator JustifyNode*()
	{
		return nullptr;
	}

	virtual operator const JustifyNode*() const
	{
		return nullptr;
	}

	virtual operator ClipNode*()
	{
		return nullptr;
	}

	virtual operator const ClipNode*() const
	{
		return nullptr;
	}

	virtual operator StyleNode*()
	{
		return nullptr;
	}

	virtual operator const StyleNode*() const
	{
		return nullptr;
	}

	virtual operator NullNode*()
	{
		return nullptr;
	}

	virtual operator const NullNode*() const
	{
		return nullptr;
	}

	virtual operator RDLRefNode*()
	{
		return nullptr;
	}

	virtual operator const RDLRefNode*() const
	{
		return nullptr;
	}

	virtual operator TextPtrNode*()
	{
		return nullptr;
	}

	virtual operator const TextPtrNode*() const
	{
		return nullptr;
	}

	virtual operator ImageNode*()
	{
		return nullptr;
	}

	virtual operator const ImageNode*() const
	{
		return nullptr;
	}

	virtual operator AttribStackNode*()
	{
		return nullptr;
	}

	virtual operator const AttribStackNode*() const
	{
		return nullptr;
	}
};

#endif // RDLNODE_H
