#include <Core/Immortal.h>
#include <string.h>

#include <algorithm>

#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>

#include "Config.h"
#include "cmn/OpenGL.h"
#include "cmn/ShapeDB.h"
#include "cmn/Timing.h"
#include "Interface/Colors.h"
#include "Interface/KeyMap.h"
#include "Interface/UIScroll.h"
#include "Interface/WinFactory.h"

/*
 * Interface/UIScroll.cpp
 *
 * The interface's scroll bar: two arrows, a track and a thumb drawn with
 * three shapes of Interface\UI\UITextures.ini in the window's own plane - x
 * from the upper left corner to the right, y upwards -, upright or
 * horizontal. The mouse is brought into that plane with the inverse of the
 * window's transform. UICycle is the same bar with the arrows only.
 */

static WINFACTORY<UIScroll> scrollFactory("UIScroll");
static WINFACTORY<UICycle> cycleFactory("UICycle");

namespace
{
	// How long an arrow has to be held before it moves the bar again, and
	// how often it moves it then.
	const float REPEAT_DELAY = 0.3f;
	const float REPEAT_INTERVAL = 0.1f;

	// The inset of the thumb's ends.
	const float THUMB_END = 0.002f;

	// The scroll bars' shapes, loaded by the first scroll bar made.
	struct ScrollShapes : public ShapeMap
	{
		void init()
		{
			if (loaded)
				return;
			loaded = true;
			load("Interface\\UI\\UITextures.ini", DALib::Data);
			arrow = find_shape("HUD_sliderarrow");
			ends = find_shape("HUD_slidertextopbottom");
			middle = find_shape("HUD_slidertexmid");
		}

		bool loaded = false;
		Shape* arrow = nullptr;
		Shape* ends = nullptr;		// the thumb's ends
		Shape* middle = nullptr;	// the thumb's middle
	};

	// Made on first use (the shape map has a destructor).
	ScrollShapes& Shapes()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<ScrollShapes> shapesStorage;
		static ScrollShapes& shapes = shapesStorage;
		return shapes;
	}

	// A press or a double click of a mouse button.
	bool IsClick(const WinEvent* event)
	{
		return event->type == WINEVENT_PRESSED || event->type == WINEVENT_DOUBLE_CLICKED;
	}

	// The fill colour of a part: blinking while the mouse is on it.
	void SetFillColor(const BYTE* fill, const BYTE* hotFill, bool hot)
	{
		if (hot)
		{
			RGBA blink = BlinkColor(RGBA(hotFill[0], hotFill[1], hotFill[2], hotFill[3]));
			glColor4ubv(&blink.r);
		}
		else
		{
			glColor4ubv(fill);
		}
	}
}

void UIScroll_FreeShapes()
{
	ScrollShapes& shapes = Shapes();
	if (shapes.loaded)
		shapes.unload();
}

UIScroll::UIScroll()
{
	enabled = true;
	useColor = false;
	color = colorGrey;
	page = 0.0f;
	width = height = 0.0f;
	minimum = maximum = scrollPosition = step = 0.0f;
	arrow = 0.0f;
	discrete = false;
	dragging = false;
	dragOffset = 0.0f;
	origin.zero();
	savedPage = page;
	horizontal = false;
	repeat = -1;
	repeatDelay = 0.0f;

	Shapes().init();

	set_colors(colorLightBlue, colorLightBlue);
	set_hot_colors(colorLightBlue, colorLightBlue);

	parts.reserve(5);
	parts.push_back(&up);
	parts.push_back(&down);
	parts.push_back(&thumb);
}

UIScroll::~UIScroll()
{
}

// An arrow at each end (a square of the bar's breadth), the thumb on the
// track between them, a gap of `arrow` at each of the track's ends. A
// discrete bar's thumb is two breadths long and its last position is the
// range's end less one.
void UIScroll::layout()
{
	float breadth = horizontal ? height : width;
	float extent = horizontal ? width : height;

	float start = breadth + arrow;
	float end = extent - breadth - arrow;
	float length;
	if (discrete)
	{
		maximum -= 1.0f;
		length = extent - breadth * 4.0f - arrow * 2.0f;
	}
	else
	{
		length = extent - breadth * 2.0f - arrow * 2.0f;
	}

	float pos;
	float size;
	if (maximum != minimum)
	{
		pos = (scrollPosition - minimum) * length / (maximum - minimum);
		size = length * page / (maximum - minimum);
		if (size < 0.01f)
			size = 0.01f;
		if (discrete)
			size = 0.0f;
		if (size + pos > length)
			pos = length - size;
	}
	else
	{
		pos = 0.0f;
		size = length;
	}

	float thumbEnd = discrete ? breadth * 2.0f + pos + start : size + pos + start;
	if (horizontal)
	{
		thumb.set(pos + start, 0.0f, thumbEnd, -height);
		up.set(0.0f, 0.0f, height, -height);
		down.set(width - height, 0.0f, width, -height);
		before.set(start, 0.0f, thumb.left, -height);
		after.set(thumb.right, 0.0f, end, -height);
	}
	else
	{
		thumb.set(0.0f, -(pos + start), width, -thumbEnd);
		up.set(0.0f, 0.0f, width, -width);
		down.set(0.0f, -(height - width), width, -height);
		before.set(0.0f, -start, width, thumb.top);
		after.set(0.0f, thumb.bottom, width, -end);
	}

	if (discrete)
		maximum += 1.0f;
}

void UIScroll::clamp()
{
	if (minimum > maximum)
		minimum = maximum;

	float range = maximum - minimum;
	if (range < page)
		page = discrete ? 1.0f : range;
	if (page < 0.0f)
		page = 0.0f;

	if (scrollPosition < minimum)
		scrollPosition = minimum;
	float last = maximum - page;
	if (last < scrollPosition)
		scrollPosition = last;
}

void UIScroll::set_range(float first, float last)
{
	minimum = first;
	maximum = last;
	clamp();
	layout();
}

void UIScroll::get_range(float& first, float& last)
{
	first = minimum;
	last = maximum;
}

bool UIScroll::set_pos(float pos)
{
	scrollPosition = pos;
	clamp();
	layout();
	return true;
}

float UIScroll::get_pos()
{
	return scrollPosition;
}

bool UIScroll::set_page(float size)
{
	savedPage = page = size;
	clamp();
	layout();
	return true;
}

bool UIScroll::set_step(float size)
{
	step = size;
	clamp();
	layout();
	return true;
}

void UIScroll::set_size(float w, float h)
{
	width = w;
	height = h;
	arrow = (std::min)(width, height) * 0.2f;
	layout();
}

// param: the description of a page or of WinControl::create_scroll, or 0.
bool UIScroll::setup(Win3D* parent, MsgArg param)
{
	const UIPage::ScrollParams* desc = reinterpret_cast<const UIPage::ScrollParams*>(param);

	bool result = WinControl::setup(parent, 0);
	if (desc != nullptr)
	{
		width = desc->width;
		height = desc->height;
		minimum = desc->first;
		maximum = desc->last;
		page = desc->page;
		step = desc->step;
		horizontal = desc->horizontal;
		savedPage = page;
	}
	arrow = (std::min)(width, height) * 0.2f;
	layout();
	return result;
}

void UIScroll::set_colors(const RGBA& frame, const RGBA& fill)
{
	memcpy(frameColor, &frame, 4);
	memcpy(fillColor, &fill, 4);
}

void UIScroll::set_hot_colors(const RGBA& frame, const RGBA& fill)
{
	memcpy(hotFrameColor, &frame, 4);
	memcpy(hotFillColor, &fill, 4);
}

// The bar's place is its origin from the parent's position.
void UIScroll::move_to(const Vector& position)
{
	WinControl::move_to(position + offset + origin);

	float w;
	inverse = transform.get_general_inverse(w);
}

void UIScroll::update()
{
	WinControl::update();

	Vector point = to_plane(Win3D_GetMousePosition());
	for (ScrollRect* part : parts)
		part->hot = part->contains(point);
	if (dragging)
		thumb.hot = true;
}

// An arrow of an upright bar (first: pointing up); the colour left set is
// the frame's.
void UIScroll::draw_arrow(const ScrollRect& rect, bool fill, bool first)
{
	glBindTexture(Shapes().arrow->get_rp_handle(0));
	if (fill)
	{
		SetFillColor(fillColor, hotFillColor, rect.hot);

		glBegin(GL_TRIANGLES);
		if (first)
		{
			glTexCoord2f(1.0f, 1.0f);
			glVertex3f(rect.right, rect.bottom, 0.0f);
			glTexCoord2f(0.0f, 1.0f);
			glVertex3f(rect.left, rect.bottom, 0.0f);
			glTexCoord2f(1.0f, 0.0f);
			glVertex3f((rect.right + rect.left) * 0.5f, rect.top, 0.0f);
		}
		else
		{
			glTexCoord2f(0.0f, 1.0f);
			glVertex3f(rect.left, rect.top, 0.0f);
			glTexCoord2f(1.0f, 0.0f);
			glVertex3f(rect.right, rect.top, 0.0f);
			glTexCoord2f(1.0f, 1.0f);
			glVertex3f((rect.right + rect.left) * 0.5f, rect.bottom, 0.0f);
		}
		glEnd();
	}

	glColor4ubv(rect.hot ? hotFrameColor : frameColor);
}

// An arrow of a horizontal bar (first: pointing left).
void UIScroll::draw_side_arrow(const ScrollRect& rect, bool fill, bool first)
{
	glBindTexture(Shapes().arrow->get_rp_handle(0));
	if (fill)
	{
		SetFillColor(fillColor, hotFillColor, rect.hot);

		glBegin(GL_TRIANGLES);
		if (first)
		{
			glTexCoord2f(1.0f, 1.0f);
			glVertex3f(rect.right, rect.top, 0.0f);
			glTexCoord2f(0.0f, 1.0f);
			glVertex3f(rect.right, rect.bottom, 0.0f);
			glTexCoord2f(1.0f, 0.0f);
			glVertex3f(rect.left, (rect.top + rect.bottom) * 0.5f, 0.0f);
		}
		else
		{
			glTexCoord2f(1.0f, 0.0f);
			glVertex3f(rect.left, rect.top, 0.0f);
			glTexCoord2f(1.0f, 1.0f);
			glVertex3f(rect.left, rect.bottom, 0.0f);
			glTexCoord2f(0.0f, 1.0f);
			glVertex3f(rect.right, (rect.top + rect.bottom) * 0.5f, 0.0f);
		}
		glEnd();
	}

	glColor4ubv(rect.hot ? hotFrameColor : frameColor);
}

// The arrows, the thumb (its middle and its two ends) and the track's frame.
// An arrow held down moves the bar once its delay has run out, then every
// REPEAT_INTERVAL.
void UIScroll::draw()
{
	if (!GetConfigOption(CONFIG_DRAW_SCROLL_BAR_CONTROLS))
		return;

	if (useColor)
	{
		set_colors(color, color);
		set_hot_colors(color, color);
	}
	else
	{
		set_colors(colorLightBlue, colorLightBlue);
		set_hot_colors(colorLightBlue, colorLightBlue);
	}

	glBeginFlatDraw(transform);

	ScrollShapes& shapes = Shapes();
	const ScrollRect& r = thumb;
	if (horizontal)
	{
		draw_side_arrow(down, true, false);
		draw_side_arrow(up, true, true);

		SetFillColor(fillColor, hotFillColor, thumb.hot && enabled);

		float x0 = r.left + THUMB_END;
		float x1 = r.right - THUMB_END;

		glBindTexture(shapes.middle->get_rp_handle(0));
		glBegin(GL_QUADS);
		glTexCoord2f(1.0f, 0.0f);
		glVertex3f(x0, r.top, 0.0f);
		glTexCoord2f(1.0f, 1.0f);
		glVertex3f(x1, r.top, 0.0f);
		glTexCoord2f(0.0f, 1.0f);
		glVertex3f(x1, r.bottom, 0.0f);
		glTexCoord2f(0.0f, 0.0f);
		glVertex3f(x0, r.bottom, 0.0f);
		glEnd();

		glBindTexture(shapes.ends->get_rp_handle(0));
		glBegin(GL_QUADS);
		glTexCoord2f(1.0f, 1.0f);
		glVertex3f(x0, r.top, 0.0f);
		glTexCoord2f(1.0f, 1.0f);
		glVertex3f(r.left, r.top, 0.0f);
		glTexCoord2f(1.0f, 0.75f);
		glVertex3f(r.left, r.bottom, 0.0f);
		glTexCoord2f(1.0f, 0.75f);
		glVertex3f(x0, r.bottom, 0.0f);
		glEnd();

		glBindTexture(shapes.ends->get_rp_handle(0));
		glBegin(GL_QUADS);
		glTexCoord2f(0.0f, 0.25f);
		glVertex3f(x1, r.top, 0.0f);
		glTexCoord2f(1.0f, 0.25f);
		glVertex3f(r.right, r.top, 0.0f);
		glTexCoord2f(1.0f, 0.0f);
		glVertex3f(r.right, r.bottom, 0.0f);
		glTexCoord2f(0.0f, 0.0f);
		glVertex3f(x1, r.bottom, 0.0f);
		glEnd();

		glColor4ubv(frameColor);
		glBegin(GL_LINE_LOOP);
		glVertex3f(before.left, after.top, 0.0f);
		glVertex3f(after.right, after.top, 0.0f);
		glVertex3f(after.right, after.bottom, 0.0f);
		glVertex3f(before.left, after.bottom, 0.0f);
		glEnd();
	}
	else
	{
		draw_arrow(down, true, false);
		draw_arrow(up, true, true);

		glColor4ubv(frameColor);
		glBegin(GL_LINE_LOOP);
		glVertex3f(after.left, before.top, 0.0f);
		glVertex3f(after.right, before.top, 0.0f);
		glVertex3f(after.right, after.bottom, 0.0f);
		glVertex3f(after.left, after.bottom, 0.0f);
		glEnd();

		SetFillColor(fillColor, hotFillColor, thumb.hot && enabled);

		float y0 = r.top - THUMB_END;
		float y1 = r.bottom + THUMB_END;

		glBindTexture(shapes.middle->get_rp_handle(0));
		glBegin(GL_QUADS);
		glTexCoord2f(0.0f, 0.0f);
		glVertex3f(r.left, y0, 0.0f);
		glTexCoord2f(1.0f, 0.0f);
		glVertex3f(r.right, y0, 0.0f);
		glTexCoord2f(1.0f, 1.0f);
		glVertex3f(r.right, y1, 0.0f);
		glTexCoord2f(0.0f, 1.0f);
		glVertex3f(r.left, y1, 0.0f);
		glEnd();

		glBindTexture(shapes.ends->get_rp_handle(0));
		glBegin(GL_QUADS);
		glTexCoord2f(1.0f, 1.0f);
		glVertex3f(r.left, y0, 0.0f);
		glTexCoord2f(1.0f, 1.0f);
		glVertex3f(r.right, y0, 0.0f);
		glTexCoord2f(1.0f, 0.75f);
		glVertex3f(r.right, r.top, 0.0f);
		glTexCoord2f(1.0f, 0.75f);
		glVertex3f(r.left, r.top, 0.0f);
		glEnd();

		glBindTexture(shapes.ends->get_rp_handle(0));
		glBegin(GL_QUADS);
		glTexCoord2f(0.0f, 0.25f);
		glVertex3f(r.left, r.bottom, 0.0f);
		glTexCoord2f(1.0f, 0.25f);
		glVertex3f(r.right, r.bottom, 0.0f);
		glTexCoord2f(1.0f, 0.0f);
		glVertex3f(r.right, y1, 0.0f);
		glTexCoord2f(0.0f, 0.0f);
		glVertex3f(r.left, y1, 0.0f);
		glEnd();
	}

	if (repeat != -1)
	{
		if (repeatDelay < 0.0f && (repeat == 0 || repeat == 1))
		{
			scrollPosition += repeat == 1 ? step : -step;
			clamp();
			layout();
			notify();
			repeatDelay = REPEAT_INTERVAL;
		}
		else
		{
			repeatDelay -= static_cast<float>(Timing_GetDelta());
		}
	}
}

// The thumb dragged along the track (the mouse as hit_test gets it).
void UIScroll::on_mouse_over(const Vector& mouse)
{
	if (!dragging || !enabled)
		return;

	Vector p = to_plane(mouse);

	float at;
	float pos;
	if (horizontal)
	{
		at = discrete ? p.x : p.x + dragOffset;
		pos = (maximum - minimum) * (before.left - at) / (before.left - after.right) + minimum;
	}
	else
	{
		at = discrete ? p.y : p.y + dragOffset;
		pos = (maximum - minimum) * (before.top - at) / (before.top - after.bottom) + minimum;
	}
	if (discrete)
		pos = static_cast<float>(static_cast<int>(pos));

	if (pos != scrollPosition)
	{
		set_pos(pos);
		notify();
	}
}

void UIScroll::on_mouse_leave(const Vector& mouse)
{
	repeat = -1;
}

// Left button events only: on the thumb a click starts dragging (the capture
// taken), on an arrow it moves a step and starts repeating, on the track a
// page (a discrete bar: a tenth of the range, at least one); a release ends
// the dragging and tells the parent.
bool UIScroll::on_mouse_button(const WinEvent* event)
{
	if (!enabled || event->key != KEY_BUTTON0)
		return false;

	bool handled = false;
	Vector point = to_plane(Win3D_GetMousePosition());

	repeat = -1;
	if (!IsClick(event))
		tell_parent(WIN_RELEASED_OUTSIDE);

	if (on_bar(point))
	{
		if (thumb.contains(point))
		{
			if (IsClick(event))
			{
				dragging = true;
				dragOffset = horizontal ? thumb.left - point.x : thumb.top - point.y;
				if (Win3D_GetCapture() != this)
					Win3D_SetCapture(this);
			}
		}
		else if (IsClick(event))
		{
			bool hit = true;
			float pos = 0.0f;
			if (up.contains(point))
			{
				repeat = 0;
				repeatDelay = REPEAT_DELAY;
				pos = scrollPosition - step;
			}
			else if (down.contains(point))
			{
				repeat = 1;
				repeatDelay = REPEAT_DELAY;
				pos = scrollPosition + step;
			}
			else if (before.contains(point))
			{
				if (discrete)
				{
					pos = static_cast<float>(static_cast<int>(scrollPosition - (maximum - minimum) * 0.1f));
					if (pos == scrollPosition)
						pos = scrollPosition - 1.0f;
				}
				else
				{
					pos = scrollPosition - page;
				}
			}
			else if (after.contains(point))
			{
				if (discrete)
				{
					pos = static_cast<float>(static_cast<int>(scrollPosition + (maximum - minimum) * 0.1f));
					if (pos == scrollPosition)
						pos = scrollPosition + 1.0f;
				}
				else
				{
					pos = scrollPosition + page;
				}
			}
			else
			{
				hit = false;
			}

			if (hit)
			{
				set_pos(pos);
				notify();
			}
		}
		handled = true;
	}

	if (!IsClick(event) && dragging)
	{
		dragging = false;
		if (Win3D_GetCapture() == this)
			Win3D_ReleaseCapture(this);
		handled = true;
	}

	if (!handled)
		return WinControl::on_mouse_button(event);
	return true;
}

// The mouse on the bar; the parent's control is told.
bool UIScroll::hit_test(const Vector& mouse)
{
	if (!on_bar(to_plane(mouse)))
		return false;

	tell_parent(WIN_MOUSE_OVER);
	return true;
}

void UIScroll::set_origin(const Vector& position)
{
	Vector old = origin;
	origin = position;
	WinControl::move_to(transform.translation - old + origin);
}

// WIN_SET_OFFSET sets the origin. SCROLL_SET_RANGE takes integers; the page
// set last comes back, and the bar is hidden while the range is below it.
int UIScroll::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_SET_OFFSET:
	{
		set_origin(*reinterpret_cast<const Vector*>(arg1));

		float w;
		inverse = transform.get_general_inverse(w);
		return 1;
	}

	case SCROLL_SET_RANGE:
	{
		int first = static_cast<int>(arg1);
		int last = static_cast<int>(arg2);
		page = savedPage;
		if (last - first < page)
		{
			hide();
		}
		else
		{
			show();
			last = static_cast<int>(last + 1.0f);
		}
		set_range(static_cast<float>(first), static_cast<float>(last));
		return 1;
	}

	case SCROLL_SET_POS:
		set_pos(static_cast<float>(static_cast<int>(arg1)));
		return 1;

	case SCROLL_GET_POS:
		return static_cast<int>(get_pos());
	}
	return WinControl::handle_message(message, arg1, arg2);
}

void UIScroll::set_horizontal(bool value)
{
	horizontal = value;
}

// The arrows only; an arrow held down moves the bar every tenth of a second.
void UICycle::draw()
{
	glBeginFlatDraw(transform);

	if (horizontal)
	{
		draw_side_arrow(down, true, false);
		draw_side_arrow(up, true, true);
	}
	else
	{
		draw_arrow(down, true, false);
		draw_arrow(up, true, true);
	}

	if (repeat == -1)
		return;

	if (repeatDelay < 0.0f)
	{
		if (repeat == 0 || repeat == 1)
		{
			scrollPosition += repeat == 1 ? step : -step;
			if (discrete)
				maximum -= 1.0f;
			clamp();
			if (discrete)
				maximum += 1.0f;
			layout();
			notify();
		}
		repeatDelay = REPEAT_INTERVAL;
	}
	else
	{
		repeatDelay -= static_cast<float>(Timing_GetDelta());
	}
}

// A click on an arrow moves a step and starts repeating.
bool UICycle::on_mouse_button(const WinEvent* event)
{
	if (!enabled || event->key != KEY_BUTTON0)
		return false;

	Vector point = to_plane(Win3D_GetMousePosition());

	repeat = -1;
	if (!on_bar(point))
		return WinControl::on_mouse_button(event);

	if (event->type == WINEVENT_PRESSED)
	{
		if (up.contains(point))
		{
			repeat = 0;
			scrollPosition -= step;
		}
		else if (down.contains(point))
		{
			repeat = 1;
			scrollPosition += step;
		}
		else
		{
			return true;
		}

		repeatDelay = REPEAT_DELAY;
		if (discrete)
			maximum -= 1.0f;
		clamp();
		if (discrete)
			maximum += 1.0f;
		layout();
		notify();
	}
	return true;
}
