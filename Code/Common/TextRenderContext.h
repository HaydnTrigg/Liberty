#pragma once

#ifndef TEXTRENDERCONTEXT_H
#define TEXTRENDERCONTEXT_H

#include <windows.h>

#include <list>

#include "Common.h"
#include "TextRenderAttributes.h"

/*
 * TextRenderContext.h
 *
 * Where rich text (RenderDisplayList) is laid out and rendered: the current
 * and default text attributes, the text position and origin, a stack of
 * saved states and a stack of default attributes. The device (DeviceTRC)
 * measures and draws the text and the images.
 */

// The size of a piece of text or of a node.
struct VisualSize
{
	int width;
	int height;
	int ascent;
	int descent;
};

class COMMON_DEC TextRenderContext
{
public:
	// A font as SetStandardFont / DeviceTRC::static_set_font take it.
	struct FontDesc
	{
		const char* name;			// the face name
		int height;					// before scaling
		bool bold;
		bool italic;
		bool underline;
	};

	// An image of the device (create_image / destroy_image): its size in
	// pixels.
	class Image
	{
	public:
		virtual ~Image()
		{
		}

		float width;
		float height;
	};

	// A saved state (push_state / pop_state).
	struct State
	{
		TextRenderAttributes attributes;
		int posV;
		int posH;
		RECT clip;
	};

	virtual ~TextRenderContext();
	virtual int get_cell_width() const = 0;
	virtual int get_cell_height() const = 0;
	virtual void get_text_visual_size(const unsigned short* text, VisualSize& size, int length) const = 0;
	virtual void get_font_metrics(int& ascent, int& descent) const = 0;
	// How many characters of the text fit 'width'.
	virtual void get_text_fit(const unsigned short* text, int width, int& fit, int* extents, VisualSize& size,
		int length) const = 0;
	virtual void execute_text(const unsigned short* text, bool render, int length) = 0;
	virtual void execute_image(const Image* image, bool render) = 0;
	virtual void set_clip_rect(const RECT& rect) = 0;
	virtual void get_clip_rect(RECT& rect) = 0;
	virtual Image* create_image(const char* const file_name) = 0;
	virtual void destroy_image(Image* image) = 0;

	TextRenderContext();

	void clear_default_attributes();
	const TextRenderAttributes& get_current_attributes();
	const TextRenderAttributes& get_default_attributes();
	void set_current_attributes(const TextRenderAttributes& attributes);
	void set_default_attributes(const TextRenderAttributes& attributes);
	void push_default_attributes();
	void pop_default_attributes();
	void push_state();
	void pop_state();
	void reset_to_default();

	int get_origin_h();
	int get_origin_v();
	int get_pos_h();
	int get_pos_v();
	void set_origin_h(int h);
	void set_origin_v(int v);
	void set_pos_h(int h);
	void set_pos_v(int v);

	void set_pos(int h, int v)
	{
		set_pos_v(v);
		set_pos_h(h);
	}

	void set_origin(int h, int v)
	{
		set_origin_v(v);
		set_origin_h(h);
	}

private:
	void get_state(State& state);
	void set_state(const State& state);

public:
	std::list<State> states;
	std::list<TextRenderAttributes> defaultStack;		// front: the default attributes
	TextRenderAttributes currentAttributes;
	TextRenderAttributes defaultAttributes;			// while the stack is empty
	int posV;
	int posH;
	int originV;
	int originH;
};

// Sets one of the standard fonts the rich text uses.
COMMON_DEC void SetStandardFont(int index, const TextRenderContext::FontDesc& desc);

#endif // TEXTRENDERCONTEXT_H
