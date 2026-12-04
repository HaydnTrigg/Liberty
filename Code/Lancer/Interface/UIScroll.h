#pragma once

#ifndef LANCER_INTERFACE_UISCROLL_H
#define LANCER_INTERFACE_UISCROLL_H

#include <vector>

#include "cmn/RGBA.h"
#include "Interface/UIPage.h"
#include "Interface/WinControl.h"

/*
 * Interface/UIScroll.h
 *
 * The scroll bar of the menus and the neural net (UIScroll; a page's
 * "UIScroll" line, WinControl::create_scroll) and its variant with the two
 * arrows only (UICycle). It is drawn in lines (no models); its description
 * (UIPage::ScrollParams) is the param of its setup(). The scroll messages
 * below are ScrollControl's (Interface/ScrollControl.h) too.
 */

// The scroll bars' messages (handle_message).
enum
{
	SCROLL_SET_RANGE		= 0x37,		// arg1 the first position, arg2 the last; (UIScroll) the page is the one last
										// set, the bar hidden when the range is below it
	SCROLL_SET_POS			= 0x38,		// arg1: the position
	SCROLL_GET_POS			= 0x3B,		// returns the position
	SCROLL_CHANGED			= 0x3E		// (to the parent's control) arg1 the scroll bar, arg2 the position
};

// The command a scroll bar sends its parent (handle_command) when its
// position changed: arg1 the scroll bar.
enum
{
	SCROLL_MOVED			= 0xF005
};

// A part of the scroll bar in its own plane: x to the right from the upper
// left corner, y upwards (so top >= bottom).
struct ScrollRect
{
	ScrollRect() : left(0.0f), top(0.0f), right(0.0f), bottom(0.0f), hot(false)
	{
	}

	void set(float l, float t, float r, float b)
	{
		left = l;
		top = t;
		right = r;
		bottom = b;
	}

	bool contains(const Vector& point) const
	{
		return point.x >= left && point.x <= right && point.y <= top && point.y >= bottom;
	}

	float left;
	float top;
	float right;
	float bottom;
	bool hot;					// the mouse is on it (update)
};

class UIScroll : public WinControl
{
public:
	UIScroll();
	~UIScroll() override;

	bool hit_test(const Vector& mouse) override;		// the mouse on the bar (WIN_MOUSE_OVER to the parent)
	void move_to(const Vector& position) override;		// to position + offset + origin
	bool setup(Win3D* parent, MsgArg param) override;	// param: a const UIPage::ScrollParams *
	void update() override;								// the parts under the mouse
	void draw() override;								// an arrow held down repeats
	void on_mouse_over(const Vector& mouse) override;	// the thumb dragged
	void on_mouse_leave(const Vector& mouse) override;	// no more repeats
	bool on_mouse_button(const WinEvent* event) override;	// the clicks
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	void layout();										// the parts placed
	void clamp();										// the range, the page and the position made valid
	void set_range(float first, float last);
	void get_range(float& first, float& last);
	bool set_pos(float pos);							// (true)
	float get_pos();
	bool set_page(float size);							// (true) what SCROLL_SET_RANGE restores, too
	bool set_step(float size);							// (true) what an arrow moves by
	void set_size(float w, float h);
	void set_colors(const RGBA& frame, const RGBA& fill);
	void set_hot_colors(const RGBA& frame, const RGBA& fill);	// with the mouse on the part
	void draw_arrow(const ScrollRect& rect, bool fill, bool first);		// of an upright bar
	void draw_side_arrow(const ScrollRect& rect, bool fill, bool first);	// of a horizontal bar
	void set_origin(const Vector& position);			// the bar's place relative to its parent's
	void set_horizontal(bool value);

	// The mouse (hit_test's direction) in the bar's plane.
	Vector to_plane(const Vector& mouse)
	{
		Vector p = mouse;
		p *= transform.translation.z / p.z;
		return inverse.rotate_translate(p);
	}

	// The point (in the bar's plane) is on the bar.
	bool on_bar(const Vector& point)
	{
		return point.x >= 0.0f && point.x < width && point.y <= 0.0f && point.y > -height;
	}

	// A message about the bar to the parent's control.
	void tell_parent(unsigned int message)
	{
		if (parent != nullptr)
		{
			WinControl* control = parent->as_control();
			if (control != nullptr)
				control->handle_message(message, reinterpret_cast<MsgArg>(as_control()), 0);
		}
	}

	// The parent told that the position changed (SCROLL_MOVED, SCROLL_CHANGED).
	void notify()
	{
		if (parent != nullptr)
		{
			parent->handle_command(SCROLL_MOVED, reinterpret_cast<MsgArg>(this), 0);
			WinControl* control = parent->as_control();
			if (control != nullptr)
			{
				control->handle_message(SCROLL_CHANGED, reinterpret_cast<MsgArg>(this),
					static_cast<int>(scrollPosition));
			}
		}
	}

	bool enabled;				// (true) the mouse moves the bar
	bool useColor;				// the bar drawn in color instead of colorLightBlue
	RGBA color;					// (colorGrey)
	float width;
	float height;
	ScrollRect up;				// the first arrow (the left one of a horizontal bar)
	ScrollRect down;			// the second arrow
	ScrollRect before;			// the track before the thumb
	ScrollRect after;			// the track after the thumb
	ScrollRect thumb;
	std::vector<ScrollRect*> parts;	// the parts that light up under the mouse: up, down, thumb
	float arrow;				// the gap between an arrow and the track (a fifth of the bar's breadth)
	bool discrete;				// whole positions only, the thumb two breadths long
	int repeat;					// the arrow held down (0: up, 1: down; -1: none)
	float repeatDelay;			// seconds until it moves the bar again
	float minimum;
	float maximum;
	float scrollPosition;
	float page;					// the part of the range the thumb shows
	float step;
	bool dragging;				// the thumb follows the mouse
	float dragOffset;			// the thumb's distance from the mouse when it was taken
	Transform inverse;			// the window's transform inverted: the mouse in the bar's plane
	// Four bytes each, as glColor4ubv takes them (the constructor does not
	// set them; the blinking colour is made from hotFillColor's).
	BYTE frameColor[4];
	BYTE fillColor[4];			// the arrows', the thumb's
	BYTE hotFrameColor[4];
	BYTE hotFillColor[4];		// (blinking)
	Vector origin;				// (set_origin, WIN_SET_OFFSET)
	float savedPage;			// (set_page)
	bool horizontal;
};

// The scroll bar without its track: the two arrows only.
class UICycle : public UIScroll
{
public:
	void draw() override;
	bool on_mouse_button(const WinEvent* event) override;
};

// The scroll bars' shapes freed (at the end).
void UIScroll_FreeShapes();

#endif // LANCER_INTERFACE_UISCROLL_H
