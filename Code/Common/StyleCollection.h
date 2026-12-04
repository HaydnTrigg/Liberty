#pragma once

#ifndef STYLECOLLECTION_H
#define STYLECOLLECTION_H

#include <map>

#include "Common.h"
#include "RenderDisplayList.h"
#include "TextRenderAttributes.h"

/*
 * StyleCollection.h
 *
 * The text styles a StyleNode selects by id: each one a display list that
 * is executed in the node's place. set_style(id, attributes) makes it a
 * single TRANode of the attributes.
 */

class COMMON_DEC StyleCollection
{
public:
	// A style: a display list.
	class Style : public RenderDisplayList
	{
	public:
		Style()
		{
		}

		// A copy takes clones of the other's nodes.
		Style(const Style& style) : RenderDisplayList(style)
		{
		}

		// Makes the style a single TRANode of 'attributes'.
		void set(const TextRenderAttributes& attributes);
	};

	static RenderDisplayList& get_style(unsigned short id);
	static void remove_style(unsigned short id);
	static void set_style(unsigned short id, const TextRenderAttributes& attributes);
	static void set_style(unsigned short id, const RenderDisplayList& style);

protected:
	static std::map<unsigned short, Style> mStyles;
};

#endif // STYLECOLLECTION_H
