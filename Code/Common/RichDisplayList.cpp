#include <string.h>
#include <wchar.h>
#include <wctype.h>

#include <stack>
#include <string>
#include <vector>

#include <Windows.h>

#include <Core/TempStr.h>
#include <Core/Utf16.h>

#include "AttribStackNode.h"
#include "BinaryRDLReader.h"
#include "BinaryRDLWriter.h"
#include "ClipNode.h"
#include "Common.h"
#include "CommonInternal.h"
#include "DeviceTRC.h"
#include "ImageNode.h"
#include "JustifyNode.h"
#include "NullNode.h"
#include "ParagraphNode.h"
#include "PositionNode.h"
#include "RDLNode.h"
#include "RDLRefNode.h"
#include "RenderDisplayList.h"
#include "StyleCollection.h"
#include "StyleNode.h"
#include "TextNode.h"
#include "TextPtrNode.h"
#include "TextRenderAttributes.h"
#include "TextRenderContext.h"
#include "TRANode.h"

/*
 * RichDisplayList.cpp
 *
 * The rich text of the game's interface. A RenderDisplayList is a list of
 * nodes - text, attributes (font and colour), positions, paragraphs,
 * justification, clipping, images, styles and references to other lists -
 * that a TextRenderContext executes: it measures, moves and (rendering)
 * draws. DeviceTRC is the context of a Windows device context, with a table
 * of 32 fonts in eight styles each (bold, italic, underline). LayoutRichText
 * lays a list out in lines. The styles are lists of their own, by id. The
 * binary form of a list (BinaryRDLReader / Writer) is a run of chunks; the
 * XML form (XMLReader) is in XMLReader.cpp.
 */

namespace
{
	// The two default faces.
	const char UNICODE_FACE[] = "Arial Unicode MS";
	const char DISPLAY_FACE[] = "Vibrocentric";

	// The standard fonts: each description with its own copy of the name.
	// SetStandardFont replaces them, ReinitializeRichTextFonts makes the fonts
	// from them.
	struct StandardFont
	{
		StandardFont(const char* face, int height)
		{
			safe_strcpy(name, sizeof(name), face);
			desc.name = name;
			desc.height = height;
			desc.bold = false;
			desc.italic = false;
			desc.underline = false;
		}

		StandardFont(const StandardFont&) = delete;

		TextRenderContext::FontDesc desc;
		char name[0x80];
	};

	const int STANDARD_FONT_COUNT = 32;

	// The two faces at two sizes each, eight times over.
	StandardFont standard_fonts[STANDARD_FONT_COUNT] =
	{
		{ UNICODE_FACE, 22 }, { UNICODE_FACE, 26 }, { DISPLAY_FACE, 16 }, { DISPLAY_FACE, 18 },
		{ UNICODE_FACE, 22 }, { UNICODE_FACE, 26 }, { DISPLAY_FACE, 16 }, { DISPLAY_FACE, 18 },
		{ UNICODE_FACE, 22 }, { UNICODE_FACE, 26 }, { DISPLAY_FACE, 16 }, { DISPLAY_FACE, 18 },
		{ UNICODE_FACE, 22 }, { UNICODE_FACE, 26 }, { DISPLAY_FACE, 16 }, { DISPLAY_FACE, 18 },
		{ UNICODE_FACE, 22 }, { UNICODE_FACE, 26 }, { DISPLAY_FACE, 16 }, { DISPLAY_FACE, 18 },
		{ UNICODE_FACE, 22 }, { UNICODE_FACE, 26 }, { DISPLAY_FACE, 16 }, { DISPLAY_FACE, 18 },
		{ UNICODE_FACE, 22 }, { UNICODE_FACE, 26 }, { DISPLAY_FACE, 16 }, { DISPLAY_FACE, 18 },
		{ UNICODE_FACE, 22 }, { UNICODE_FACE, 26 }, { DISPLAY_FACE, 16 }, { DISPLAY_FACE, 18 },
	};

	// The eight styles of a font: every combination of bold, italic and
	// underline, in the order of the font byte's bits.
	const TextRenderContext::FontDesc FONT_STYLES[8] =
	{
		{ "", 0, false, false, false },
		{ "", 0, true, false, false },
		{ "", 0, false, true, false },
		{ "", 0, true, true, false },
		{ "", 0, false, false, true },
		{ "", 0, true, false, true },
		{ "", 0, false, true, true },
		{ "", 0, true, true, true },
	};

	// What a new context and a new TRANode start from: font 0, white.
	const TextRenderAttributes INITIAL_ATTRIBUTES(0, 0xFFFFFF);

	bool initialized = false;

	// The scales of text and images: the screen height over 768 and over 600
	// (InitializeRichText), 1 until then.
	float text_scale = 1.0f;
	float image_scale = 1.0f;

	const float TEXT_HEIGHT = 768.0f;
	const float IMAGE_HEIGHT = 600.0f;

	// The font byte of the ellipsis LayoutRichText ends a single line with:
	// face 2, no style.
	const unsigned char ELLIPSIS_FONT = 0x10;

	// A font selected into a device context for a scope.
	class SelectedFont
	{
	public:
		SelectedFont(HDC dc, HFONT font) : dc(dc), old(SelectObject(dc, font))
		{
		}

		~SelectedFont()
		{
			SelectObject(dc, old);
		}

		SelectedFont(const SelectedFont&) = delete;
		SelectedFont& operator=(const SelectedFont&) = delete;

	private:
		HDC dc;
		HGDIOBJ old;
	};

	// The text split where the width is used up - at the last white space
	// before it, unless flag 1 allows any character -, both halves new
	// TextNodes; nothing when it fits or no break is found.
	bool split_text(const unsigned short* text, int length, const TextRenderContext& context, int width,
		unsigned int flags, RDLNode*& first, RDLNode*& second)
	{
		int fit = 0;
		VisualSize size;
		context.get_text_fit(text, width, fit, nullptr, size, length);
		if (fit < length)
		{
			if ((flags & 1) == 0)
			{
				while (fit > 0 && !iswspace(text[fit - 1]))
				{
					fit--;
				}
			}
			if (fit != 0)
			{
				first = new TextNode(text, fit);
				second = new TextNode(text + fit, length - fit);
				return true;
			}
		}
		second = nullptr;
		first = nullptr;
		return false;
	}

	// A piece of a line of LayoutRichText: its size, its node and whether it
	// is a paragraph (measured, not written out).
	struct LineItem
	{
		VisualSize size;
		RDLNode* node;
		bool paragraph;
	};

	// The nodes of a display list still to be laid out.
	struct NodeRange
	{
		explicit NodeRange(const RenderDisplayList& list) : next(list.nodes.begin()), end(list.nodes.end())
		{
		}

		std::list<RDLNodePtr>::const_iterator next;
		std::list<RDLNodePtr>::const_iterator end;
	};

	// A chunk of the binary form: the node's kind and the length of its data,
	// which follows.
	struct RDLChunk
	{
		unsigned int type;
		unsigned int length;
	};

	enum RDLChunkType : unsigned int
	{
		CHUNK_ATTRIBUTES = 1,		// the attributes and the mask
		CHUNK_TEXT = 2,				// the text with its terminator
		CHUNK_POSITION = 4,			// a flags byte (1 relative h, 2 relative v), then v and h
		CHUNK_PARAGRAPH = 5,
		CHUNK_STYLE = 6,			// the style id
	};

	template <class T>
	T read_unaligned(const unsigned char* data)
	{
		T value;
		memcpy(&value, data, sizeof(T));
		return value;
	}

	template <class T>
	void write_unaligned(unsigned char* data, const T& value)
	{
		memcpy(data, &value, sizeof(T));
	}
}

//-----------------------------------------------------------------------------
// The rich text globals
//-----------------------------------------------------------------------------

// Fonts made before are released first; the scales and the drop shadow follow
// the height. (The shipped DLL used GetTextExtentExPointW only on Windows
// versions above 4; every Windows Liberty runs on has it.)
bool InitializeRichText(int height)
{
	if (initialized)
	{
		ShutdownRichText();
	}
	text_scale = height / TEXT_HEIGHT;
	image_scale = height / IMAGE_HEIGHT;

	const int shadow = static_cast<int>(text_scale + text_scale);
	DeviceTRC::set_drop_shadow_offset(shadow, shadow);
	initialized = true;
	return true;
}

// Every font made again from its standard description at the text scale.
void ReinitializeRichTextFonts()
{
	for (int i = 0; i < STANDARD_FONT_COUNT; i++)
	{
		DeviceTRC::release_font(i);
		DeviceTRC::static_set_font(i, standard_fonts[i].desc, text_scale);
	}
}

void SetStandardFont(int index, const TextRenderContext::FontDesc& desc)
{
	StandardFont& font = standard_fonts[index];
	safe_strcpy(font.name, sizeof(font.name), desc.name);
	font.desc.name = font.name;
	font.desc.bold = desc.bold;
	font.desc.italic = desc.italic;
	font.desc.underline = desc.underline;
	font.desc.height = desc.height;
}

void ShutdownRichText()
{
	for (int i = 0; i < STANDARD_FONT_COUNT; i++)
	{
		DeviceTRC::release_font(i);
	}
	initialized = false;
}

//-----------------------------------------------------------------------------
// LayoutRichText
//-----------------------------------------------------------------------------

// Before every piece with a width the destination gets a PositionNode, then a
// copy of the piece. References and styles are laid out in place. The
// context's state is restored.
bool LayoutRichText(TextRenderContext& context, const RenderDisplayList& source, int width, RenderDisplayList& dest,
	int x, int y, bool single_line, int* height, bool wrap)
{
	bool broken = false;
	std::vector<RDLNode*> pieces;		// the halves of split nodes
	context.push_state();

	const int max_width = width;
	TextNode ellipsis(AsU16(L"..."), -1);
	TextRenderAttributes ellipsis_font;
	ellipsis_font.value = 0;
	ellipsis_font.flags = ELLIPSIS_FONT;
	TRANode ellipsis_attributes(ellipsis_font, 0xFF, 0);

	context.push_state();
	ellipsis_attributes.Execute(context, false);
	VisualSize ellipsis_size;
	ellipsis.GetVisualSize(context, ellipsis_size);
	context.pop_state();

	if (single_line && ellipsis_size.width < width)
	{
		width -= ellipsis_size.width;
	}

	RDLNode* node = nullptr;
	TextJustify justify = JUSTIFY_LEFT;
	std::vector<LineItem> line;
	int remaining = width;
	int line_y = y;
	std::stack<NodeRange> ranges;
	ranges.push(NodeRange(source));

	while (!ranges.empty() || node != nullptr || !line.empty())
	{
		bool line_full = false;

		if (node == nullptr && !ranges.empty())
		{
			NodeRange& range = ranges.top();
			if (range.next == range.end)
			{
				ranges.pop();
				continue;
			}
			node = range.next->node;
			++range.next;

			if (RDLRefNode* reference = *node)
			{
				ranges.push(NodeRange(reference->get_list()));
				node = nullptr;
				continue;
			}
			if (StyleNode* style = *node)
			{
				ranges.push(NodeRange(StyleCollection::get_style(style->get_style_id())));
				node = nullptr;
				continue;
			}
		}

		if (node != nullptr)
		{
			ParagraphNode* const paragraph = *node;
			JustifyNode* const justify_node = *node;
			if (paragraph != nullptr)
			{
				node->Execute(context, false);
				VisualSize size;
				node->GetVisualSize(context, size);
				line.push_back({ size, node, true });
				node = nullptr;
			}
			else if (justify_node != nullptr)
			{
				justify = justify_node->get_justify();
				node->Execute(context, false);
				node = nullptr;
				continue;
			}
			else
			{
				VisualSize size;
				node->GetVisualSize(context, size);
				if (size.width <= remaining)
				{
					node->Execute(context, false);
					line.push_back({ size, node, false });
					remaining -= size.width;
					node = nullptr;
					continue;
				}

				// The node does not fit the rest of the line: split at a word,
				// else start the next line with it (unless the line is empty),
				// else split anywhere, else take it whole (dropped on a single
				// line).
				RDLNode* first;
				RDLNode* second;
				if (!single_line && wrap && node->SplitAtSize(context, remaining, 0, first, second))
				{
					pieces.push_back(first);
					pieces.push_back(second);
					first->GetVisualSize(context, size);
					line.push_back({ size, first, false });
					node = second;
				}
				else if (!single_line && remaining != width && wrap)
				{
				}
				else if (node->SplitAtSize(context, remaining, 1, first, second))
				{
					pieces.push_back(first);
					pieces.push_back(second);
					first->GetVisualSize(context, size);
					line.push_back({ size, first, false });
					node = second;
				}
				else
				{
					if (!single_line)
					{
						line.push_back({ size, node, false });
					}
					node = nullptr;
				}
				line_full = true;
				broken = true;
			}
		}

		if (single_line && line_full)
		{
			if (ellipsis_size.width >= max_width)
			{
				line.clear();
			}
			line.push_back({ { 0, 0, 0, 0 }, &ellipsis_attributes, false });
			line.push_back({ ellipsis_size, &ellipsis, false });
		}

		// The line's height (the largest ascent and descent) and width.
		int above = 0;
		int below = 0;
		int line_width = 0;
		for (const LineItem& item : line)
		{
			if (item.size.height - item.size.ascent > below)
			{
				below = item.size.height - item.size.ascent;
			}
			if (item.size.ascent > above)
			{
				above = item.size.ascent;
			}
			line_width += item.size.width;
		}

		int pos_x = x;
		switch (justify)
		{
		case JUSTIFY_LEFT:
			pos_x = x;
			break;
		case JUSTIFY_CENTER:
			pos_x = x + (max_width - line_width) / 2;
			break;
		case JUSTIFY_RIGHT:
			pos_x = x + max_width - line_width;
			break;
		}

		for (const LineItem& item : line)
		{
			if (!item.paragraph)
			{
				if (item.size.width > 0)
				{
					PositionNode position;
					position.set_pos_v(static_cast<float>(line_y + above - item.size.ascent));
					position.set_rel_v(false);
					position.set_pos_h(static_cast<float>(pos_x));
					position.set_rel_h(false);
					dest.nodes.push_back(RDLNodePtr(position));
				}
				dest.nodes.push_back(RDLNodePtr(*item.node));
			}
			pos_x += item.size.width;
		}

		line_y += above + below;
		line.clear();
		remaining = width;
		if (single_line)
		{
			break;
		}
	}

	for (RDLNode* piece : pieces)
	{
		delete piece;
	}
	context.pop_state();

	if (height != nullptr)
	{
		*height = line_y - y;
	}
	return broken;
}

//-----------------------------------------------------------------------------
// TextRenderContext
//-----------------------------------------------------------------------------

TextRenderContext::TextRenderContext()
{
	defaultAttributes = INITIAL_ATTRIBUTES;
	currentAttributes = defaultAttributes;
	posH = 0;
	posV = 0;
	originH = 0;
	originV = 0;
}

TextRenderContext::~TextRenderContext()
{
}

void TextRenderContext::get_state(State& state)
{
	state.attributes = currentAttributes;
	state.posH = posH;
	state.posV = posV;
	get_clip_rect(state.clip);
}

void TextRenderContext::set_state(const State& state)
{
	currentAttributes = state.attributes;
	set_pos(state.posH, state.posV);
	set_clip_rect(state.clip);
}

const TextRenderAttributes& TextRenderContext::get_current_attributes()
{
	return currentAttributes;
}

// The top of the stack while there is one.
const TextRenderAttributes& TextRenderContext::get_default_attributes()
{
	return defaultStack.empty() ? defaultAttributes : defaultStack.front();
}

void TextRenderContext::set_current_attributes(const TextRenderAttributes& attributes)
{
	currentAttributes = attributes;
}

void TextRenderContext::set_default_attributes(const TextRenderAttributes& attributes)
{
	defaultAttributes = attributes;
}

// The current attributes become the default ones.
void TextRenderContext::push_default_attributes()
{
	defaultStack.push_front(currentAttributes);
}

void TextRenderContext::pop_default_attributes()
{
	defaultStack.pop_front();
}

void TextRenderContext::clear_default_attributes()
{
	defaultStack.clear();
}

int TextRenderContext::get_pos_v()
{
	return posV;
}

void TextRenderContext::set_pos_v(int v)
{
	posV = v;
}

int TextRenderContext::get_pos_h()
{
	return posH;
}

void TextRenderContext::set_pos_h(int h)
{
	posH = h;
}

int TextRenderContext::get_origin_v()
{
	return originV;
}

void TextRenderContext::set_origin_v(int v)
{
	originV = v;
}

int TextRenderContext::get_origin_h()
{
	return originH;
}

void TextRenderContext::set_origin_h(int h)
{
	originH = h;
}

// A stack of default attributes left over is reported to the debugger.
void TextRenderContext::reset_to_default()
{
	if (!defaultStack.empty())
	{
		OutputDebugStringA(TEMPSTR("size %d\n", static_cast<int>(defaultStack.size())));
	}
	clear_default_attributes();
	currentAttributes = get_default_attributes();
}

void TextRenderContext::push_state()
{
	State state;
	get_state(state);
	states.push_front(state);
}

void TextRenderContext::pop_state()
{
	set_state(states.front());
	states.pop_front();
}

//-----------------------------------------------------------------------------
// DeviceTRC
//-----------------------------------------------------------------------------

std::string DeviceTRC::BMPImage::mImageRoot;
DeviceTRC::WinFont DeviceTRC::mFont[256];
int DeviceTRC::mDropShadowX = 2;
int DeviceTRC::mDropShadowY = 2;

DeviceTRC::WinFont::WinFont() : font(nullptr)
{
	memset(&logfont, 0, sizeof(logfont));
}

DeviceTRC::WinFont::~WinFont()
{
	if (font != nullptr)
	{
		DeleteObject(font);
		font = nullptr;
	}
}

// The description in an antialiased TrueType font (the height unscaled).
void DeviceTRC::WinFont::set(const TextRenderContext::FontDesc& desc)
{
	height = desc.height;
	memset(&logfont, 0, sizeof(logfont));
	logfont.lfHeight = height;
	logfont.lfWeight = desc.bold ? FW_BOLD : FW_NORMAL;
	logfont.lfCharSet = DEFAULT_CHARSET;
	logfont.lfOutPrecision = OUT_TT_PRECIS;
	logfont.lfClipPrecision = CLIP_DEFAULT_PRECIS;
	logfont.lfQuality = ANTIALIASED_QUALITY;
	logfont.lfPitchAndFamily = DEFAULT_PITCH | FF_DONTCARE;
	strncpy(logfont.lfFaceName, desc.name, 31);
	logfont.lfFaceName[31] = '\0';
	logfont.lfItalic = desc.italic;
	logfont.lfUnderline = desc.underline;
	logfont.lfStrikeOut = 0;
}

// The bitmap file - a relative name below the image root - selected into a
// memory device context; a notice when it does not load. Without a name, an
// empty image.
DeviceTRC::BMPImage::BMPImage(const char* name) : dc(nullptr), bitmap(nullptr), old(nullptr)
{
	width = 0.0f;
	height = 0.0f;
	if (name == nullptr)
	{
		return;
	}

	std::string path;
	const char* file = name;
	if (!(name[0] == '\\' && name[1] == '\\') && name[1] != ':')
	{
		path = mImageRoot + name;
		file = path.c_str();
	}

	bitmap = static_cast<HBITMAP>(LoadImageA(nullptr, file, IMAGE_BITMAP, 0, 0, LR_LOADFROMFILE | LR_CREATEDIBSECTION));
	if (bitmap == nullptr)
	{
		GENERAL_NOTICE(TEMPSTR("Failed to load image from \"%s\"\n", file));
		return;
	}

	HDC screen = GetDC(nullptr);
	dc = CreateCompatibleDC(screen);
	if (dc != nullptr)
	{
		DIBSECTION info;
		memset(&info, 0, sizeof(info));
		GetObjectA(bitmap, sizeof(info), &info);
		width = static_cast<float>(info.dsBm.bmWidth);
		height = static_cast<float>(info.dsBm.bmHeight);
		old = SelectObject(dc, bitmap);
	}
	ReleaseDC(nullptr, screen);
}

DeviceTRC::BMPImage::~BMPImage()
{
	if (dc != nullptr)
	{
		SelectObject(dc, old);
		DeleteDC(dc);
		dc = nullptr;
		old = nullptr;
	}
	if (bitmap != nullptr)
	{
		DeleteObject(bitmap);
		bitmap = nullptr;
	}
}

// No device, an empty clip rectangle.
DeviceTRC::DeviceTRC() : dc(nullptr)
{
	memset(&clip, 0, sizeof(clip));
}

// (The clip rectangle is zeroed in the port; the shipped constructor leaves
// it undefined until get_clip_rect reads the device's.)
DeviceTRC::DeviceTRC(HDC new_dc)
{
	memset(&clip, 0, sizeof(clip));
	bind_to_dc(new_dc);
}

DeviceTRC::~DeviceTRC()
{
}

void DeviceTRC::bind_to_dc(HDC new_dc)
{
	dc = new_dc;
}

// The font's eight styles, the height scaled; a notice for each that is not
// made.
void DeviceTRC::static_set_font(int index, const TextRenderContext::FontDesc& desc, float scale)
{
	for (int i = 0; i < 8; i++)
	{
		WinFont& font = mFont[index * 8 + i];
		FontDesc style = FONT_STYLES[i];
		style.name = desc.name;
		style.height = desc.height;
		font.set(style);
		if (font.font != nullptr)
		{
			DeleteObject(font.font);
			font.font = nullptr;
		}
		font.logfont.lfHeight = static_cast<int>(font.height * scale);
		font.font = CreateFontIndirectA(&font.logfont);
		if (font.font != nullptr)
		{
			HDC measure = CreateCompatibleDC(nullptr);
			HGDIOBJ old = SelectObject(measure, font.font);
			GetTextMetricsA(measure, &font.metrics);
			SelectObject(measure, old);
			DeleteDC(measure);
		}
		else
		{
			GENERAL_NOTICE("Failed to create font.\n");
		}
	}
}

// The font's eight styles.
void DeviceTRC::release_font(int index)
{
	for (int i = 0; i < 8; i++)
	{
		WinFont& font = mFont[index * 8 + i];
		if (font.font != nullptr)
		{
			DeleteObject(font.font);
			font.font = nullptr;
		}
	}
}

// Kept with a trailing backslash (an empty root gets one too).
void DeviceTRC::set_image_root(const char* path)
{
	BMPImage::mImageRoot = path;
	if (BMPImage::mImageRoot.empty() || BMPImage::mImageRoot.back() != '\\')
	{
		BMPImage::mImageRoot += '\\';
	}
}

void DeviceTRC::set_drop_shadow_offset(int x, int y)
{
	mDropShadowX = x;
	mDropShadowY = y;
}

int DeviceTRC::get_cell_width() const
{
	return mFont[currentAttributes.flags].metrics.tmMaxCharWidth;
}

int DeviceTRC::get_cell_height() const
{
	return mFont[currentAttributes.flags].metrics.tmHeight;
}

void DeviceTRC::get_font_metrics(int& ascent, int& descent) const
{
	ascent = mFont[currentAttributes.flags].metrics.tmAscent;
	descent = mFont[currentAttributes.flags].metrics.tmDescent;
}

// Without text no ascent or descent (the size is left as it is); a length of
// -1 is the whole text.
void DeviceTRC::get_text_visual_size(const unsigned short* text, VisualSize& size, int length) const
{
	if (text == nullptr)
	{
		size.ascent = 0;
		size.descent = 0;
		return;
	}
	if (length == -1)
	{
		length = static_cast<int>(wcslen(AsWide(text)));
	}

	const WinFont& font = mFont[currentAttributes.flags];
	SelectedFont selected(dc, font.font);
	SIZE extent;
	if (GetTextExtentPoint32W(dc, AsWide(text), length, &extent))
	{
		size.height = extent.cy;
		size.width = extent.cx;
	}
	else
	{
		size.width = 0;
		size.height = 0;
	}
	size.ascent = font.metrics.tmAscent;
	size.descent = font.metrics.tmDescent;
}

// How many characters fit the width. The extents and the size are not
// written.
void DeviceTRC::get_text_fit(const unsigned short* text, int width, int& fit, int*, VisualSize&, int length) const
{
	if (text == nullptr || length == 0)
	{
		fit = 0;
		return;
	}

	SelectedFont selected(dc, mFont[currentAttributes.flags].font);
	if (length == -1)
	{
		length = static_cast<int>(wcslen(AsWide(text)));
	}
	SIZE extent;
	if (!GetTextExtentExPointW(dc, AsWide(text), length, width, &fit, nullptr, &extent))
	{
		fit = 0;
	}
}

// Drawn (when rendering) over a dark drop shadow; the position moves on by
// the text's width.
void DeviceTRC::execute_text(const unsigned short* text, bool render, int length)
{
	if (text == nullptr)
	{
		return;
	}

	SelectedFont selected(dc, mFont[currentAttributes.flags].font);
	if (length == -1)
	{
		length = static_cast<int>(wcslen(AsWide(text)));
	}
	if (render)
	{
		SetTextAlign(dc, TA_LEFT | TA_TOP);
		SetBkColor(dc, 0);
		SetBkMode(dc, TRANSPARENT);
		SetTextColor(dc, 0x0A0A0A);
		ExtTextOutW(dc, posH + originH + mDropShadowX, posV + originV + mDropShadowY, ETO_OPAQUE, nullptr, AsWide(text),
			length, nullptr);
		SetTextColor(dc, currentAttributes.color);
		ExtTextOutW(dc, posH + originH, posV + originV, ETO_OPAQUE, nullptr, AsWide(text), length, nullptr);
	}

	SIZE extent;
	GetTextExtentPoint32W(dc, AsWide(text), length, &extent);
	posH += extent.cx;
}

// The bitmap stretched to the image scale; the position moves on by its
// width.
void DeviceTRC::execute_image(const Image* image, bool render)
{
	if (render)
	{
		StretchBlt(dc, originH + posH, originV + posV, static_cast<int>(image_scale * image->width),
			static_cast<int>(image_scale * image->height), static_cast<const BMPImage*>(image)->dc, 0, 0,
			static_cast<int>(image->width), static_cast<int>(image->height), SRCCOPY);
	}
	posH = static_cast<int>(posH + image_scale * image->width);
}

// An empty rectangle removes the clipping.
void DeviceTRC::set_clip_rect(const RECT& rect)
{
	if (dc != nullptr)
	{
		if (rect.bottom != rect.top && rect.left != rect.right)
		{
			RECT box = rect;
			OffsetRect(&box, originH, originV);
			HRGN region = CreateRectRgnIndirect(&box);
			if (region != nullptr)
			{
				if (SelectClipRgn(dc, region) == ERROR)
				{
					GENERAL_NOTICE("Failed to select clipping region into DC\n");
				}
				DeleteObject(region);
			}
		}
		else
		{
			SelectClipRgn(dc, nullptr);
		}
	}
	clip = rect;
}

// The device's clip region relative to the origin; empty when there is none.
void DeviceTRC::get_clip_rect(RECT& rect)
{
	if (dc != nullptr)
	{
		HRGN region = CreateRectRgn(0, 0, 10, 10);
		const int result = GetClipRgn(dc, region);
		if (result == 0)
		{
			memset(&clip, 0, sizeof(clip));
		}
		else if (result != -1)
		{
			RECT box;
			GetRgnBox(region, &box);
			OffsetRect(&box, -originH, -originV);
			clip = box;
		}
		DeleteObject(region);
	}
	rect = clip;
}

TextRenderContext::Image* DeviceTRC::create_image(const char* const file_name)
{
	return new BMPImage(file_name);
}

void DeviceTRC::destroy_image(Image* image)
{
	delete image;
}

//-----------------------------------------------------------------------------
// The nodes
//-----------------------------------------------------------------------------

NullNode::NullNode()
{
}

RDLNode* NullNode::Clone() const
{
	return new NullNode;
}

// TRANode: attributes, the bits of them it sets (mask) and the bits of those
// that come from the context's defaults (default mask).

TRANode::TRANode() : attributes(INITIAL_ATTRIBUTES), mask(0), defaultMask(0)
{
}

TRANode::TRANode(const TextRenderAttributes& new_attributes, unsigned int new_mask, unsigned int new_default_mask)
{
	set_attributes(new_attributes, new_mask);
	defaultMask = new_default_mask;
}

TRANode::~TRANode()
{
}

void TRANode::set_attributes(const TextRenderAttributes& new_attributes, unsigned int new_mask)
{
	mask = new_mask;
	attributes.value = new_attributes.value & new_mask;
}

// The masked bits from the node (those of the default mask from the
// context's defaults), the rest kept.
void TRANode::Execute(TextRenderContext& context, bool)
{
	const TextRenderAttributes current = context.get_current_attributes();
	const TextRenderAttributes& defaults = context.get_default_attributes();
	TextRenderAttributes result;
	result.value = (((attributes.value & ~defaultMask) | (defaults.value & defaultMask)) & mask) | (current.value & ~mask);
	context.set_current_attributes(result);
}

void TRANode::GetElementSize(int& size) const
{
	size = 0;
}

void TRANode::GetElementPos(int, TextRenderContext&, int& pos) const
{
	pos = 0;
}

void TRANode::GetVisualSize(const TextRenderContext&, VisualSize& size) const
{
	size.width = 0;
	size.height = 0;
	size.ascent = 0;
	size.descent = 0;
}

bool TRANode::SplitAtSize(const TextRenderContext&, int, unsigned int, RDLNode*& first, RDLNode*& second) const
{
	second = nullptr;
	first = nullptr;
	return false;
}

RDLNode* TRANode::Clone() const
{
	return new TRANode(attributes, mask, defaultMask);
}

TRANode::operator TRANode*()
{
	return this;
}

TRANode::operator const TRANode*() const
{
	return this;
}

void TRANode::Update(float)
{
}

const TextRenderAttributes& TRANode::get_attributes()
{
	return attributes;
}

unsigned int TRANode::get_default_mask()
{
	return defaultMask;
}

unsigned int TRANode::get_mask()
{
	return mask;
}

void TRANode::set_mask(unsigned int new_mask)
{
	mask = new_mask;
}

void TRANode::set_default_mask(unsigned int new_default_mask)
{
	defaultMask = new_default_mask;
}

// TextNode: text of its own.

TextNode::TextNode()
{
}

TextNode::TextNode(const std::wstring& new_text, int length)
{
	set_text(new_text, length);
}

TextNode::TextNode(const unsigned short* new_text, int length)
{
	set_text(new_text, length);
}

TextNode::~TextNode()
{
}

// A negative length: the whole text.
void TextNode::set_text(const std::wstring& new_text, int length)
{
	size_t count = new_text.length();
	if (length >= 0 && static_cast<size_t>(length) < count)
	{
		count = length;
	}
	text.assign(new_text.c_str(), count);
}

// A negative length: up to the terminator.
void TextNode::set_text(const unsigned short* new_text, int length)
{
	if (length < 0)
	{
		length = static_cast<int>(wcslen(AsWide(new_text)));
	}
	text.assign(AsWide(new_text), length);
}

void TextNode::append_text(const unsigned short* more_text, int length)
{
	text.append(AsWide(more_text), length);
}

// At most 'length' characters of the text (a negative length: all of it).
void TextNode::append_text(const std::wstring& more_text, int length)
{
	size_t count = more_text.length();
	if (static_cast<size_t>(length) < count)
	{
		count = length;
	}
	text.append(more_text.c_str(), count);
}

const std::wstring& TextNode::get_text() const
{
	return text;
}

TextNode::operator TextNode*()
{
	return this;
}

TextNode::operator const TextNode*() const
{
	return this;
}

void TextNode::Update(float)
{
}

void TextNode::Execute(TextRenderContext& context, bool render)
{
	context.execute_text(AsU16(text.c_str()), render, static_cast<int>(text.length()));
}

void TextNode::GetVisualSize(const TextRenderContext& context, VisualSize& size) const
{
	context.get_text_visual_size(AsU16(text.c_str()), size, static_cast<int>(text.length()));
}

void TextNode::GetElementSize(int& size) const
{
	size = static_cast<int>(text.length());
}

// The width of the text before the element; 0 outside the text.
void TextNode::GetElementPos(int element, TextRenderContext& context, int& pos) const
{
	int size;
	GetElementSize(size);
	if (element >= 0 && element < size)
	{
		VisualSize visual;
		context.get_text_visual_size(AsU16(text.c_str()), visual, element);
		pos = visual.width;
	}
	else
	{
		pos = 0;
	}
}

bool TextNode::SplitAtSize(const TextRenderContext& context, int size, unsigned int flags, RDLNode*& first,
	RDLNode*& second) const
{
	return split_text(AsU16(text.c_str()), static_cast<int>(text.length()), context, size, flags, first, second);
}

RDLNode* TextNode::Clone() const
{
	return new TextNode(AsU16(text.c_str()), static_cast<int>(text.length()));
}

// TextPtrNode: text it points to.

TextPtrNode::TextPtrNode() : text(nullptr), length(0)
{
}

TextPtrNode::TextPtrNode(const unsigned short* new_text, int new_length)
{
	set_text(new_text, new_length);
}

// A negative length: up to the terminator.
void TextPtrNode::set_text(const unsigned short* new_text, int new_length)
{
	if (new_length < 0)
	{
		new_length = static_cast<int>(wcslen(AsWide(new_text)));
	}
	text = new_text;
	length = new_length;
}

void TextPtrNode::Execute(TextRenderContext& context, bool render)
{
	context.execute_text(text, render, length);
}

void TextPtrNode::GetVisualSize(const TextRenderContext& context, VisualSize& size) const
{
	context.get_text_visual_size(text, size, length);
}

void TextPtrNode::GetElementSize(int& size) const
{
	size = length;
}

// The width of the text before the element; 0 outside the text.
void TextPtrNode::GetElementPos(int element, TextRenderContext& context, int& pos) const
{
	int size;
	GetElementSize(size);
	if (element >= 0 && element < size)
	{
		VisualSize visual;
		context.get_text_visual_size(text, visual, element);
		pos = visual.width;
	}
	else
	{
		pos = 0;
	}
}

bool TextPtrNode::SplitAtSize(const TextRenderContext& context, int size, unsigned int flags, RDLNode*& first,
	RDLNode*& second) const
{
	return split_text(text, length, context, size, flags, first, second);
}

RDLNode* TextPtrNode::Clone() const
{
	return new TextPtrNode(text, length);
}

// AttribStackNode: 0 the current attributes become the default ones, 1 back
// to the previous defaults, 2 all of them dropped; any other operation does
// nothing.

AttribStackNode::AttribStackNode() : op(static_cast<Op>(3))
{
}

AttribStackNode::AttribStackNode(Op new_op) : op(new_op)
{
}

void AttribStackNode::Execute(TextRenderContext& context, bool)
{
	switch (op)
	{
	case 0:
		context.push_default_attributes();
		break;
	case 1:
		context.pop_default_attributes();
		break;
	case 2:
		context.clear_default_attributes();
		break;
	}
}

RDLNode* AttribStackNode::Clone() const
{
	return new AttribStackNode(op);
}

AttribStackNode::Op AttribStackNode::get_operation()
{
	return op;
}

void AttribStackNode::set_operation(Op new_op)
{
	op = new_op;
}

// ImageNode: an image of the context, at the image scale.

ImageNode::ImageNode() : image(nullptr)
{
}

ImageNode::ImageNode(const TextRenderContext::Image* new_image) : image(new_image)
{
}

ImageNode::~ImageNode()
{
	image = nullptr;
}

void ImageNode::Execute(TextRenderContext& context, bool render)
{
	context.execute_image(image, render);
}

void ImageNode::GetVisualSize(const TextRenderContext&, VisualSize& size) const
{
	if (image != nullptr)
	{
		size.width = static_cast<int>(image_scale * image->width);
		size.height = static_cast<int>(image_scale * image->height);
		size.ascent = size.height;
		size.descent = 0;
	}
	else
	{
		size.width = 0;
		size.height = 0;
		size.ascent = 0;
		size.descent = 0;
	}
}

// One element with an image.
void ImageNode::GetElementSize(int& size) const
{
	size = image != nullptr ? 1 : 0;
}

RDLNode* ImageNode::Clone() const
{
	return new ImageNode(image);
}

const TextRenderContext::Image* ImageNode::get_image()
{
	return image;
}

void ImageNode::set_image(const TextRenderContext::Image* new_image)
{
	image = new_image;
}

// PositionNode: a place, each coordinate absolute or relative to the
// context's.

PositionNode::PositionNode() : rel_h(false), rel_v(false), v(0.0f), h(0.0f)
{
}

void PositionNode::set_pos(float new_h, float new_v)
{
	h = new_h;
	v = new_v;
}

bool PositionNode::is_rel_h()
{
	return rel_h;
}

bool PositionNode::is_rel_v()
{
	return rel_v;
}

void PositionNode::set_rel_h(bool relative)
{
	rel_h = relative;
}

void PositionNode::set_rel_v(bool relative)
{
	rel_v = relative;
}

void PositionNode::Execute(TextRenderContext& context, bool)
{
	float x = h;
	if (rel_h)
	{
		x += context.get_pos_h();
	}
	float y = v;
	if (rel_v)
	{
		y += context.get_pos_v();
	}
	context.set_pos(static_cast<int>(x), static_cast<int>(y));
}

// A relative move takes its own room.
void PositionNode::GetVisualSize(const TextRenderContext&, VisualSize& size) const
{
	size.width = rel_h ? static_cast<int>(h) : 0;
	size.height = rel_v ? static_cast<int>(v) : 0;
	size.ascent = 0;
	size.descent = 0;
}

RDLNode* PositionNode::Clone() const
{
	PositionNode* const node = new PositionNode;
	node->set_rel_h(rel_h);
	node->set_rel_v(rel_v);
	node->set_pos(h, v);
	return node;
}

// ParagraphNode: a line break, as high as a line of the current font.

void ParagraphNode::GetVisualSize(const TextRenderContext& context, VisualSize& size) const
{
	size.width = 0;
	size.height = context.get_cell_height();
	context.get_font_metrics(size.ascent, size.descent);
}

RDLNode* ParagraphNode::Clone() const
{
	return new ParagraphNode;
}

// JustifyNode: how the following lines are justified (LayoutRichText).

JustifyNode::JustifyNode(TextJustify new_justify) : justify(new_justify)
{
}

RDLNode* JustifyNode::Clone() const
{
	return new JustifyNode(justify);
}

TextJustify JustifyNode::get_justify()
{
	return justify;
}

void JustifyNode::set_justify(TextJustify new_justify)
{
	justify = new_justify;
}

// ClipNode: the context's clip rectangle.

ClipNode::ClipNode()
{
	memset(&rect, 0, sizeof(rect));
}

ClipNode::ClipNode(const RECT& new_rect) : rect(new_rect)
{
}

void ClipNode::set_rect(const RECT& new_rect)
{
	rect = new_rect;
}

void ClipNode::Execute(TextRenderContext& context, bool)
{
	context.set_clip_rect(rect);
}

RDLNode* ClipNode::Clone() const
{
	return new ClipNode(rect);
}

// StyleNode: a style's list, executed in place.

StyleNode::StyleNode() : style_id(0)
{
}

StyleNode::StyleNode(unsigned short new_style_id) : style_id(new_style_id)
{
}

unsigned short StyleNode::get_style_id()
{
	return style_id;
}

void StyleNode::set_style_id(unsigned short new_style_id)
{
	style_id = new_style_id;
}

void StyleNode::Execute(TextRenderContext& context, bool render)
{
	StyleCollection::get_style(style_id).execute(context, render);
}

RDLNode* StyleNode::Clone() const
{
	return new StyleNode(style_id);
}

// RDLRefNode: another display list, executed in place (not owned).

void RDLRefNode::Execute(TextRenderContext& context, bool render)
{
	list.execute(context, render);
}

void RDLRefNode::Update(float delta)
{
	list.update(delta);
}

void RDLRefNode::GetElementSize(int& size) const
{
	size = list.get_element_count();
}

// The horizontal position of the list's element.
void RDLRefNode::GetElementPos(int element, TextRenderContext& context, int& pos) const
{
	float x;
	float y;
	float height;
	if (list.get_element_pos(context, element, x, y, height))
	{
		pos = static_cast<int>(x);
	}
	else
	{
		pos = 0;
	}
}

RDLNode* RDLRefNode::Clone() const
{
	return new RDLRefNode(list);
}

//-----------------------------------------------------------------------------
// RenderDisplayList
//-----------------------------------------------------------------------------

void RenderDisplayList::execute(TextRenderContext& context, bool render)
{
	for (RDLNodePtr& entry : nodes)
	{
		entry.node->Execute(context, render);
	}
}

void RenderDisplayList::update(float delta)
{
	for (RDLNodePtr& entry : nodes)
	{
		entry.node->Update(delta);
	}
}

// The list executed without rendering from the defaults at 0, 0: the extent
// the positions it reaches cover, and the largest ascent. The context's
// state is kept.
void RenderDisplayList::get_dimensions(TextRenderContext& context, float& width, float& height, float& ascent)
{
	float max_x = 0.0f;
	float min_x = 100000.0f;
	float max_y = 0.0f;
	float min_y = 100000.0f;
	float max_ascent = 0.0f;

	context.push_state();
	context.reset_to_default();
	context.set_pos(0, 0);
	for (RDLNodePtr& entry : nodes)
	{
		VisualSize size;
		entry.node->GetVisualSize(context, size);
		entry.node->Execute(context, false);

		const float x = static_cast<float>(context.get_pos_h());
		const float y = static_cast<float>(context.get_pos_v());
		max_x = max_x < x ? x : max_x;
		min_x = x < min_x ? x : min_x;
		max_y = max_y < y ? y : max_y;
		min_y = y < min_y ? y : min_y;
		max_ascent = max_ascent < size.ascent ? static_cast<float>(size.ascent) : max_ascent;
	}
	context.pop_state();

	width = max_x - min_x;
	height = max_y - min_y;
	ascent = max_ascent;
}

// The nodes' element counts added up.
int RenderDisplayList::get_element_count() const
{
	int count = 0;
	for (const RDLNodePtr& entry : nodes)
	{
		int size;
		entry.node->GetElementSize(size);
		count += size;
	}
	return count;
}

// The nodes before the element are executed (without rendering) to move the
// context along; the element's node gives its offset. Always true.
bool RenderDisplayList::get_element_pos(TextRenderContext& context, int element, float& x, float& y, float& height)
{
	int pos = 0;
	for (RDLNodePtr& entry : nodes)
	{
		int size;
		entry.node->GetElementSize(size);
		if (element < size)
		{
			entry.node->GetElementPos(element, context, pos);
			break;
		}
		entry.node->Execute(context, false);
		element -= size;
	}
	x = static_cast<float>(context.get_pos_h() + pos);
	y = static_cast<float>(context.get_pos_v());
	height = static_cast<float>(context.get_cell_height());
	return true;
}

void RenderDisplayList::optimize()
{
}

// The texts of two lists (their TextNodes' and TextPtrNodes' characters, the
// other nodes skipped) compared as one string each, with or without case:
// the difference of the first two characters that differ; at the end 0 when
// both end together, 1 when the first is longer, -1 when the second is.
// As shipped, a node of the second list that had text is read again. (The
// shipped walk of the second list stopped at the first list's end, so past
// its own end it read the list's head node as a node.)
int lex_compare(const RenderDisplayList& first, const RenderDisplayList& second, bool case_sensitive)
{
	std::list<RDLNodePtr>::const_iterator it_first = first.nodes.begin();
	std::list<RDLNodePtr>::const_iterator it_second = second.nodes.begin();
	const unsigned short* text_first = nullptr;
	int length_first = 0;
	const unsigned short* text_second = nullptr;
	int length_second = 0;

	for (;;)
	{
		for (; text_first == nullptr && it_first != first.nodes.end(); ++it_first)
		{
			RDLNode* const node = it_first->node;
			const TextNode* const text_node = *node;
			const TextPtrNode* const text_ptr_node = *node;
			if (text_node != nullptr)
			{
				length_first = static_cast<int>(text_node->text.length());
				if (length_first != 0)
				{
					text_first = AsU16(text_node->text.c_str());
				}
			}
			else if (text_ptr_node != nullptr)
			{
				text_first = text_ptr_node->get_text();
				length_first = text_ptr_node->get_text_length();
			}
		}
		while (text_second == nullptr && it_second != second.nodes.end())
		{
			RDLNode* const node = it_second->node;
			const TextNode* const text_node = *node;
			const TextPtrNode* const text_ptr_node = *node;
			if (text_node != nullptr)
			{
				length_second = static_cast<int>(text_node->text.length());
				if (length_second != 0)
				{
					text_second = AsU16(text_node->text.c_str());
					break;
				}
			}
			else if (text_ptr_node != nullptr)
			{
				text_second = text_ptr_node->get_text();
				length_second = text_ptr_node->get_text_length();
				break;
			}
			++it_second;
		}

		if (text_second == nullptr)
		{
			return text_first != nullptr ? 1 : 0;
		}
		if (text_first == nullptr)
		{
			return -1;
		}
		while (length_first > 0 && length_second > 0)
		{
			const int difference = case_sensitive ? *text_first - *text_second
				: static_cast<int>(towlower(*text_first)) - static_cast<int>(towlower(*text_second));
			if (difference != 0)
			{
				return difference;
			}
			text_first++;
			text_second++;
			length_first--;
			length_second--;
		}
		if (length_first <= 0)
		{
			text_first = nullptr;
			length_first = 0;
		}
		if (length_second <= 0)
		{
			text_second = nullptr;
			length_second = 0;
		}
	}
}

//-----------------------------------------------------------------------------
// StyleCollection
//-----------------------------------------------------------------------------

std::map<unsigned short, StyleCollection::Style> StyleCollection::mStyles;

// One TRANode of the attributes: every bit set by it, none from the
// defaults.
void StyleCollection::Style::set(const TextRenderAttributes& attributes)
{
	nodes.clear();
	const TRANode node(attributes, 0xFFFFFFFF, 0);
	nodes.push_back(RDLNodePtr(node));
}

// The style's nodes are replaced by clones of the list's.
void StyleCollection::set_style(unsigned short id, const RenderDisplayList& style)
{
	mStyles[id].nodes = style.nodes;
}

void StyleCollection::set_style(unsigned short id, const TextRenderAttributes& attributes)
{
	mStyles[id].set(attributes);
}

// An unknown style is an empty list.
RenderDisplayList& StyleCollection::get_style(unsigned short id)
{
	const auto it = mStyles.find(id);
	if (it != mStyles.end())
	{
		return it->second;
	}
	static RenderDisplayList empty;
	return empty;
}

// Does nothing.
void StyleCollection::remove_style(unsigned short)
{
}

//-----------------------------------------------------------------------------
// The binary form
//-----------------------------------------------------------------------------

// Each chunk made a node of its kind and added to the list; an unknown kind
// makes the answer false, an empty chunk is skipped. A chunk that runs past
// the end of the buffer ends the reading and makes the answer false.
bool BinaryRDLReader::read_buffer(RenderDisplayList& list, const char* buffer, unsigned int size)
{
	bool result = true;
	const unsigned char* chunk = reinterpret_cast<const unsigned char*>(buffer);
	while (size >= sizeof(RDLChunk))
	{
		const RDLChunk header = read_unaligned<RDLChunk>(chunk);
		const unsigned char* const data = chunk + sizeof(RDLChunk);
		if (header.length > size - sizeof(RDLChunk))
		{
			result = false;
			break;
		}
		if (header.length != 0)
		{
			switch (header.type)
			{
			case CHUNK_ATTRIBUTES:
				{
					TextRenderAttributes attributes;
					attributes.value = read_unaligned<unsigned int>(data);
					const TRANode node(attributes, read_unaligned<unsigned int>(data + 4), 0);
					list.nodes.push_back(RDLNodePtr(node));
				}
				break;

			case CHUNK_TEXT:
				{
					const unsigned short* const source = reinterpret_cast<const unsigned short*>(data);
					const TextNode node(source, static_cast<int>(wcsnlen(AsWide(source), header.length / 2)));
					list.nodes.push_back(RDLNodePtr(node));
				}
				break;

			case CHUNK_POSITION:
				{
					const unsigned char flags = data[0];
					PositionNode node;
					node.set_pos(read_unaligned<float>(data + 5), read_unaligned<float>(data + 1));
					node.set_rel_h((flags & 1) != 0);
					node.set_rel_v((flags & 2) != 0);
					list.nodes.push_back(RDLNodePtr(node));
				}
				break;

			case CHUNK_PARAGRAPH:
				{
					const ParagraphNode node;
					list.nodes.push_back(RDLNodePtr(node));
				}
				break;

			case CHUNK_STYLE:
				{
					const StyleNode node(read_unaligned<unsigned short>(data));
					list.nodes.push_back(RDLNodePtr(node));
				}
				break;

			default:
				result = false;
				break;
			}
		}

		const unsigned int skip = header.length + sizeof(RDLChunk);
		chunk += skip;
		size -= skip;
	}
	return result;
}

// The texts of the chunks one after the other, as much as fits 'max_length'
// with the terminator. A kind other than the ones read_buffer knows, a style
// included, or a chunk that runs past the end of the buffer makes the answer
// false. 'length' is not written.
bool BinaryRDLReader::extract_text_from_buffer(unsigned short* text, unsigned int max_length, unsigned int&,
	const char* buffer, unsigned int size)
{
	bool result = true;
	unsigned int count = 0;
	const unsigned char* chunk = reinterpret_cast<const unsigned char*>(buffer);
	while (size >= sizeof(RDLChunk) && count < max_length)
	{
		const RDLChunk header = read_unaligned<RDLChunk>(chunk);
		if (header.length > size - sizeof(RDLChunk))
		{
			result = false;
			break;
		}
		if (header.length != 0)
		{
			switch (header.type)
			{
			case CHUNK_ATTRIBUTES:
			case 3:
			case CHUNK_POSITION:
			case CHUNK_PARAGRAPH:
				break;

			case CHUNK_TEXT:
				{
					const wchar_t* const source = reinterpret_cast<const wchar_t*>(chunk + sizeof(RDLChunk));
					unsigned int length = static_cast<unsigned int>(wcsnlen(source, header.length / 2));
					if (length > max_length - count - 1)
					{
						length = max_length - count - 1;
					}
					wcsncpy(AsWide(text + count), source, length);
					count += length;
				}
				break;

			default:
				result = false;
				break;
			}
		}
		const unsigned int skip = header.length + sizeof(RDLChunk);
		chunk += skip;
		size -= skip;
	}
	text[count] = 0;
	return result;
}

// Reading a file is not supported.
bool BinaryRDLReader::read_file(RenderDisplayList&, const char*)
{
	return false;
}

// A reference writes its list in place; nodes of other kinds than the
// reader's write nothing. False when the buffer is too small ('written' then
// counts what fitted).
bool BinaryRDLWriter::write_buffer(const RenderDisplayList& list, char* buffer, unsigned int size, unsigned int& written)
{
	unsigned int offset = 0;
	for (const RDLNodePtr& entry : list.nodes)
	{
		unsigned char* const chunk = reinterpret_cast<unsigned char*>(buffer) + offset;
		unsigned char* const data = chunk + sizeof(RDLChunk);
		RDLNode* const node = entry.node;
		TRANode* const tra = *node;
		PositionNode* const position = *node;
		TextNode* const text = *node;
		RDLRefNode* const reference = *node;
		ParagraphNode* const paragraph = *node;
		StyleNode* const style = *node;
		TextPtrNode* const text_ptr = *node;

		RDLChunk header = { 0, 0 };
		if (tra != nullptr)
		{
			header = { CHUNK_ATTRIBUTES, 8 };
		}
		else if (position != nullptr)
		{
			header = { CHUNK_POSITION, 9 };
		}
		else if (text_ptr != nullptr)
		{
			header = { CHUNK_TEXT, (text_ptr->get_text_length() + 1u) * 2u };
		}
		else if (text != nullptr)
		{
			header = { CHUNK_TEXT, static_cast<unsigned int>(text->text.length() + 1) * 2u };
		}
		else if (paragraph != nullptr)
		{
			header = { CHUNK_PARAGRAPH, 0 };
		}
		else if (style != nullptr)
		{
			header = { CHUNK_STYLE, sizeof(unsigned short) };
		}
		else if (reference != nullptr)
		{
			unsigned int reference_written = 0;
			if (!write_buffer(reference->get_list(), reinterpret_cast<char*>(chunk), size - offset, reference_written))
			{
				written = offset + reference_written;
				return false;
			}
			offset += reference_written;
			continue;
		}
		else
		{
			continue;
		}

		if (offset + sizeof(RDLChunk) + header.length > size)
		{
			written = offset;
			return false;
		}
		write_unaligned(chunk, header);
		switch (header.type)
		{
		case CHUNK_ATTRIBUTES:
			write_unaligned(data, tra->attributes.value);
			write_unaligned(data + 4, tra->mask);
			break;
		case CHUNK_POSITION:
			data[0] = static_cast<unsigned char>((position->is_rel_v() ? 2 : 0) | (position->is_rel_h() ? 1 : 0));
			write_unaligned(data + 1, position->get_pos_v());
			write_unaligned(data + 5, position->get_pos_h());
			break;
		case CHUNK_TEXT:
			if (text_ptr != nullptr)
			{
				memcpy(data, text_ptr->get_text(), header.length - 2);
				write_unaligned<unsigned short>(data + header.length - 2, 0);
			}
			else
			{
				memcpy(data, text->text.c_str(), header.length);
			}
			break;
		case CHUNK_STYLE:
			write_unaligned(data, style->get_style_id());
			break;
		}
		offset += sizeof(RDLChunk) + header.length;
	}
	written = offset;
	return true;
}

// Writing a file is not supported.
bool BinaryRDLWriter::write_file(const RenderDisplayList&, const char*)
{
	return false;
}
