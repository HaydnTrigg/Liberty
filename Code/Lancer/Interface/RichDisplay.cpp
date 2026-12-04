#include <string.h>
#include <wchar.h>
#include <wctype.h>

#include <algorithm>
#include <vector>

#include <windows.h>

#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <Common/JustifyNode.h>
#include <Common/ParagraphNode.h>
#include <Common/RDLRefNode.h>
#include <Common/StyleCollection.h>
#include <Common/TextNode.h>
#include <Common/TextPtrNode.h>
#include <Common/TextRenderContext.h>
#include <Common/TRANode.h>
#include <Common/TString.h>
#include <Common/XMLReader.h>
#include <Core/TempStr.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <ImeUi/IMEFocus.h>
#include <RP9/RenderPipeline.h>
#include <x86math/Matrix4.h>
#include <x86math/Vector4.h>

#include "cmn/OpenGL.h"
#include "cmn/QuadCache.h"
#include "cmn/Timing.h"
#include "Interface/FLIme.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextEditWin.h"
#include "Interface/RichTextWin.h"
#include "Interface/UIPage.h"
#include "Interface/UIScroll.h"
#include "Interface/WinFactory.h"
#include "PixelFormat.h"

/*
 * Interface/RichDisplay.cpp
 *
 * The interface's rich text windows: a display list of Common.dll's rich text
 * nodes laid out to the window's width, drawn with GDI into a memory bitmap
 * and shown through a BigImage component; the edit control on top of it; the
 * readers that make display lists from XML texts and from the resource DLLs'
 * infocards; the rich text's fonts and styles.
 */

static WINFACTORY<RichTextWin> richTextWinFactory("RichTextWin");
static WINFACTORY<RichTextEditWin> richTextEditWinFactory("RichTextEditWin");

static constexpr int TEXT_MARGIN = 2;				// pixels left and right of the text
static constexpr float CURSOR_BLINK_TIME = 0.5f;	// seconds the edit control's cursor is on, and off
static constexpr float CURSOR_SCALE = 1.0f;			// the cursor's height, in lines
static constexpr float CURSOR_INSET = 2.0f;			// pixels the cursor is shorter by at each end

// The windows' key event test of Ctrl: KEYMOD_CONTROL and the bit above it.
static constexpr int CONTROL_HELD = KEYMOD_CONTROL | (KEYMOD_CONTROL << 1);

static constexpr unsigned char defaultOutlineColor[4] = { 0, 255, 0, 255 };	// green
static int scrollBarCount = 1;					// numbers the scroll bars' names

// ---- RichTextDC ----------------------------------------------------------------

void RichTextDC::release()
{
	if (dc)
	{
		if (old)
			SelectObject(dc, old);
		if (bitmap)
			DeleteObject(bitmap);
		DeleteDC(dc);
	}
	width = height = -1;
	old = NULL;
	bitmap = NULL;
	dc = NULL;
}

// ---- BaseRichTextWin -------------------------------------------------------------

BaseRichTextWin::BaseRichTextWin()
{
	outline = false;
	frozen = false;
	memcpy(outlineColor, defaultOutlineColor, sizeof(outlineColor));
	scrollX = scrollY = 0;
	set_origin(0, 0);
	scrollV = scrollH = nullptr;
	autoScrollBar = false;
	scrollSize = 0.02f;
	margin = 0.002f;
	textHeight = 0;
	pitch = 0;
	verticalAlign = RICHTEXT_ALIGN_SCROLL;
	noHit = false;
	hasTip = false;
	tip.clear();
	tip.id = static_cast<int>(reinterpret_cast<intptr_t>(this));
	tip.ids = 0;
	set_follow_end(false);
	width = height = 0.0f;
	left = top = right = bottom = 0.0f;
	rect.left = rect.right = rect.top = rect.bottom = pixelWidth = pixelHeight = 0;
	alpha = 1.0f;
	textOffset.zero();
	dirtyLayout = dirtyImage = false;
	invalidate(true, true);
}

BaseRichTextWin::~BaseRichTextWin()
{
}

void BaseRichTextWin::set_outline(bool value)
{
	outline = value;
}

void BaseRichTextWin::set_outline_color(const RGBA& color)
{
	outlineColor[0] = color.r;
	outlineColor[1] = color.g;
	outlineColor[2] = color.b;
	outlineColor[3] = color.a;
}

void BaseRichTextWin::set_no_hit(bool value)
{
	noHit = value;
}

void BaseRichTextWin::set_has_tip(bool value)
{
	hasTip = value;
}

ToolTipInfo* BaseRichTextWin::get_tool_tip()
{
	return &tip;
}

void BaseRichTextWin::set_scroll(int x, int y)
{
	bool changed = false;
	if (x != scrollX && x >= 0)
	{
		scrollX = x;
		changed = true;
	}
	if (y != scrollY && y >= 0)
	{
		scrollY = y;
		changed = true;
	}
	if (changed)
	{
		set_origin(-scrollY, -scrollX);
		invalidate(true, false);
		if (scrollV != nullptr)
			scrollV->set_pos(static_cast<float>(scrollY));
		if (scrollH != nullptr)
			scrollH->set_pos(static_cast<float>(scrollX));
	}
}

void BaseRichTextWin::get_scroll(int* x, int* y)
{
	*x = scrollX;
	switch (verticalAlign)
	{
	case RICHTEXT_ALIGN_SCROLL:
		*y = scrollY;
		break;
	case RICHTEXT_ALIGN_TOP:
		*y = 0;
		break;
	case RICHTEXT_ALIGN_CENTER:
		*y = -((pixelHeight - textHeight) / 2);
		break;
	case RICHTEXT_ALIGN_BOTTOM:
		*y = textHeight - pixelHeight;
		break;
	}
}

void BaseRichTextWin::set_auto_scroll_bar(bool value)
{
	autoScrollBar = value;
	invalidate(true, true);
}

void BaseRichTextWin::scroll_to_end()
{
	set_scroll(scrollX, textHeight > pixelHeight ? textHeight - pixelHeight : 0);
}

void BaseRichTextWin::scroll_to_start()
{
	set_scroll(scrollX, 0);
}

void BaseRichTextWin::set_follow_end(bool value)
{
	followEnd = value;
}

void BaseRichTextWin::set_vertical_align(int value)
{
	verticalAlign = value;
	invalidate(true, false);
}

void BaseRichTextWin::set_frozen(bool value)
{
	frozen = value;
}

UIScroll* BaseRichTextWin::create_scroll_bar()
{
	UIPage::ScrollParams desc;
	desc.height = height;
	desc.width = scrollSize;
	desc.first = 0.0f;
	desc.last = static_cast<float>((std::max)(textHeight, pixelHeight));
	desc.step = static_cast<float>(pixelHeight / 10);
	desc.page = static_cast<float>(pixelHeight);
	desc.horizontal = false;

	UIScroll* scroll = static_cast<UIScroll*>(Win3D_CreateWindow(TEMPSTR("ScrollV_%d", scrollBarCount++), "UIScroll",
		this, reinterpret_cast<MsgArg>(&desc)));
	if (scroll != nullptr)
	{
		scroll->set_offset(mul(transform, Vector(margin + width, 0.0f, 0.0f)));
		scroll->place(transform);
	}
	return scroll;
}

void BaseRichTextWin::show_scroll_bar(bool value)
{
	if (value)
	{
		if (scrollV == nullptr)
		{
			scrollV = create_scroll_bar();
			if (scrollV != nullptr)
				scrollV->set_pos(static_cast<float>(scrollY));
		}
	}
	else if (scrollV != nullptr)
	{
		delete scrollV;
		scrollV = nullptr;
	}
}

float BaseRichTextWin::get_margin()
{
	return margin;
}

void BaseRichTextWin::set_position(const Vector& position)
{
	const Vector old = textOffset;
	textOffset = position;
	WinControl::move_to(transform.translation - old + textOffset);
}

void BaseRichTextWin::set_size(float width, float height)
{
	this->width = width;
	this->height = height;
	if (scrollV != nullptr)
	{
		scrollV->set_size(scrollSize, height);
		Transform t;
		t.set_position(this->width, 0.0f, 0.0f);
		scrollV->place(transform.multiply(t));
	}
	if (scrollH != nullptr)
	{
		scrollH->set_size(this->width, scrollSize);
		Transform t;
		t.set_position(0.0f, this->height, 0.0f);
		scrollH->place(transform.multiply(t));
	}
}

// The power of two that holds a size (1 for 0 and below).
static int PowerOfTwo(int size)
{
	int result = 1;
	if (size < 0)
		return result;
	const bool exact = (size & (size - 1)) == 0;
	while (size != 0)
	{
		size >>= 1;
		result <<= 1;
	}
	return exact ? result >> 1 : result;
}

// The window's corners projected to the screen; a bitmap of the powers of two
// that hold the rectangle and an image of its size when they change.
void BaseRichTextWin::update_rect()
{
	int vx, vy, vw, vh;
	DALib::Pipeline->get_viewport(&vx, &vy, &vw, &vh);
	Matrix4 projection;
	DALib::Pipeline->get_projection(projection);

	const Vector corner = transform.rotate_translate(Vector(0.0f, 0.0f, 0.0f));
	Vector4 p = projection * Vector4(corner.x, corner.y, corner.z, 1.0f);
	if (p.w == 0.0f)
		return;
	p *= 1.0f / p.w;

	const Vector corner2 = transform.rotate_translate(Vector(width, -height, 0.0f));
	Vector4 p2 = projection * Vector4(corner2.x, corner2.y, corner2.z, 1.0f);
	if (p2.w == 0.0f)
		return;
	left = corner.x;
	right = corner2.x;
	top = corner.y;
	bottom = corner2.y;
	p2 *= 1.0f / p2.w;

	rect.left = static_cast<int>((1.0f - p.x) * vw * 0.5f + vx);
	rect.top = static_cast<int>((p.y + 1.0f) * vh * 0.5f + vy);
	rect.right = static_cast<int>((1.0f - p2.x) * vw * 0.5f + vx);
	rect.bottom = static_cast<int>((p2.y + 1.0f) * vh * 0.5f + vy);

	const int oldWidth = pixelWidth;
	const int oldHeight = pixelHeight;
	pixelWidth = rect.right - rect.left;
	pixelHeight = rect.bottom - rect.top;
	const int w2 = PowerOfTwo(pixelWidth);
	const int h2 = PowerOfTwo(pixelHeight);
	if (h2 > 0 && w2 > 0 && (dc.get_height() != h2 || dc.get_width() != w2))
	{
		dc.release();
		dc.create(w2, h2);
		dirtyImage = true;
		pitch = dc.get_width() * sizeof(unsigned short);
		if (pitch & 3)
			pitch = pitch - (pitch & 3) + 4;

		std::vector<U8> pixels(pitch * dc.get_height(), 0);
		PixelFormatID sourceFormat(16, 5, 5, 5, 1);
		PixelFormatID textureFormat(16, 5, 5, 5, 1);
		BIGIMAGEDESC desc(DALib::Pipeline, &textureFormat.pf, pixels.data(), &sourceFormat.pf, dc.get_width(),
			dc.get_height(), pitch, QuadCache::DrawImage);
		COMPTR<IDAComponent> instance;
		if (DALib::Dacom->CreateInstance(&desc, instance) == GR_OK)
		{
			if (instance->QueryInterface(IID_IBigImage2, image) != GR_OK)
				GENERAL_ERROR("Failed to query IBigImage2 interface.\n");
		}
		else
		{
			GENERAL_ERROR("Failed to create BigImage instance.\n");
		}
	}
	if (oldWidth != pixelWidth || oldHeight != pixelHeight)
		invalidate(true, true);
	trc.bind_to_dc(dc.get_dc());
}

DeviceTRC& BaseRichTextWin::get_context()
{
	return trc;
}

void BaseRichTextWin::invalidate(bool image, bool layout)
{
	dirtyLayout = dirtyLayout || layout;
	if (dirtyLayout)
		dirtyImage = true;
	else
		dirtyImage = dirtyImage || image;
}

// When the text changed: laid out again, the scroll bar shown or hidden with
// it, its range set, the end followed.
void BaseRichTextWin::layout()
{
	if (dc.get_dc() == NULL || !dirtyLayout)
		return;

	trc.reset_to_default();
	trc.set_pos_v(0);
	trc.set_pos_h(0);
	lines.nodes.clear();
	textHeight = pixelHeight;
	layout_lines();
	if (autoScrollBar)
	{
		if (scrollV != nullptr)
		{
			if (textHeight <= pixelHeight)
				show_scroll_bar(false);
		}
		else if (textHeight > pixelHeight)
		{
			show_scroll_bar(true);
		}
	}
	if (scrollV != nullptr)
		scrollV->set_range(0.0f, static_cast<float>(textHeight > pixelHeight ? textHeight : pixelHeight));
	if (followEnd && static_cast<float>(textHeight - pixelHeight) - scrollY <= 60.0f)
		scroll_to_end();
	dirtyLayout = false;
}

// 0.4 x 0.3.
bool BaseRichTextWin::setup(Win3D* parent, MsgArg param)
{
	const bool result = WinControl::setup(parent, 0);
	left = top = right = bottom = 0.0f;
	rect.left = rect.right = rect.top = rect.bottom = pixelWidth = pixelHeight = 0;
	textOffset.zero();
	invalidate(true, true);
	width = 0.4f;
	height = 0.3f;
	update_rect();
	return result;
}

bool BaseRichTextWin::hit_test(const Vector& mouse)
{
	if (noHit)
		return false;

	const Vector p = mouse * (transform.translation.z / mouse.z);
	const float x = p.x - transform.translation.x;
	if (x < 0.0f || x > right - left)
		return false;
	const float y = transform.translation.y - p.y;
	return y >= 0.0f && y <= top - bottom;
}

// When the text or the size changed the bitmap is cleared, the text laid out
// and drawn into it, its pixels (opaque where not black) given to the image;
// the image over the window's rectangle, then the outline if it is on.
void BaseRichTextWin::draw()
{
	if (!visible)
		return;

	update_rect();
	if ((dirtyImage || dirtyLayout) && pixelWidth > 0 && pixelHeight > 0)
	{
		SelectClipRgn(dc.get_dc(), NULL);
		RECT all;
		all.top = 0;
		all.bottom = dc.get_height();
		all.left = 0;
		all.right = dc.get_width();
		HBRUSH brush = CreateSolidBrush(0x000000);
		FillRect(dc.get_dc(), &all, brush);
		if (brush)
			DeleteObject(brush);

		if (scrollV != nullptr)
		{
			scrollV->set_page(static_cast<float>(pixelHeight));
			scrollV->set_step(static_cast<float>(pixelHeight / 10));
		}
		layout();
		switch (verticalAlign)
		{
		case RICHTEXT_ALIGN_BOTTOM:
			set_origin(pixelHeight - textHeight, -scrollX);
			break;
		case RICHTEXT_ALIGN_CENTER:
			set_origin((pixelHeight - textHeight) / 2, -scrollX);
			break;
		case RICHTEXT_ALIGN_TOP:
			set_origin(0, -scrollX);
			break;
		}
		trc.reset_to_default();
		trc.set_pos_v(0);
		trc.set_pos_h(0);
		lines.execute(trc, true);

		const int rows = dc.get_height();
		const int size = rows * pitch;
		std::vector<U8> pixels(size);
		BITMAPINFO info;
		memset(&info, 0, sizeof(info));
		info.bmiHeader.biSize = sizeof(info.bmiHeader);
		info.bmiHeader.biWidth = dc.get_width();
		info.bmiHeader.biHeight = -rows;
		info.bmiHeader.biPlanes = 1;
		info.bmiHeader.biBitCount = 16;
		info.bmiHeader.biCompression = BI_RGB;
		info.bmiHeader.biSizeImage = size;
		SelectObject(dc.dc, dc.old);
		const int copied = GetDIBits(dc.dc, dc.bitmap, 0, rows, pixels.data(), &info, DIB_RGB_COLORS);
		SelectObject(dc.dc, dc.bitmap);
		if (copied)
		{
			// Every pixel that is not black opaque.
			for (int y = 0; y < rows; y++)
			{
				unsigned short* row = reinterpret_cast<unsigned short*>(pixels.data() + y * pitch);
				for (int x = 0; x < dc.get_width(); x++)
				{
					if (row[x] != 0)
						row[x] |= 0x8000;
				}
			}
		}

		if (!frozen && image != nullptr)
		{
			PixelFormatID format(16, 5, 5, 5, 1);
			if (image->UpdateTextures(pixels.data(), &format.pf, dc.get_width(), dc.get_height(), pitch) == GR_OK)
				dirtyImage = false;
			else
				GENERAL_ERROR("Failed to set BigImage from a buffer.\n");
		}
	}

	draw_model();
	if (image != nullptr)
	{
		Vector white(1.0f, 1.0f, 1.0f);
		image->SetAlpha(alpha);
		image->SetColor(&white);

		RECT dest;
		dest.top = rect.top;
		dest.left = rect.left;
		dest.bottom = rect.bottom + 1;
		dest.right = rect.right + 1;
		RECT source;
		source.top = 0;
		source.left = 0;
		source.bottom = rect.bottom - rect.top + 1;
		source.right = rect.right - rect.left + 1;
		image->RenderRects(&source, &dest);

		if (outline)
		{
			glDisable(GL_DEPTH_TEST);
			glDisable(GL_CULL_FACE);
			DALib::Pipeline->set_render_state(D3DRS_ZENABLE, FALSE);
			DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, FALSE);
			DALib::Pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_NONE);
			glWorldTransform(nullptr, transform);
			glColor4ubv(outlineColor);
			glDisable(GL_TEXTURE_2D);
			glBegin(GL_LINE_LOOP);
			glVertex3f(0.0f, 0.0f, 0.0f);
			glVertex3f(get_width(), 0.0f, 0.0f);
			glVertex3f(get_width(), -height, 0.0f);
			glVertex3f(0.0f, -height, 0.0f);
			glEnd();
			glEnable(GL_DEPTH_TEST);
			glDepthMask(TRUE);
		}
	}
	Win3D::draw();
	post_draw();
}

// A scroll bar moved (arg1 the scroll bar).
bool BaseRichTextWin::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	if (command == SCROLL_MOVED)
	{
		UIScroll* scroll = reinterpret_cast<UIScroll*>(arg1);
		if (scroll == scrollV || scroll == scrollH)
		{
			int x;
			int y;
			get_scroll(&x, &y);
			if (scroll == scrollV)
				y = static_cast<int>(scroll->get_pos());
			else
				x = static_cast<int>(scroll->get_pos());
			set_scroll(x, y);
			return true;
		}
	}
	return WinControl::handle_command(command, arg1, arg2);
}

void BaseRichTextWin::move_to(const Vector& position)
{
	WinControl::move_to(textOffset + position);
}

// The tool tip asked for while the mouse is on the text.
static void RequestToolTip(BaseRichTextWin* window)
{
	if (window->hasTip)
	{
		ToolTipInfo* info = window->get_tool_tip();
		if (info != nullptr && window->hit_test(Win3D_GetMousePosition()))
			ToolTip_Request(*info);
	}
}

void BaseRichTextWin::update()
{
	RequestToolTip(this);
	Win3D::update();
}

void BaseRichTextWin::update_disabled()
{
	RequestToolTip(this);
	Win3D::update_disabled();
}

// WIN_SET_OFFSET sets the text's offset (set_position).
int BaseRichTextWin::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message != WIN_SET_OFFSET)
		return WinControl::handle_message(message, arg1, arg2);
	set_position(*reinterpret_cast<const Vector*>(arg1));
	return 1;
}

// ---- RichTextWin -----------------------------------------------------------------

RichTextWin::RichTextWin()
{
	dirtyLayout = dirtyImage = false;
	wrap = true;
}

RichTextWin::~RichTextWin()
{
}

bool RichTextWin::layout_lines()
{
	LayoutRichText(trc, list, pixelWidth - TEXT_MARGIN * 2, lines, TEXT_MARGIN, 0, false, &textHeight, wrap);
	return true;
}

void RichTextWin::clear()
{
	if (!list.nodes.empty())
	{
		list.nodes.clear();
		invalidate(true, true);
	}
}

void RichTextWin::append(const RenderDisplayList& other)
{
	if (!other.nodes.empty())
	{
		for (const RDLNodePtr& node : other.nodes)
			list.nodes.push_back(node);
		invalidate(true, true);
	}
}

void RichTextWin::append(const RDLNode& node)
{
	list.nodes.push_back(RDLNodePtr(node));
	invalidate(true, true);
}

void RichTextWin::set_wrap(bool value)
{
	wrap = value;
}

void RichTextWin::update()
{
	list.update(static_cast<float>(Timing_GetDelta()));
	BaseRichTextWin::update();
}

bool RichTextWin::setup(Win3D* parent, MsgArg param)
{
	const bool result = BaseRichTextWin::setup(parent, param);
	list.nodes.clear();
	return result;
}

void RichTextWin::setup_text(Win3D* parent, const wchar_t* text, float width, float height)
{
	setup(parent, 0);
	this->width = width;
	this->height = height;
	list.nodes.push_back(RDLNodePtr(TextNode()));
	static_cast<TextNode*>(*list.nodes.back().node)->set_text(reinterpret_cast<const unsigned short*>(text), -1);
}

// ---- RichTextEditWin -------------------------------------------------------------

RichTextEditWin::RichTextEditWin() : ime(nullptr)
{
	cursor = selectionStart = selectionEnd = 0;
	cursorOn = true;
	blinkPeriod = CURSOR_BLINK_TIME;
	blinkTime = CURSOR_BLINK_TIME;
	unknown4A8 = 4;
	cursorColor = RGBA(255, 255, 255, 255);
	attributes = TextRenderAttributes(0, 0xFFFFFF);		// font 0, white
	cursorScale = CURSOR_SCALE;
	styleKeys = -1;
	password = false;
	useStyle = false;
	maxLength = 0;
	passCancel = true;
	replacement = L'_';
	whitelist = false;
	caseMode = RICHTEXT_CASE_NONE;
	imeEnabled = true;
	if (IMEFocus::GetSingleton() != nullptr)
		ime = new FLImeInputBox(this);
}

RichTextEditWin::~RichTextEditWin()
{
	delete ime;
}

void RichTextEditWin::set_max_length(int length)
{
	if (length >= 0)
		maxLength = length;
}

void RichTextEditWin::set_use_style(bool value)
{
	const bool changed = value != useStyle;
	useStyle = value;
	if (changed)
		rebuild();
}

void RichTextEditWin::set_password(bool value)
{
	const bool changed = value != password;
	password = value;
	if (changed)
		rebuild();
}

void RichTextEditWin::set_ime(bool value)
{
	imeEnabled = value;
	if (value)
	{
		if (ime == nullptr && IMEFocus::GetSingleton() != nullptr)
		{
			ime = new FLImeInputBox(this);
			clear_text();
		}
	}
	else if (ime != nullptr)
	{
		delete ime;
		ime = nullptr;
	}
}

void RichTextEditWin::set_pass_cancel(bool value)
{
	if (passCancel == value)
		return;

	passCancel = value;
	if (KeyMap_GetHandler() == this)
	{
		if (passCancel)
			remove(USER_CANCEL);
		else
			add(USER_CANCEL);
	}
}

void RichTextEditWin::clear_text()
{
	chars.clear();
	cursor = selectionStart = selectionEnd = 0;
	rebuild();
	if (ime != nullptr)
	{
		delete ime;
		ime = new FLImeInputBox(this);
	}
}

// A character typed or set: in the control's case, and the replacement when
// it is in the set (or, with the whitelist, not in it).
static wchar_t ConvertChar(const RichTextEditWin* edit, wchar_t ch)
{
	if (edit->caseMode == RICHTEXT_CASE_UPPER)
		ch = towupper(ch);
	else if (edit->caseMode == RICHTEXT_CASE_LOWER)
		ch = towlower(ch);

	const bool inSet = edit->charSet.find(ch) != edit->charSet.end();
	if (edit->whitelist ? !inSet : inSet)
		ch = edit->replacement;
	return ch;
}

// The position of the character at an index (the end for one past it).
static std::vector<RichTextEditChar>::iterator CharAt(std::vector<RichTextEditChar>& chars, int index)
{
	return chars.begin() + (std::min)((std::max)(index, 0), static_cast<int>(chars.size()));
}

// As shipped: a colour's four bytes are taken as the attributes' word as they
// are (red as the font byte, green, blue and alpha as the colour).
void RichTextEditWin::set_text(const wchar_t* text, const RGBA* color)
{
	chars.clear();
	RichTextEditChar c;
	if (color != nullptr)
		c.attributes = *reinterpret_cast<const TextRenderAttributes*>(color);
	else
		c.attributes = attributes;
	for (const wchar_t* p = text; *p; p++)
	{
		if (maxLength != 0 && chars.size() >= static_cast<unsigned int>(maxLength))
			break;
		c.ch = ConvertChar(this, *p);
		chars.push_back(c);
	}
	cursor = selectionStart = selectionEnd = chars.size();
	rebuild();
}

int RichTextEditWin::get_text(wchar_t* buffer, int size)
{
	const int length = chars.size();
	if (size <= 0)
		return length;

	const int count = (std::min)(length, size - 1);
	for (int i = 0; i < count; i++)
		buffer[i] = chars[i].ch;
	buffer[count] = 0;
	return count + 1;
}

void RichTextEditWin::setup_edit(Win3D* parent, float width, float height)
{
	setup(parent, 0);
	this->width = width;
	this->height = height;
}

void RichTextEditWin::update()
{
	RichTextWin::update();
	blinkTime -= static_cast<float>(Timing_GetDelta());
	if (blinkTime <= 0.0f)
	{
		cursorOn = !cursorOn;
		while (blinkTime < 0.0f)
			blinkTime += blinkPeriod;
	}
}

// The IME's input box gets the window's rectangle; while the control has the
// keys and the cursor is on, a line at the cursor's character (clipped to the
// window).
void RichTextEditWin::draw()
{
	BaseRichTextWin::draw();
	if (ime != nullptr)
	{
		RECT box = rect;
		ime->SetInputBufferSize(maxLength > 0 ? maxLength : 80);
		ime->Resize(&box);
	}

	if (!visible || KeyMap_GetHandler() != this || !cursorOn)
		return;

	glDepthMask(FALSE);
	glDisable(GL_DEPTH_TEST);
	glDisable(GL_CULL_FACE);
	glDisable(GL_BLEND);
	glPushProjection();
	glOrthoScreen();
	trc.reset_to_default();
	trc.set_pos_v(0);
	trc.set_pos_h(0);
	float x;
	float y;
	float h;
	if (lines.get_element_pos(trc, prefix.get_element_count() + cursor, x, y, h))
	{
		int scrollLeft;
		int scrollTop;
		get_scroll(&scrollLeft, &scrollTop);
		x -= scrollLeft;
		h = h * cursorScale - CURSOR_INSET * 2;
		y = y - scrollTop + CURSOR_INSET;
		if (x >= 0.0f && pixelWidth > x && y < pixelHeight && -h < y)
		{
			if (y < 0.0f)
			{
				h += y;
				y = 0.0f;
			}
			else if (y + h >= pixelHeight)
			{
				h = pixelHeight - y;
			}
			x += rect.left;
			y += rect.top;
			glColor4ubv(&cursorColor.r);
			glDisable(GL_TEXTURE_2D);
			glBegin(GL_LINES);
			glVertex3f(x, y, 0.0f);
			glVertex3f(x, y + h, 0.0f);
			glEnd();
		}
	}
	glPopProjection();
	glEnable(GL_DEPTH_TEST);
	glDepthMask(TRUE);
}

// Shown, and the keys' events go to the control (a key, a character;
// USER_CANCEL unless the control leaves it to the others); the IME's focus on
// the control's input box.
void RichTextEditWin::focus()
{
	show();
	KeyMap_PushHandler(this);
	add(USER_KEY);
	add(USER_CHAR);
	if (passCancel)
		remove(USER_CANCEL);
	else
		add(USER_CANCEL);
	if (ime != nullptr)
	{
		IMEFocus* focus = IMEFocus::GetSingleton();
		if (focus != nullptr)
			focus->SetFocus(ime, false);
	}
	on_focus();
}

void RichTextEditWin::unfocus(bool hide)
{
	on_unfocus();
	remove(USER_KEY);
	remove(USER_CHAR);
	remove(USER_CANCEL);
	KeyMap_RemoveHandler(this);
	if (hide)
		Win3D::hide();
	if (imeEnabled)
	{
		IMEFocus* focus = IMEFocus::GetSingleton();
		if (focus != nullptr)
			focus->SetFocus(nullptr, false);
	}
}

void RichTextEditWin::set_case_mode(int mode)
{
	caseMode = mode;
}

void RichTextEditWin::set_whitelist(bool value)
{
	whitelist = value;
}

void RichTextEditWin::add_invalid_chars(const wchar_t* chars, int count)
{
	if (chars != nullptr)
	{
		while (count--)
			charSet.insert(chars[count]);
	}
}

void RichTextEditWin::set_replacement(wchar_t ch)
{
	replacement = ch;
}

// A key and a character go to handle_key / handle_char; a cancel that a key
// made is sent again as an event of no key.
bool RichTextEditWin::handle(int event)
{
	switch (event)
	{
	case USER_CANCEL:
		if (KeyMap_GetState()->message != 0)
		{
			KeyMap_SendEvent(USER_CANCEL, false);
			return true;
		}
		return false;
	case USER_CHAR:
		return handle_char(KeyMap_GetState());
	case USER_KEY:
		return handle_key(KeyMap_GetState());
	default:
		return false;
	}
}

// Nothing while there is a selection. Ctrl+B / I / U and Ctrl+plus / minus
// change the attributes typed with (where the control allows it), the arrows,
// Home and End move the cursor, backspace and delete erase a character,
// escape and return tell the parent; the IME's input box gets every key.
// With an IME the cursor keys, Tab and Insert are left to it.
bool RichTextEditWin::handle_key(const KeyMapState* state)
{
	if (!active)
		return false;
	if (!state->down)
		return false;

	bool handled = false;
	if (selectionStart == selectionEnd)
	{
		const bool styleKey = !useStyle && (state->modifiers & CONTROL_HELD) != 0;
		handled = true;
		switch (state->key)
		{
		case 'B':
			if (styleKey && (styleKeys & 1))
				attributes.bold = !attributes.bold;
			else
				handled = false;
			break;
		case 'I':
			if (styleKey && (styleKeys & 2))
				attributes.italic = !attributes.italic;
			else
				handled = false;
			break;
		case 'U':
			if (styleKey && (styleKeys & 4))
				attributes.underline = !attributes.underline;
			else
				handled = false;
			break;
		case VK_ADD:
			if (styleKey && (styleKeys & 0xF8))
			{
				if (attributes.face < 31)
					attributes.face++;
			}
			else
			{
				handled = false;
			}
			break;
		case VK_SUBTRACT:
			if (styleKey && (styleKeys & 0xF8))
			{
				if (attributes.face > 0)
					attributes.face--;
			}
			else
			{
				handled = false;
			}
			break;
		case VK_LEFT:
			if (ime != nullptr)
				return false;
			set_cursor(cursor - 1);
			break;
		case VK_RIGHT:
			if (ime != nullptr)
				return false;
			set_cursor(cursor + 1);
			break;
		case VK_BACK:
			if (cursor > 0)
			{
				set_cursor(cursor - 1);
				chars.erase(CharAt(chars, cursor));
				rebuild();
			}
			break;
		case VK_TAB:
		case VK_INSERT:
			if (ime != nullptr)
				return false;
			handled = false;
			break;
		case VK_HOME:
			if (ime != nullptr)
				return false;
			set_cursor(0);
			break;
		case VK_END:
			if (ime != nullptr)
				return false;
			set_cursor(chars.size());
			break;
		case VK_DELETE:
		{
			auto it = CharAt(chars, cursor);
			if (it != chars.end())
			{
				chars.erase(it);
				set_cursor(cursor);
				rebuild();
			}
			break;
		}
		case VK_ESCAPE:
			if (ime != nullptr)
				ime->HandleKey(state->key);
			if (parent != nullptr)
				parent->handle_command(RICHTEXTEDIT_CANCEL, reinterpret_cast<MsgArg>(this), 0);
			return true;
		case VK_RETURN:
			if (ime != nullptr)
				ime->HandleKey(state->key);
			if (parent != nullptr)
				parent->handle_command(RICHTEXTEDIT_ENTER, reinterpret_cast<MsgArg>(this), 0);
			return true;
		default:
			handled = false;
			break;
		}
	}
	if (ime != nullptr)
		ime->HandleKey(state->key);
	return handled;
}

// A character typed (control characters are not): converted, put in at the
// cursor with the attributes typed with unless there is a selection or the
// text is at its length limit; the IME's input box gets it too. (As shipped
// the IME gets the character as a char: its low byte.)
bool RichTextEditWin::handle_char(const KeyMapState* state)
{
	if (!active)
		return false;

	wchar_t ch = static_cast<wchar_t>(state->wParam);
	if (iswcntrl(ch))
		return true;

	ch = ConvertChar(this, ch);
	if (selectionStart == selectionEnd && (maxLength == 0 || chars.size() < static_cast<unsigned int>(maxLength)))
	{
		RichTextEditChar c;
		c.attributes = attributes;
		c.ch = ch;
		chars.insert(CharAt(chars, cursor), c);
		set_cursor(cursor + 1);
		rebuild();
	}
	if (ime != nullptr)
		ime->HandleMultiByteChar(static_cast<char>(ch));
	return true;
}

// The mouse's events are the parent's.
bool RichTextEditWin::on_mouse_button(const WinEvent* event)
{
	if (parent != nullptr)
		return parent->on_mouse_button(event);
	return WinControl::on_mouse_button(event);
}

void RichTextEditWin::append_text(int start, int count)
{
	if (count <= 0)
		return;

	std::vector<wchar_t> buffer(count + 1, 0);
	for (int i = 0; i < count; i++)
		buffer[i] = password ? L'*' : chars[start + i].ch;
	text.nodes.push_back(RDLNodePtr(TextNode(reinterpret_cast<const unsigned short*>(buffer.data()), -1)));
}

// The window's display list is the prefix and the text. The text's list: the
// style list or the first character's attributes, then a text node for every
// run of characters with the same attributes, each run after the first
// behind its attributes.
void RichTextEditWin::rebuild()
{
	clear();
	append(RDLRefNode(prefix));
	append(RDLRefNode(text));
	text.nodes.clear();
	if (chars.empty())
		return;

	TextRenderAttributes current = chars[0].attributes;
	if (useStyle)
		text.nodes.push_back(RDLNodePtr(RDLRefNode(style)));
	else
		text.nodes.push_back(RDLNodePtr(TRANode(current, 0xFFFFFFFF, 0)));

	int start = 0;
	if (!useStyle)
	{
		for (int i = 0; i < static_cast<int>(chars.size()); i++)
		{
			if (chars[i].attributes.value != current.value)
			{
				append_text(start, i - start);
				current = chars[i].attributes;
				text.nodes.push_back(RDLNodePtr(TRANode(current, 0xFFFFFFFF, 0)));
				start = i;
			}
		}
	}
	if (start < static_cast<int>(chars.size()))
		append_text(start, chars.size() - start);
}

void RichTextEditWin::set_cursor(int position)
{
	cursor = (std::max)(0, (std::min)(position, static_cast<int>(chars.size())));
	if (chars.empty())
		return;
	if (cursor == static_cast<int>(chars.size()))
		attributes = chars.back().attributes;
	else if (cursor > 0)
		attributes = chars[cursor - 1].attributes;
	else
		attributes = chars[0].attributes;
}

// ---- The readers -------------------------------------------------------------

// The resource DLLs: the high word of a string id is an index.
static std::vector<HINSTANCE> resourceDlls;

unsigned int RichDisplay_AddResourceModule(HINSTANCE module)
{
	const unsigned int base = resourceDlls.size() << 16;
	resourceDlls.push_back(module);
	return base;
}

HINSTANCE RichDisplay_GetResourceModule(unsigned int* id)
{
	const unsigned int index = HIWORD(*id);
	if (index < resourceDlls.size())
	{
		*id &= 0xFFFF;
		return resourceDlls[index];
	}
	return NULL;
}

bool RichDisplay_FindHtml(HINSTANCE module, unsigned int id, const wchar_t** text, unsigned int* length)
{
	*text = nullptr;
	*length = 0;
	HRSRC resource = FindResourceExA(module, MAKEINTRESOURCEA(23), reinterpret_cast<LPCSTR>(static_cast<ULONG_PTR>(id)),
		0);
	if (resource == NULL)
		return false;
	const unsigned int size = SizeofResource(module, resource);
	HGLOBAL data = LoadResource(module, resource);
	if (data == NULL)
		return false;
	const wchar_t* p = static_cast<const wchar_t*>(LockResource(data));
	if (p == nullptr)
		return false;
	*length = size / 2;
	*text = p;
	return true;
}

// A string of a module's string table: its text and length.
static bool FindString(HINSTANCE module, unsigned int id, const wchar_t** text, unsigned int* length)
{
	const unsigned int block = (id >> 4) + 1;
	unsigned int entry = id & 15;
	HRSRC resource = FindResourceExA(module, MAKEINTRESOURCEA(6), MAKEINTRESOURCEA(block), 0);
	if (resource == NULL)
		return false;
	HGLOBAL data = LoadResource(module, resource);
	if (data == NULL)
		return false;
	const wchar_t* p = static_cast<const wchar_t*>(LockResource(data));
	if (p == nullptr)
		return false;
	while (entry > 0)
	{
		entry--;
		p += *p + 1;
	}
	*length = *p;
	*text = p + 1;
	return true;
}

bool RichText_ReadInfocard(unsigned int ids, RenderDisplayList& list)
{
	const unsigned int index = ids >> 16;
	const unsigned int id = ids & 0xFFFF;
	if (index >= resourceDlls.size())
		return false;
	HINSTANCE module = resourceDlls[index];
	if (module == NULL)
		return false;

	const wchar_t* text;
	unsigned int length;
	if (RichDisplay_FindHtml(module, id, &text, &length))
	{
		if (*text == 0xFEFF)
		{
			length--;
			text++;
		}
	}
	else if (!FindString(module, id, &text, &length))
	{
		return false;
	}

	XMLReader reader;
	if (!reader.read_buffer(list, reinterpret_cast<const char*>(text), length * 2))
		RichText_ReadText(text, length, list, true);
	return true;
}

// A line of the text as a node: one that points into the text, or one with a
// copy.
static void AddLine(RenderDisplayList& list, const wchar_t* start, const wchar_t* end, bool pointers)
{
	const unsigned short* text = reinterpret_cast<const unsigned short*>(start);
	const int length = static_cast<int>(end - start);
	if (pointers)
		list.nodes.push_back(RDLNodePtr(TextPtrNode(text, length)));
	else
		list.nodes.push_back(RDLNodePtr(TextNode(text, length)));
}

// Line ends: CR, LF, a pair of them, or a vertical tab; an empty line that
// ends with LF or a vertical tab becomes a blank.
// (The shipped function has no return statement and gives what its last call
// left in AL; it returns true here.)
bool RichText_ReadText(const wchar_t* text, unsigned int length, RenderDisplayList& list, bool pointers)
{
	const wchar_t* start = text;
	const wchar_t* p = text;
	const wchar_t* end = text + length;
	while (p < end)
	{
		const wchar_t c = *p;
		if (c != L'\r' && c != L'\n' && c != L'\v')
		{
			p++;
			continue;
		}

		if (start != p)
			AddLine(list, start, p, pointers);
		else if (c != L'\r')
			list.nodes.push_back(RDLNodePtr(TextNode(reinterpret_cast<const unsigned short*>(L" "), -1)));
		list.nodes.push_back(RDLNodePtr(ParagraphNode()));
		p++;
		if (c == L'\r' && p < end && *p == L'\n')
			p++;
		else if (c == L'\n' && p < end && *p == L'\r')
			p++;
		start = p;
	}
	if (start < p)
		AddLine(list, start, p, pointers);
	return true;
}

bool RichText_Read(const wchar_t* text, unsigned int length, RenderDisplayList& list, bool pointers)
{
	XMLReader reader;
	if (reader.read_buffer(list, reinterpret_cast<const char*>(text), length * 2))
		return true;
	return RichText_ReadText(text, length, list, pointers);
}

// The 16-bit id of a style's name (a CRC of its characters).
static unsigned short StyleId(const char* name)
{
	unsigned short crc = 0xFFFF;
	for (; *name; name++)
	{
		crc = static_cast<unsigned char>(crc >> 8) | (crc << 8);
		crc ^= static_cast<unsigned char>(*name);
		crc ^= static_cast<unsigned char>(crc & 0xFF) >> 4;
		crc ^= (crc << 8) << 4;
		crc ^= ((crc & 0xFF) << 4) << 1;
	}
	return crc;
}

// A [TrueType] section's "font = index, face name, height" lines set the
// standard fonts (0 - 31); a [Style] section makes a style of its name: the
// attributes it gives (font, bold, italic, underline, color) and its
// justification.
void RichDisplay_LoadFonts(const char* name, IFileSystem* fileSystem)
{
	char path[MAX_PATH];
	GetFileSysPath(path, name, fileSystem);
	INI_Reader reader;
	if (!reader.open(path, false))
		return;

	while (reader.read_header())
	{
		if (reader.is_header("TrueType"))
		{
			TString<128> face;
			while (reader.read_value())
			{
				if (reader.is_value("font"))
				{
					const unsigned int index = reader.get_value_int(0);
					face = reader.get_indexed_value(1);
					TextRenderContext::FontDesc desc;
					desc.name = face;
					desc.height = reader.get_value_int(2);
					desc.bold = false;
					desc.italic = false;
					desc.underline = false;
					if (index < 32)
						SetStandardFont(index, desc);
				}
			}
		}
		else if (reader.is_header("Style"))
		{
			TextRenderAttributes attributes(0, 0xFFFFFF);
			unsigned int mask = 0;
			RenderDisplayList list;
			// (Shipped: left unset for a section without a name.)
			unsigned short id = 0;
			while (reader.read_value())
			{
				if (reader.is_value("name"))
				{
					id = StyleId(reader.get_value_ptr());
				}
				else if (reader.is_value("font"))
				{
					attributes.face = reader.get_value_int(0);
					mask |= 0xF8;
				}
				else if (reader.is_value("bold"))
				{
					attributes.set_bold(reader.get_bool(0));
					mask |= 1;
				}
				else if (reader.is_value("italic"))
				{
					attributes.set_italic(reader.get_bool(0));
					mask |= 2;
				}
				else if (reader.is_value("underline"))
				{
					attributes.set_underline(reader.get_bool(0));
					mask |= 4;
				}
				else if (reader.is_value("color"))
				{
					attributes.r = reader.get_value_int(0);
					attributes.g = reader.get_value_int(1);
					attributes.b = reader.get_value_int(2);
					mask |= 0xFFFFFF00;
				}
				else if (reader.is_value("justify"))
				{
					const char* value = reader.get_value_ptr();
					if (_stricmp(value, "left") == 0)
						list.nodes.push_back(RDLNodePtr(JustifyNode(JUSTIFY_LEFT)));
					else if (_stricmp(value, "center") == 0)
						list.nodes.push_back(RDLNodePtr(JustifyNode(JUSTIFY_CENTER)));
					else if (_stricmp(value, "right") == 0)
						list.nodes.push_back(RDLNodePtr(JustifyNode(JUSTIFY_RIGHT)));
				}
			}
			list.nodes.push_back(RDLNodePtr(TRANode(attributes, mask, 0)));
			StyleCollection::set_style(id, list);
		}
	}
}

void RichText_RemoveLastParagraph(RenderDisplayList& list)
{
	if (list.nodes.empty())
	{
		return;
	}

	auto it = list.nodes.end();
	do
	{
		--it;
		if (it != list.nodes.end() && static_cast<ParagraphNode*>(*it->node) != nullptr)
		{
			list.nodes.erase(it);
			break;
		}
	} while (it != list.nodes.begin());
}
