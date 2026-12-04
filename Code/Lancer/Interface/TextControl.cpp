#include <string.h>
#include <wchar.h>

#include <bit>

#include <windows.h>

#include <Common/INI_Reader.h>

#include "Config.h"
#include "cmn/EngineCamera.h"
#include "cmn/Font.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "cmn/Timing.h"
#include "cmn/WString.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/MouseRay.h"
#include "Interface/TextControl.h"
#include "Interface/WinFactory.h"
#include "nn/ToolTip.h"

/*
 * Interface/TextControl.cpp
 *
 * The interface's text control: a text laid out to a width at the window's
 * position plus its offset, drawn in its colour (yellow when selected, grey
 * when the window is disabled, blinking under the mouse when it takes
 * clicks), optionally typed out a character at a time with the typing sound;
 * and its editable form EditControl (a blinking cursor at the end, the keys
 * appended).
 */

int textTypingCount = 0;

namespace
{
	// The longest text typed out.
	const int MAX_TYPED_CHARS = 1023;

	// The text control that takes the keys: a cursor ('|') blinks at the end
	// of the text, the characters typed are appended, backspace removes the
	// last one, return tells the parent's control.
	struct EditControl : public TextControl
	{
		void update() override;
		bool on_key(int key, const WinKey& state) override;
		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

		// The cursor taken off the text's end.
		void hide_cursor();

		// The parent's control told that the text changed (arg1: the text or
		// nullptr, arg2: return was pressed).
		void tell_parent(const wchar_t* text, unsigned int enter)
		{
			if (parent == nullptr)
				return;
			WinControl* control = parent->as_control();
			if (control != nullptr)
				control->handle_message(EDIT_CHANGED, reinterpret_cast<MsgArg>(text), enter);
		}

		// The text with one character appended.
		void append_char(wchar_t c)
		{
			WString text;
			text = get_text();
			unsigned int length = text.length();
			text.reserve(length + 2);
			text.str[length] = c;
			text.str[length + 1] = 0;
			set_text(text.str);
		}

		float cursorTime = 0.0f;		// the time since the cursor was shown or hidden
		bool cursorShown = false;		// the text ends with the cursor
		int maxLength = -1;				// the longest text (-1: any)
		bool editing = true;			// the keys are taken
		bool digitsOnly = false;
	};

	WINFACTORY<TextControl> textFactory("TextControl");
	WINFACTORY<EditControl> editFactory("EditControl");
}

TextControl::TextControl()
{
	width = 0.0f;
	height = 0.0f;
	highlight = false;
	justification = 0;
	color = colorLightBlue;
	color.a = 255;
	lineCount = 0;
	cutLeft = 0.0f;
	cutRight = 0.0f;
	toolTipIds = 0;
	clickable = false;
	customColor = false;
	typing = false;
	typedChars = 1;
	typeTime = 0.0f;
	typeInterval = 0.05f;
	topLeft = false;
	blinking = false;
	blinkState = false;
	blinkTime = 0.0f;
	mouseBlink = true;
	typingSound = false;
	if (textTypingCount < 0)
		textTypingCount = 0;
	block = new TextBlock;
	cachedValid = false;
	keepPlace = false;
	captured = false;
}

TextControl::~TextControl()
{
	stop_typing();
	block->clear();
	delete block;
	block = nullptr;
	if (captured)
		Win3D_ReleaseCapture(this);
}

void TextControl::stop_typing()
{
	if (typingSound)
	{
		typingSound = false;
		if (--textTypingCount <= 0)
			InterfaceSound_Stop(INTERFACE_SOUND_TYPING);
		set_text(fullText.str);
	}
}

// The keys of the window's section (param: the INI_Reader at the section's
// values, or 0). As shipped, the hardpoint is looked up but neither kept nor
// marked found; "font_scale" is known and not used.
bool TextControl::setup(Win3D* parent, MsgArg param)
{
	INI_Reader* ini = reinterpret_cast<INI_Reader*>(param);

	Win3D::setup(parent, param);

	if (ini != nullptr)
	{
		while (ini->read_value())
		{
			if (ini->is_value("font"))
			{
				set_font(ini->get_value_string());
			}
			else if (ini->is_value("offset"))
			{
				offset = ini->get_vector();
			}
			else if (ini->is_value("hardpoint"))
			{
				get_parent_hardpoint(ini->get_value_string(), hardpointTransform);
			}
			else if (ini->is_value("width"))
			{
				width = static_cast<float>(ini->value_num(0));
			}
			else if (ini->is_value("height"))
			{
				height = static_cast<float>(ini->value_num(0));
			}
			else if (ini->is_value("stringID"))
			{
				set_text_ids(static_cast<unsigned int>(ini->value_num(0)));
			}
			else if (ini->is_value("justification"))
			{
				justification = static_cast<int>(ini->value_num(0));
			}
			else if (ini->is_value("tooltip"))
			{
				toolTipIds = static_cast<int>(ini->value_num(0));
			}
		}
	}

	if (this->parent != nullptr)
		this->parent->move_to(this->parent->transform.translation);
	return true;
}

// As shipped, the hardpoint is looked up but not marked found.
void TextControl::init(const char* font, const Vector& position, const char* hardpoint, float width, float height,
	float unused, unsigned int ids, int justification, int toolTip, bool topLeft)
{
	this->topLeft = topLeft;
	if (font != nullptr)
		set_font(font);
	offset = position;

	if (hardpoint != nullptr)
	{
		strcpy(this->hardpoint, hardpoint);
		get_parent_hardpoint(hardpoint, hardpointTransform);
	}

	this->width = width;
	this->height = height;
	set_text_ids(ids);
	this->justification = justification;
	toolTipIds = toolTip;
}

// Only with a tool tip or when it takes clicks: the tool tip requested at
// the box, the parent's control told.
bool TextControl::hit_test(const Vector& mouse)
{
	if (toolTipIds == 0 && !clickable)
		return false;

	WinSize half;
	get_half_size(half);
	Vector center = get_position();
	center.x += half.x;
	center.y -= half.y;
	if (!half.hit(Transform(center), mouse))
		return false;

	if (toolTipIds != 0)
	{
		ToolTipInfo tip;
		tip.ids = tip.id = toolTipIds;
		tip.pos = center;
		tip.offset = half;
		tip.hasPos = true;
		ToolTip_Request(tip);
	}

	notify_parent(TEXT_MOUSE_OVER, 0);
	return true;
}

const wchar_t* TextControl::get_text()
{
	return block->text.str;
}

void TextControl::set_text(const wchar_t* text)
{
	block->set_size(width, get_position().z);
	block->set_text(text);
}

void TextControl::set_text_ascii(const char* text)
{
	block->set_size(width, get_position().z);
	block->set_number(text);
}

TextBlock* TextControl::get_block()
{
	return block;
}

void TextControl::set_block(TextBlock* block)
{
	this->block = block;
}

void TextControl::set_text_ids(unsigned int ids)
{
	if (ids != 0)
	{
		WString text;
		AssignResource(text, ids);
		set_text(text.str);
	}
	else
	{
		set_text(L"");
	}
}

void TextControl::set_font(IFont* font)
{
	block->set_font(font);
}

void TextControl::set_font(const char* nickname)
{
	IFont* font = Font::FindFont(nickname);
	if (font != nullptr)
		block->set_font(font);
}

// The kept place is made again when the screen's width changed; it is the
// place of the text centred in the box.
void TextControl::place_box(TextBox& box, const Vector& pos, const ScreenPoint& extent)
{
	if (keepPlace)
	{
		if (cachedWidth != screenWidth)
			cachedValid = false;
		if (!cachedValid)
		{
			cachedValid = true;
			cachedPos = Font::ToScreen(pos);
			cachedPos.x += (extent.x - block->get_size().width) * 0.5f;
			cachedWidth = screenWidth;
		}
		box.x = cachedPos.x;
		box.y = cachedPos.y;
		box.halign = TextBox::ALIGN_NEAR;
	}
	else
	{
		box.halign = justification;
		ScreenPoint at = Font::ToScreen(pos);
		box.x = at.x;
		box.y = at.y;
	}
}

// Only while the interface's texts are drawn (debug options). The children
// first; the text typed so far; the colour: its own (WIN_SET_COLOR), yellow
// when selected, grey when disabled, else its colour - blinking while the
// mouse is on it if it takes clicks.
void TextControl::draw()
{
	if (!GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_NEURONET) ||
		!GetConfigOption(CONFIG_DRAW_TEXT_CONTROLS))
	{
		return;
	}
	Win3D::draw();

	if (typing)
	{
		if (fullText.empty())
			fullText = get_text();
		if (!fullText.empty())
		{
			wchar_t buffer[MAX_TYPED_CHARS + 1];
			if (typedChars > MAX_TYPED_CHARS)
			{
				typedChars = MAX_TYPED_CHARS;
				typing = false;
				stop_typing();
			}
			wcsncpy(buffer, fullText, typedChars);
			buffer[typedChars] = 0;
			set_text(buffer);
		}
	}

	Vector pos = get_position();
	block->set_size(width, pos.z);
	if (block->get_line_count() == 0)
		return;
	if (block->font == nullptr)
		set_font(Font::FindFont("Normal"));

	if (block->font != nullptr)
	{
		if (-pos.z < 0.001f)
			return;

		if (customColor)
		{
			Font::SetColor(customRGBA);
		}
		else if (highlight)
		{
			Font::SetColor(colorYellow);
		}
		else if (!active)
		{
			Font::SetColor(RGBA(128, 128, 128, 255));
		}
		else
		{
			Font::SetColor(color);
			if (clickable)
			{
				Vector ray;
				MouseDirection(ray);
				if (hit_test(ray) && mouseBlink)
					Font::SetColor(BlinkColor());
			}
		}

		lineCount = block->get_line_count();

		ScreenPoint extent = Font::SizeToScreen(width, height, pos.z);
		TextBox box;
		box.w = extent.x;
		box.h = extent.y;
		box.valign = TextBox::ALIGN_NEAR;
		place_box(box, pos, extent);
		box.draw(block, cutLeft, cutRight);
	}
	glDisable(GL_DEPTH_TEST);
}

void TextControl::keep_place(bool keep, bool reset)
{
	keepPlace = keep;
	if (reset)
		cachedValid = false;
}

// When it takes clicks: a double click and the release after a press are
// told the parent's control; a press takes the mouse capture.
bool TextControl::on_mouse_button(const WinEvent* event)
{
	if (!clickable)
		return false;

	bool left = event->key == KEY_BUTTON0;
	if (left && event->type == WINEVENT_DOUBLE_CLICKED)
		notify_parent(WIN_DOUBLE_CLICKED, 0);

	if (captured)
	{
		captured = false;
		Win3D_ReleaseCapture(this);
		if (left && event->type == WINEVENT_RELEASED)
		{
			notify_parent(WIN_CLICKED, 0);
			return true;
		}
	}

	if (left && event->type != WINEVENT_RELEASED)
	{
		captured = true;
		Win3D_SetCapture(this);
		return true;
	}
	return false;
}

// The position plus the parent's hardpoint's when attached; unless topLeft,
// the position is the box's centre.
void TextControl::move_to(const Vector& position)
{
	this->position = position;
	hardpointFound = true;
	Vector at = get_hardpoint_position();
	if (!topLeft)
	{
		at.x -= width * 0.5f;
		at.y += height * 0.5f;
	}
	WinControl::move_to(attached ? at + position : position);
	if (width > 0.0f)
		block->set_size(width, get_position().z);
}

// On the parent's hardpoint.
void TextControl::turn_to(const Matrix& orientation)
{
	hardpointFound = true;
	static_cast<Matrix&>(transform) = orientation * get_hardpoint_orientation();
}

void TextControl::update_disabled()
{
	WinControl::update_disabled();
	stop_typing();
}

// The next characters typed (while the window is shown and the game runs),
// the blink colours.
void TextControl::update()
{
	WinControl::update();

	if (typing && !block->lines.empty() && visible && !Timing_IsGameSuspended())
	{
		if (fullText.empty())
			fullText = get_text();
		if (!fullText.empty())
		{
			if (typeTime == 0.0f)
			{
				InterfaceSound_PlayLooped(INTERFACE_SOUND_TYPING);
				if (!typingSound)
				{
					typingSound = true;
					textTypingCount++;
				}
			}
			typeTime = static_cast<float>(typeTime + Timing_GetDelta());
			int length = static_cast<int>(fullText.length());
			while (typeTime > typeInterval)
			{
				typeTime -= typeInterval;
				typedChars++;
				if (typedChars >= length)
				{
					typing = false;
					stop_typing();
				}
			}
		}
	}
	else if (typingSound && (!visible || block->lines.empty()))
	{
		stop_typing();
	}

	if (blinking)
	{
		blinkTime = static_cast<float>(blinkTime + Timing_GetDelta());
		while (blinkTime > 1.0f)
		{
			blinkTime -= 1.0f;
			blinkState = !blinkState;
		}
		customRGBA = blinkState ? blinkColor1 : blinkColor2;
	}
}

// The float messages carry the floats' bits. As shipped, WIN_SET_OFFSET
// moves the control to the offset itself (plus the hardpoint's place) when
// it has a model.
int TextControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_SET_BLINK:
		blinking = arg1 != 0;
		if (blinking)
			customColor = true;
		return 0;

	case TEXT_TYPE:
		stop_typing();
		typing = false;
		typedChars = 1;
		typeTime = 0.0f;
		fullText.clear();
		if (arg1 == 1)
		{
			typing = true;
			typeInterval = arg2 * 0.001f;
		}
		return 0;

	case WIN_SET_COLOR:
		customRGBA = *reinterpret_cast<const RGBA*>(arg1);
		customColor = arg2 == 1;
		return 0;

	case WIN_SET_OFFSET:
		offset = *reinterpret_cast<const Vector*>(arg1);
		if (object.instance != -1)
		{
			Vector at = get_hardpoint_position();
			if (!topLeft)
			{
				at.x -= width * 0.5f;
				at.y += height * 0.5f;
			}
			WinControl::move_to(attached ? at + offset : offset);
		}
		return 0;

	case TEXT_SET_CLICKABLE:
		clickable = arg1 != 0;
		return 0;

	case TEXT_SET_IDS:
		set_text_ids(static_cast<unsigned int>(arg1));
		fullText.clear();
		return 0;

	case TEXT_SET_TEXT:
		set_text(reinterpret_cast<const wchar_t*>(arg1));
		fullText.clear();
		return 0;

	case TEXT_GET_LENGTH:
		return static_cast<int>(block->text.length());

	case WIN_SET_SELECTED:
		highlight = arg1 != 0;
		return 0;

	case TEXT_GET_LINES:
		return lineCount;

	case TEXT_SET_CUT:
		cutLeft = std::bit_cast<float>(static_cast<unsigned int>(arg1));
		cutRight = std::bit_cast<float>(static_cast<unsigned int>(arg2));
		return 0;
	}
	return WinControl::handle_message(message, arg1, arg2);
}

void TextControl::set_width(float width)
{
	this->width = width;
	block->set_size(width, get_position().z);
}

void TextControl::set_max_lines(unsigned int count)
{
	block->max_lines = count;
}

// A key while the window is active and editing. The keys' characters (in
// the keyboard's layout and shift state) are taken on the key's release (the
// press is swallowed); the number pad's digits count as digits.
bool EditControl::on_key(int key, const WinKey& state)
{
	if (!active || !editing)
		return false;

	if (key == VK_RETURN)
	{
		if (state.up)
		{
			if (parent != nullptr)
			{
				hide_cursor();
				cursorTime = 0.0f;
				tell_parent(block->text.str, 1);
			}
			return true;
		}
	}
	else if (key == VK_BACK)
	{
		if (state.down)
			return true;
		hide_cursor();
		cursorTime = 0.0f;

		WString text;
		text = get_text();
		int length = static_cast<int>(text.length());
		if (length > 0)
		{
			text.str[length - 1] = 0;
			set_text(text.str);
		}
		tell_parent(length - 1 > 0 ? block->text.str : nullptr, 0);
		return true;
	}

	// The key's character (0: none). The key messages that reach the
	// controls are not translated, so the character is looked up here.
	wchar_t c = 0;
	if (key >= VK_NUMPAD0 && key <= VK_NUMPAD9)
	{
		c = static_cast<wchar_t>(L'0' + (key - VK_NUMPAD0));
	}
	else
	{
		BYTE keys[256];
		wchar_t chars[2];
		if (GetKeyboardState(keys) &&
			ToUnicode(key, MapVirtualKeyW(key, MAPVK_VK_TO_VSC), keys, chars, 2, 4) == 1 && chars[0] >= L' ')
			c = chars[0];
	}

	if (digitsOnly && (c < L'0' || c > L'9'))
		return false;
	if (state.down)
		return true;
	if (maxLength > 0)
	{
		WString text(get_text());
		if (static_cast<int>(wcslen(text.str)) + 1 > maxLength)
			return true;
	}

	if (c != 0)
	{
		hide_cursor();
		cursorTime = 0.0f;
		append_char(c);
		tell_parent(block->text.str, 0);
	}
	return true;
}

void EditControl::hide_cursor()
{
	if (!cursorShown)
		return;

	WString text;
	text = get_text();
	unsigned int length = text.length();
	if (length > 0)
	{
		text.str[length - 1] = 0;
		set_text(text.str);
	}
	cursorShown = false;
}

// While editing: the cursor shown and hidden in turn, half a second each,
// then the text's update.
void EditControl::update()
{
	if (!editing)
		return;

	cursorTime = static_cast<float>(cursorTime + Timing_GetDelta());
	while (cursorTime >= 0.5f)
	{
		cursorTime -= 0.5f;
		if (!cursorShown)
		{
			append_char(L'|');
			cursorShown = true;
		}
		else
		{
			hide_cursor();
		}
	}
	TextControl::update();
}

int EditControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case EDIT_SET_DIGITS:
		digitsOnly = (arg1 & 1) != 0;
		return 1;

	case EDIT_SET_ACTIVE:
		if (arg1 == 0)
		{
			editing = false;
			hide_cursor();
		}
		else
		{
			editing = true;
			if (arg2 > 0)
				maxLength = static_cast<int>(arg2);
		}
		return 1;

	case TEXT_SET_TEXT:
		cursorShown = false;
		break;
	}
	return TextControl::handle_message(message, arg1, arg2);
}
