#pragma once

#ifndef TEXTNODE_H
#define TEXTNODE_H

#include <string>

#include "Common.h"
#include "RDLNode.h"

/*
 * TextNode.h
 *
 * A node of text it owns (a length of -1: up to the terminating zero).
 */

class COMMON_DEC TextNode : public RDLNode
{
public:
	TextNode(const std::wstring& new_text, int length);
	TextNode(const unsigned short* new_text, int length);
	TextNode();
	virtual ~TextNode();

	virtual RDLNode* Clone() const;
	virtual void Execute(TextRenderContext& context, bool render);
	virtual void GetElementPos(int element, TextRenderContext& context, int& pos) const;
	virtual void GetElementSize(int& size) const;
	virtual void GetVisualSize(const TextRenderContext& context, VisualSize& size) const;
	virtual bool SplitAtSize(const TextRenderContext& context, int size, unsigned int flags, RDLNode*& first,
		RDLNode*& second) const;
	virtual void Update(float delta);

	void append_text(const std::wstring& more_text, int length);
	void append_text(const unsigned short* more_text, int length);
	const std::wstring& get_text() const;

	virtual operator TextNode*();
	virtual operator const TextNode*() const;

	void set_text(const std::wstring& new_text, int length);
	void set_text(const unsigned short* new_text, int length);

	std::wstring text;
};

#endif // TEXTNODE_H
