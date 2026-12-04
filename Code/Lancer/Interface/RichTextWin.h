#pragma once

#ifndef LANCER_INTERFACE_RICHTEXTWIN_H
#define LANCER_INTERFACE_RICHTEXTWIN_H

#include <windows.h>

#include <Common/DeviceTRC.h>
#include <Common/RenderDisplayList.h>
#include <DACOM/TSmartPointer.h>
#include <ximage/IBigImage.h>
#include <x86math/3dMath.h>

#include "Interface/WinControl.h"
#include "nn/ToolTip.h"

/*
 * Interface/RichTextWin.h
 *
 * The rich text windows (Interface/RichDisplay.cpp; the class names are the
 * shipped ones; WinControl::create_rich_text makes one) and the readers of
 * rich text. The window lays a display list of Common.dll's rich text nodes
 * out to its width, draws it with GDI into a memory bitmap (DeviceTRC) and
 * shows that through a BigImage component. RichDisplay.cpp also keeps the
 * resource DLLs of the infocards: the high word of a string id selects the
 * DLL (RichDisplay_AddResourceModule).
 *
 * The overrides of Win3D's and WinControl's slots keep the slot names of
 * Interface/Win3D.h; BaseRichTextWin adds layout_lines and get_tool_tip,
 * RichTextWin setup_text.
 */

class RDLNode;
class UIScroll;
struct IFileSystem;
struct RGBA;

// A memory device context with a bitmap of its own selected.
struct RichTextDC
{
	RichTextDC()
	{
		width = height = -1;
		dc = NULL;
		bitmap = NULL;
		old = NULL;
	}

	~RichTextDC()
	{
		release();
	}

	// The bitmap and the device context deleted.
	void release();

	// A bitmap of the size, compatible with the screen (nothing if it has that
	// size already).
	void create(int w, int h)
	{
		if (w != width || h != height)
		{
			release();
			width = w;
			height = h;
			HDC screen = GetDC(NULL);
			dc = CreateCompatibleDC(screen);
			if (dc)
			{
				bitmap = CreateCompatibleBitmap(screen, width, height);
				if (bitmap)
					old = SelectObject(dc, bitmap);
			}
			ReleaseDC(NULL, screen);
		}
	}

	HDC get_dc() const
	{
		return dc;
	}

	int get_width() const
	{
		return width;
	}

	int get_height() const
	{
		return height;
	}

	HDC dc;
	HBITMAP bitmap;
	HGDIOBJ old;						// what the bitmap replaced in the device context
	int width;							// -1: none
	int height;
};

// How the text is placed in a window higher than it
// (BaseRichTextWin::set_vertical_align).
enum
{
	RICHTEXT_ALIGN_SCROLL = 0,			// at the scroll position
	RICHTEXT_ALIGN_TOP = 1,
	RICHTEXT_ALIGN_CENTER = 2,
	RICHTEXT_ALIGN_BOTTOM = 3
};

// The rich text styles several windows share (StyleNode ids: the [Style] of
// the rich text's fonts file; Chat_RegisterStyles registers most of them).
inline constexpr unsigned short RICHTEXT_BUTTON_STYLE = 0x828B;			// the text buttons' texts
inline constexpr unsigned short RICHTEXT_TEXT_STYLE = 0x9CA4;			// plain text (the neural net's windows, the menus)
inline constexpr unsigned short RICHTEXT_BODY_STYLE = 0x76EC;			// plain text again (the front end's details)
inline constexpr unsigned short RICHTEXT_HEADING_STYLE = 0xF64;			// the plain text's headings
inline constexpr unsigned short RICHTEXT_CENTERED_HEADING_STYLE = 0x4433;	// a heading of a page's text, centred
inline constexpr unsigned short RICHTEXT_TITLE_STYLE = 0x1DF5;			// a page's or a window's title
inline constexpr unsigned short RICHTEXT_SUBTITLE_STYLE = 0x43E0;
inline constexpr unsigned short RICHTEXT_LABEL_STYLE = 0x5724;			// a field's label
inline constexpr unsigned short RICHTEXT_HIGHLIGHT_STYLE = 0x3D0A;		// plain text in yellow
inline constexpr unsigned short RICHTEXT_NOTICE_STYLE = 0x3EA8;			// the chat's group notices, the trade request's title
inline constexpr unsigned short RICHTEXT_SYSTEM_STYLE = 0xD801;			// the chat's system channel, the trade's infocard
inline constexpr unsigned short RICHTEXT_COLUMN_STYLE = 0xD824;			// a table's column heading
inline constexpr unsigned short RICHTEXT_COLUMN_SORTED_STYLE = 0xD190;	// the heading of the column sorted by
inline constexpr unsigned short RICHTEXT_ROW_STYLE = 0x69F5;			// a table's or a list's row
inline constexpr unsigned short RICHTEXT_ROW_SELECTED_STYLE = 0x3343;
inline constexpr unsigned short RICHTEXT_ROW_INACTIVE_STYLE = 0xBB80;

// The rich text of an empty paragraph.
inline constexpr wchar_t RICHTEXT_PARAGRAPH[] = L"<RDL><TEXT><PARA/></TEXT></RDL>";

class BaseRichTextWin : public WinControl
{
public:
	BaseRichTextWin();
	~BaseRichTextWin() override;

	// On the text's rectangle (never with noHit).
	bool hit_test(const Vector& mouse) override;
	// The position plus the text's offset.
	void move_to(const Vector& position) override;
	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;
	void update_disabled() override;
	// Laid out, drawn into the image if changed, shown.
	void draw() override;
	// The scroll bars.
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
	// WIN_SET_OFFSET: set_position.
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// The display list laid out to the window's width into lines (layout
	// calls it); true.
	virtual bool layout_lines()
	{
		return true;
	}

	// The window's tool tip.
	virtual ToolTipInfo* get_tool_tip();

	void set_outline(bool value);					// a line around the window, in the outline colour
	void set_outline_color(const RGBA& color);
	void set_no_hit(bool value);					// the mouse goes through the window
	void set_has_tip(bool value);

	// The scroll position in pixels (a negative value leaves one as it is):
	// the text render context's origin moved, the scroll bars told.
	void set_scroll(int x, int y);
	void get_scroll(int* x, int* y);				// where the text is drawn (by the alignment)
	void set_auto_scroll_bar(bool value);			// a scroll bar while the text is higher than the window
	void scroll_to_end();
	void scroll_to_start();
	void set_follow_end(bool value);				// stays at the end while it is there
	void set_vertical_align(int value);				// RICHTEXT_ALIGN_
	void set_frozen(bool value);					// the image is not updated
	UIScroll* create_scroll_bar();					// "ScrollV_<n>" at the window's right edge
	void show_scroll_bar(bool value);
	float get_margin();
	void set_position(const Vector& position);		// the text's offset; the window moved by the change
	void set_size(float width, float height);		// the scroll bars placed at its edges
	void update_rect();								// the rectangle on the screen; the bitmap and image of its size
	void layout();									// when changed: the display list laid out, the scroll bar's range

	float get_width() const
	{
		return width;
	}

	// Where the text render context draws.
	void set_origin(int v, int h)
	{
		trc.set_origin_v(v);
		trc.set_origin_h(h);
	}

	DeviceTRC& get_context();

	// The image has to be drawn again / the text laid out again (and so the
	// image drawn).
	void invalidate(bool image, bool layout);

	float width;						// 0.4
	float height;						// 0.3
	float left;							// the window's corners, transformed (update_rect)
	float top;
	float right;
	float bottom;
	RECT rect;							// on the screen, pixels
	int pixelWidth;
	int pixelHeight;
	int scrollX;
	int scrollY;
	RenderDisplayList unknown368;
	RenderDisplayList lines;			// the text as laid out (layout_lines)
	int textHeight;						// of the text laid out, pixels
	DeviceTRC trc;						// draws into the bitmap
	RichTextDC dc;						// the bitmap: powers of two that hold the rectangle
	int pitch;							// the bytes of a row of the image (16 bits a pixel, a multiple of 4)
	COMPTR<IBigImage2> image;
	UIScroll* scrollV;
	UIScroll* scrollH;
	float scrollSize;					// 0.02: a scroll bar's width
	float margin;						// 0.002: between the text and its scroll bar
	bool dirtyLayout;
	bool dirtyImage;
	bool outline;
	unsigned char outlineColor[4];		// red, green, blue, alpha (set_outline_color; the constructor leaves it)
	bool autoScrollBar;
	int verticalAlign;
	ToolTipInfo tip;					// its id: the window
	bool hasTip;
	bool noHit;
	bool frozen;
	float alpha;						// 1: the image's
	bool followEnd;
	Vector textOffset;					// set_position / WIN_SET_OFFSET (not WinControl's offset)
};

class RichTextWin : public BaseRichTextWin
{
public:
	RichTextWin();
	~RichTextWin() override;

	// The display list emptied too.
	bool setup(Win3D* parent, MsgArg param) override;
	// The display list's animations run.
	void update() override;
	bool layout_lines() override;

	// Set up under the parent with the size and one text node of the text.
	virtual void setup_text(Win3D* parent, const wchar_t* text, float width, float height);

	void clear();									// the display list emptied
	void append(const RenderDisplayList& list);		// a copy of each node appended
	void append(const RDLNode& node);				// a copy of the node appended
	void set_wrap(bool value);

	RenderDisplayList list;				// the text
	bool wrap;							// true: the lines are wrapped at the window's width
};

// The nodes of a text (length: characters) appended to a display list: read
// as XML, else as plain text (RichText_ReadText).
bool RichText_Read(const wchar_t* text, unsigned int length, RenderDisplayList& list, bool pointers);

// The nodes of an infocard appended to a display list: the HTML resource of
// the id (without its byte order mark), else the string of the id. False when
// there is no such DLL or resource.
bool RichText_ReadInfocard(unsigned int ids, RenderDisplayList& list);

// The nodes of a plain text appended to a display list: a text node for every
// line (one that points into the text with pointers, else one with a copy)
// and a paragraph node for every line end. As shipped, the result is
// undefined (the function returns nothing).
bool RichText_ReadText(const wchar_t* text, unsigned int length, RenderDisplayList& list, bool pointers);

// The last paragraph node of the list erased.
void RichText_RemoveLastParagraph(RenderDisplayList& list);

// (main.cpp) the rich text's standard fonts ([TrueType]) and styles ([Style])
// read from an INI file.
void RichDisplay_LoadFonts(const char* name, IFileSystem* fileSystem);

// A resource DLL added; the high word (<< 16) of its strings' ids.
unsigned int RichDisplay_AddResourceModule(HINSTANCE module);

// The resource DLL of a string id (its high word, which is cleared); NULL:
// none.
HINSTANCE RichDisplay_GetResourceModule(unsigned int* id);

// An HTML resource (RT_HTML) of a module: its text and length in characters.
bool RichDisplay_FindHtml(HINSTANCE module, unsigned int id, const wchar_t** text, unsigned int* length);

#endif // LANCER_INTERFACE_RICHTEXTWIN_H
