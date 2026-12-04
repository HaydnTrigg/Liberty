#include <math.h>

#include "Config.h"
#include "cmn/Font.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/Timing.h"
#include "Interface/Colors.h"
#include "Interface/KeyMap.h"
#include "Interface/WinListBox.h"

/*
 * Interface/WinListBox.cpp
 *
 * Two windows of text: TextWin, a text drawn in a box (the base of the
 * rollover, the tool tip and the text buttons), and ListBox, a list of up to
 * 256 lines (UIListBox's base; the load / save dialog holds two), drawn with
 * an optional frame and grid.
 */

namespace
{
	// The text's size of both windows (in units at the window's distance).
	const float DEFAULT_TEXT_SIZE = 0.002f;

	// The list's frame: dark at the top and left, light at the right and
	// bottom (and the grid).
	constexpr RGBA listDark(55, 73, 90, 255);
	constexpr RGBA listLight(155, 205, 255, 255);
}

TextWin::~TextWin()
{
	text.clear();
	Win3D::on_close();
}

void TextWin::on_close()
{
	text.clear();
	Win3D::on_close();
}

void TextWin::init()
{
	unknownE0 = false;
	unknownE3 = false;
	background = false;
	unknownE2 = true;
	enabled = true;
	halign = 0;
	size = DEFAULT_TEXT_SIZE;
	color = colorLightBlue;
	blinkColor = colorYellow;
	disabledColor = colorGrey;
}

void TextWin::set_text(const wchar_t* str)
{
	text.set_text(str);
}

void TextWin::set_font(const char* nickname, float size)
{
	text.set_font(Font::FindFont(nickname));
	this->size = size;
}

// Only while the interface is drawn (debug option); blinking while the
// mouse is over it, grey while disabled.
void TextWin::draw()
{
	if (!GetConfigOption(CONFIG_INTERFACE) || !visible)
		return;

	bottom = -height;
	left = 0.0f;
	right = width;
	top = 0.0f;

	bool mouseOver = Win3D_GetMouseOver() == this;
	RGBA blink = BlinkColor(blinkColor);
	if (enabled)
		Font::SetColor(mouseOver ? blink : color);
	else
		Font::SetColor(disabledColor);

	const Vector& position = transform.translation;
	ScreenPoint extent = Font::SizeToScreen(width, height, position.z);
	ScreenPoint pos = Font::ToScreen(position);
	TextBox box;
	box.x = pos.x;
	box.y = pos.y;
	box.w = extent.x;
	box.h = extent.y;
	box.halign = halign;
	box.valign = 0;
	box.draw(&text, 0.0f, 0.0f);
}

bool ListBox::set_text(int index, const wchar_t* str)
{
	if (index >= count || index >= MAX_ITEMS)
		return false;

	if (items[index].str == nullptr)
		items[index].str = Font::CreateString();
	if (items[index].str != nullptr)
	{
		items[index].str->set_font(font);
		items[index].str->set_text(str);
	}
	return true;
}

intptr_t ListBox::get_value(int index)
{
	if (index != -1 && index < count && index < MAX_ITEMS)
		return values[index];
	return 0;
}

int ListBox::add(const wchar_t* str, intptr_t value)
{
	if (count >= MAX_ITEMS)
		return -1;

	int index = count++;
	set_text(index, str);
	set_value(index, value);
	return index;
}

ListBox::~ListBox()
{
}

// An empty list.
bool ListBox::setup(Win3D* parent, MsgArg param)
{
	reset();
	return Win3D::setup(parent, param);
}

ListBox::ListBox()
{
	reset();
	font = Font::FindFont("ListText");
	textSize = DEFAULT_TEXT_SIZE;
}

// The children, the clocks, the line under the mouse.
void ListBox::update()
{
	Win3D::update();

	clocks.advance(static_cast<float>(Timing_GetDelta()));

	Vector origin = transform.get_position();
	ScreenPoint pos = Font::ToScreen(origin);
	ScreenPoint extent = Font::SizeToScreen(width, height, origin.z);
	mouseOver = -1;
	if (MousePosition.x >= pos.x && MousePosition.x <= pos.x + extent.x &&
		MousePosition.y >= pos.y && MousePosition.y <= pos.y + extent.y)
	{
		int lineHeight = font->get_height();
		int line = static_cast<int>((MousePosition.y - pos.y) / lineHeight);
		if (line >= 0 && line < count)
			mouseOver = top + line;
	}
}

// The lines shown (cut at the width), the frame, the grid, the children.
void ListBox::draw()
{
	glDisable(GL_DEPTH_TEST);
	glDisable(GL_TEXTURE_2D);

	Vector origin = transform.get_position();
	ScreenPoint pos = Font::ToScreen(origin);
	ScreenPoint cur = pos;
	ScreenPoint extent = Font::SizeToScreen(width, height, origin.z);
	int maxWidth = static_cast<int>(floor(extent.x));

	int last = top + lines;
	if (last > count)
		last = count;
	for (int i = top; i < last; i++)
	{
		if (selected == i)
			Font::SetColor(colorYellow);
		else if (blinkLine == i)
			Font::SetColor(BlinkColor());
		else
			Font::SetColor(colorLightBlueAlpha);

		if (items[i].str != nullptr)
		{
			const wchar_t* str = items[i].str->get_text();
			if (str != nullptr)
			{
				TextSize size = font->get_size(str, -1);
				int cut = 0;
				if (static_cast<int>(size.width) > maxWidth)
					cut = size.width - maxWidth;
				items[i].str->draw(&cur.x, 0.0f, static_cast<float>(cut));
			}
		}
		cur.y += static_cast<unsigned int>(font->get_height());
	}

	glMatrixMode(GL_PROJECTION);
	glPushProjection();
	glOrthoScreen();

	float x0 = pos.x;
	float y0 = pos.y;
	float x1 = pos.x + extent.x;
	float y1 = pos.y + extent.y;
	if (frame)
	{
		glBegin(GL_LINES);
		glColor3ubv(&listDark.r);
		glVertex3f(x0, y0, 0.0f);
		glVertex3f(x1, y0, 0.0f);
		glVertex3f(x0, y0, 0.0f);
		glVertex3f(x0, y1, 0.0f);
		glColor3ubv(&listLight.r);
		glVertex3f(x1, y0, 0.0f);
		glVertex3f(x1, y1, 0.0f);
		glVertex3f(x0, y1, 0.0f);
		glVertex3f(x1, y1, 0.0f);
		glEnd();
	}
	if (grid)
	{
		int step = font->get_height();
		glColor3ubv(&listLight.r);
		glBegin(GL_LINES);
		for (int i = 0; i <= lines; i++)
		{
			float y = y0 + i * step;
			glVertex3f(x0, y, 0.0f);
			glVertex3f(x1, y, 0.0f);
		}
		glEnd();
	}
	glMatrixMode(GL_PROJECTION);
	glPopProjection();

	Win3D::draw();
}

bool ListBox::hit_test(const Vector& mouse)
{
	Vector p = mouse * (transform.translation.z / mouse.z);
	float dx = p.x - transform.translation.x;
	if (dx >= 0.0f && dx <= width)
	{
		float dy = transform.translation.y - p.y;
		if (dy >= 0.0f && dy <= height)
			return true;
	}
	return false;
}

// A left click or double click selects the line under the mouse; the parent
// is told (the line's text and index).
bool ListBox::on_mouse_button(const WinEvent* event)
{
	if (!selectable || event->type == WINEVENT_RELEASED || event->key != KEY_BUTTON0)
		return false;

	selected = mouseOver;
	if (selected >= count)
		selected = -1;
	if (parent == nullptr)
		return false;

	MsgArg str =reinterpret_cast<MsgArg>(get_text(selected));
	if (event->type == WINEVENT_PRESSED)
	{
		parent->handle_command(LISTBOX_CLICKED, str, selected);
		return true;
	}
	if (event->type == WINEVENT_DOUBLE_CLICKED)
	{
		parent->handle_command(LISTBOX_DOUBLECLICKED, str, selected);
		return true;
	}
	return false;
}

StringRef::~StringRef()
{
	if (str != nullptr)
	{
		str->Release();
		str = nullptr;
	}
}
