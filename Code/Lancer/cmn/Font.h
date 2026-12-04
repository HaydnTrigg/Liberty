#pragma once

#ifndef LANCER_CMN_FONT_H
#define LANCER_CMN_FONT_H

#include <windows.h>

#include <vector>

#include "cmn/WString.h"

/*
 * cmn/Font.h
 *
 * The game's text: the fonts (IFont: a GDI font of a [TrueType] section of
 * the font files, made for the screen height), lines of text drawn with one
 * font (Font::String, Font::NumberString) and blocks of lines laid out in a
 * box (TextBlock, TextBox).
 *
 * A Font::String is drawn from textures: the plain string renders its text
 * with GDI into a bitmap and copies it into 16-bit textures (one per
 * 256 x 256 tile); a number string draws its characters (one of
 * "-.0123456789MK%/") from one such texture per font that holds all of them.
 * Both add their quads to the quad cache's "font" group (cmn/QuadCache.h),
 * which Font_Flush draws. A TextBlock is a text of several lines (wrapped to
 * a width or broken at the line feeds), one Font::String per line; a TextBox
 * places strings and blocks in a rectangle.
 *
 * The fonts are made again for a new screen size (Font_Reset bumps the font
 * generation; the strings and blocks lay themselves out again at their next
 * use).
 */

class QuadGroup;
class Vector;
struct IFileSystem;
struct IFont;
struct RGBA;

// The size of a text in pixels.
struct TextSize
{
	TextSize()
	{
	}

	TextSize(unsigned int width, unsigned int height) : width(width), height(height)
	{
	}

	unsigned int width = 0;
	unsigned int height = 0;
};

// A point of the screen, pixels.
struct ScreenPoint
{
	float x;
	float y;
};

namespace Font
{
	// A line of text drawn with one font; reference counted.
	struct String
	{
		virtual int AddRef() = 0;
		// Deletes the string at 0.
		virtual int Release() = 0;
		virtual void set_font(IFont* font) = 0;
		virtual IFont* get_font() const = 0;
		virtual const wchar_t* get_text() const = 0;
		virtual void set_text(const wchar_t* text) = 0;
		virtual TextSize get_size() = 0;
		// The shadow's colour; the shadow on.
		virtual void set_shadow_color(const RGBA& color) = 0;
		virtual void set_shadow(bool shadow) = 0;
		// Drawn at pos (x, y); 'left' / 'right' pixels cut off.
		virtual void draw(const float* pos, float left, float right) = 0;
	};

	// A number, or a short text of "-.0123456789MK%/".
	struct NumberString : public String
	{
		virtual void print_float(float value, int decimals, char suffix) = 0;
		virtual void print_int(int value, char suffix) = 0;
		virtual void print(const char* format, ...) = 0;
	};

	// A new plain string (one reference).
	String* CreateString();

	// The colour of the strings drawn next.
	void SetColor(const RGBA& color);
	// The quad cache group of the strings drawn next; the previous one.
	QuadGroup SetGroup(QuadGroup group);
	// A font by its nickname (nullptr: none).
	IFont* FindFont(const char* nickname);

	// A size of w x h units at 'distance' in front of the interface camera,
	// in pixels (y negated).
	ScreenPoint SizeToScreen(float w, float h, float distance);
	// A point through the interface camera on the screen (0, 0: not on the
	// screen).
	ScreenPoint ToScreen(const Vector& point);
}

// A font.
struct IFont
{
	virtual const char* get_name() const = 0;
	virtual const char* get_nickname() const = 0;
	// The font's height, a fraction of the screen height.
	virtual float get_fixed_height() const = 0;
	// The GDI font (made for the screen height).
	virtual HFONT get_hfont() = 0;
	virtual const LOGFONTA* get_logfont() = 0;
	virtual float get_char_width(wchar_t c) = 0;
	virtual int get_height() = 0;
	// The height in pixels when the font was read.
	virtual int get_pixel_height() const = 0;
	// The size of a text (length -1: up to the terminator).
	virtual TextSize get_size(const wchar_t* text, int length) = 0;
	// The characters that fit into 'width' pixels.
	virtual int count_fit(unsigned int width, const wchar_t* text, int length) = 0;
	// The width of each character; their sum.
	virtual int get_widths(const wchar_t* text, int length, int* widths) = 0;
};

// A text of several lines of one font: wrapped to a width (at spaces and
// line feeds) or broken at the line feeds; one Font::String (or
// Font::NumberString) per line, laid out again when the font generation
// changed.
struct TextBlock
{
	// A line: holds a reference to its string.
	struct Line
	{
		Line() : str(nullptr), number(false)
		{
		}

		Line(Font::String* str, bool number = false) : str(str), number(number)
		{
			if (str)
				str->AddRef();
		}

		Line(const Line& other) : str(other.str), number(other.number)
		{
			if (str)
				str->AddRef();
		}

		Line& operator=(const Line& other)
		{
			if (other.str)
				other.str->AddRef();
			if (str)
				str->Release();
			str = other.str;
			number = other.number;
			return *this;
		}

		~Line()
		{
			if (str)
				str->Release();
		}

		Font::String* str;
		bool number;
	};

	TextBlock();

	~TextBlock()
	{
		clear();
	}

	// No text, no lines.
	void clear();
	// The widest line, all lines.
	TextSize get_size();
	int get_line_count();
	// The width: 'size' units at 'distance' in front of the interface camera.
	void set_size(float size, float distance);
	// The string of a line (a number string or not), made or remade if
	// needed.
	Font::String* get_line(unsigned int index, bool number);
	// The lines of the text and the size of the block.
	void layout();
	// The size of the block from its lines.
	void measure();
	void set_text(const wchar_t* text);
	// One line, a number string (line 0) that prints the text as its format.
	void set_number(const char* text);

	void set_max_width(unsigned int width)
	{
		if (width != max_width)
		{
			max_width = width;
			stamp = 0;
		}
	}

	void set_wrap(bool value)
	{
		if (wrap != value)
		{
			wrap = value;
			stamp = 0;
		}
	}

	// The font of every line.
	void set_font(IFont* f)
	{
		if (font != f)
		{
			font = f;
			for (Line& line : lines)
				line.str->set_font(font);
			stamp = 0;
		}
	}

	WString text;
	unsigned int max_lines;				// 0x7FFF (at most 1024 are laid out)
	std::vector<Line> lines;
	IFont* font;
	TextSize size;						// the widest line, all lines
	int stamp;							// the font generation the lines were laid out for
	unsigned int max_width;				// pixels (0x7FFF)
	bool wrap;
};

// Where strings and text blocks are drawn: a rectangle (pixels) and the
// alignment in it.
struct TextBox
{
	enum
	{
		ALIGN_NEAR,						// left / top
		ALIGN_CENTER,
		ALIGN_FAR						// right / bottom
	};

	void draw(Font::String* str, float left, float right);
	// Line by line from the top.
	void draw(TextBlock* text, float left, float right);

	float x;
	float y;
	float w;
	float h;
	int halign;
	int valign;
};

// The [TrueType] sections of a font file read, the fonts made; the number
// made.
int Font_ReadFile(const char* file, IFileSystem* fs);
// The fonts, the textures and the number strings' strings let go of.
void Font_Shutdown();
// The font quads drawn: on the screen's projection, point filtered, without
// the depth buffer.
void Font_Flush();
// The screen's size changed: a new font generation, the number strings'
// strings and the bitmap made again (the size is not used).
void Font_Reset(int width, int height);

#endif // LANCER_CMN_FONT_H
