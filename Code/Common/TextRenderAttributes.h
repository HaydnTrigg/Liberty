#pragma once

#ifndef TEXTRENDERATTRIBUTES_H
#define TEXTRENDERATTRIBUTES_H

/*
 * TextRenderAttributes.h
 *
 * The attributes text is rendered with (TextRenderContext, TRANode,
 * StyleCollection): a font byte ('flags') and a 24 bit colour packed behind
 * it. The font byte is the index into DeviceTRC's font table: the style
 * (bold, italic, underline) in bits 0 - 2, the face above them. The two make one
 * word that the masks of TRANode and TextRenderContext select from (bits
 * 0 - 7 the font, 8 - 31 the colour); a copy moves just that word. Not
 * exported.
 */

#pragma pack(push, 1)

struct TextRenderAttributes
{
	TextRenderAttributes()
	{
	}

	TextRenderAttributes(unsigned char new_flags, unsigned int new_color)
	{
		flags = new_flags;
		color = new_color;
	}

	TextRenderAttributes(bool new_bold, bool new_italic, bool new_underline, unsigned char new_face,
		unsigned int new_color)
	{
		bold = new_bold;
		italic = new_italic;
		underline = new_underline;
		face = new_face;
		color = new_color;
	}

	TextRenderAttributes(const TextRenderAttributes& attributes)
	{
		value = attributes.value;
	}

	TextRenderAttributes& operator=(const TextRenderAttributes& attributes)
	{
		value = attributes.value;
		return *this;
	}

	void set_bold(bool new_bold)
	{
		bold = new_bold;
	}

	void set_italic(bool new_italic)
	{
		italic = new_italic;
	}

	void set_underline(bool new_underline)
	{
		underline = new_underline;
	}

	union
	{
		unsigned int value;				// the font and the colour as one word

		struct
		{
			unsigned char flags;		// the font
			unsigned int color : 24;
		};

		// The font byte's fields.
		struct
		{
			unsigned char bold : 1;
			unsigned char italic : 1;
			unsigned char underline : 1;
			unsigned char face : 5;
		};

		// The colour's bytes.
		struct
		{
			unsigned char unused00;
			unsigned char r;
			unsigned char g;
			unsigned char b;
		};
	};

	unsigned char unknown05[3];			// never read, written or copied
};

#pragma pack(pop)

#endif // TEXTRENDERATTRIBUTES_H
