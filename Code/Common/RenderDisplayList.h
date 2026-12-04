#pragma once

#ifndef RENDERDISPLAYLIST_H
#define RENDERDISPLAYLIST_H

#include <list>

#include "Common.h"
#include "RDLNode.h"

/*
 * RenderDisplayList.h
 *
 * Rich text: a list of nodes (RDLNode) - text, styles, attributes,
 * positions. The display lists are read from XML (XMLReader) or from their
 * binary form (BinaryRDLReader, the chat messages) and laid out to a width
 * by LayoutRichText.
 *
 * The list owns its nodes through RDLNodePtr: a copy clones the node, the
 * destructor deletes it (both through the node's virtual functions, so a
 * node's memory stays with the module that made it).
 */

// A list entry: the node, owned.
struct RDLNodePtr
{
	RDLNodePtr(const RDLNode& other) : node(other.Clone())
	{
	}

	RDLNodePtr(const RDLNodePtr& other) : node(other.node->Clone())
	{
	}

	// An assignment takes a clone of the other's node, as the copy does. (The
	// shipped one copied the pointer, and both entries deleted the node later:
	// the assignment of a list assigns the entries the target list already
	// has.)
	RDLNodePtr& operator=(const RDLNodePtr& other)
	{
		if (this != &other)
		{
			RDLNode* copy = other.node->Clone();
			clear();
			node = copy;
		}
		return *this;
	}

	~RDLNodePtr()
	{
		clear();
	}

	void clear()
	{
		if (node != nullptr)
		{
			delete node;
			node = nullptr;
		}
	}

	RDLNode* node;
};

class COMMON_DEC RenderDisplayList
{
public:
	RenderDisplayList()
	{
	}

	~RenderDisplayList()
	{
	}

	RenderDisplayList(const RenderDisplayList& other) : nodes(other.nodes)
	{
	}

	RenderDisplayList& operator=(const RenderDisplayList& other)
	{
		nodes = other.nodes;
		return *this;
	}

	void execute(TextRenderContext& context, bool render);
	// The extent the nodes cover, laid out from 0, 0, and the largest ascent.
	void get_dimensions(TextRenderContext& context, float& width, float& height, float& ascent);
	int get_element_count() const;
	bool get_element_pos(TextRenderContext& context, int element, float& x, float& y, float& height);

	// Does nothing.
	void optimize();
	void update(float delta);

	std::list<RDLNodePtr> nodes;
};

// Sets up the rich text for a screen 'height' (the scales of its fonts) and
// shuts it down again; ReinitializeRichTextFonts makes the fonts anew.
COMMON_DEC bool InitializeRichText(int height);
COMMON_DEC void ShutdownRichText();
COMMON_DEC void ReinitializeRichTextFonts();

// Lays 'source' out in lines of 'width' from x / y on into 'dest'; text that
// does not fit is split (at a word boundary first with 'wrap'). With
// 'single_line' one line only, ending in "..." where the text goes on. The
// height of the lines goes to 'height' (if given); the answer is whether a
// line was broken.
COMMON_DEC bool LayoutRichText(TextRenderContext& context, const RenderDisplayList& source, int width,
	RenderDisplayList& dest, int x, int y, bool single_line, int* height, bool wrap);

// Compares the texts of two display lists (their TextNodes and
// TextPtrNodes), with or without case.
COMMON_DEC int lex_compare(const RenderDisplayList& first, const RenderDisplayList& second, bool case_sensitive);

#endif // RENDERDISPLAYLIST_H
