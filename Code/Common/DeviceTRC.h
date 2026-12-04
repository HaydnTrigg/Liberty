#pragma once

#ifndef DEVICETRC_H
#define DEVICETRC_H

#include <string>

#include <windows.h>

#include "Common.h"
#include "TextRenderContext.h"

/*
 * DeviceTRC.h
 *
 * A TextRenderContext on a GDI device context: text with the fonts of a
 * table shared by all contexts (32 fonts in 8 styles each, scaled to the
 * screen), an optional drop shadow, and bitmap files as images.
 */

class COMMON_DEC DeviceTRC : public TextRenderContext
{
public:
	// A bitmap file selected into a memory device context.
	class BMPImage : public TextRenderContext::Image
	{
	public:
		BMPImage(const char* name);
		virtual ~BMPImage();

		HDC dc;
		HBITMAP bitmap;
		HGDIOBJ old;				// what the bitmap replaced in the device context

		// The directory of the relative image names, with a trailing
		// backslash (set_image_root). Common.dll's own: not exported.
		static std::string mImageRoot;
	};

	// A font of the table: its description, the height before scaling, the
	// GDI font and its metrics.
	class WinFont
	{
	public:
		WinFont();
		~WinFont();

		void set(const TextRenderContext::FontDesc& desc);

		LOGFONTA logfont;
		int height;					// static_set_font scales it into logfont
		HFONT font;
		TEXTMETRICA metrics;
	};

	DeviceTRC(HDC new_dc);
	DeviceTRC();
	virtual ~DeviceTRC();

	void bind_to_dc(HDC new_dc);

	virtual Image* create_image(const char* const file_name);
	virtual void destroy_image(Image* image);
	virtual void execute_image(const Image* image, bool render);
	virtual void execute_text(const unsigned short* text, bool render, int length);
	virtual int get_cell_height() const;
	virtual int get_cell_width() const;
	virtual void get_clip_rect(RECT& rect);
	virtual void get_font_metrics(int& ascent, int& descent) const;
	virtual void get_text_fit(const unsigned short* text, int width, int& fit, int* extents, VisualSize& size,
		int length) const;
	virtual void get_text_visual_size(const unsigned short* text, VisualSize& size, int length) const;
	virtual void set_clip_rect(const RECT& rect);

	static void release_font(int index);
	static void set_drop_shadow_offset(int x, int y);
	static void set_image_root(const char* path);

	// Makes font 'index' of the table from 'desc' at 'scale'.
	static void static_set_font(int index, const TextRenderContext::FontDesc& desc, float scale);

private:
	static int mDropShadowX;
	static int mDropShadowY;
	static WinFont mFont[256];

	HDC dc;
	RECT clip;					// set_clip_rect's; get_clip_rect reads the device's
};

#endif // DEVICETRC_H
