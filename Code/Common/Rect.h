#pragma once

#ifndef RECT_H
#define RECT_H

#include <windows.h>

#include <RendComp/View2D.h>

#include "Common.h"

/*
 * Rect.h
 *
 * An integer rectangle: origin, width and height. The right and bottom
 * edges are inclusive (rightmost() is x + w - 1), as in the engine's
 * ViewRect, which the conversions below move it to and from.
 */

struct COMMON_DEC Rect
{
	void clear()
	{
		x = y = w = h = 0;
	}

	Rect()
	{
		x = y = w = h = 0;
	}

	void init(int left, int top, int width, int height)
	{
		x = left;
		y = top;
		w = width;
		h = height;
	}

	Rect(int left, int top, int width, int height)
	{
		x = left;
		y = top;
		w = width;
		h = height;
	}

	void init_from_ltrb(int left, int top, int right, int bottom)
	{
		x = left;
		y = top;
		w = right - left + 1;
		h = bottom - top + 1;
	}

	int leftmost() const
	{
		return x;
	}

	int topmost() const
	{
		return y;
	}

	int width() const
	{
		return w;
	}

	int height() const
	{
		return h;
	}

	int rightmost() const
	{
		return x + w - 1;
	}

	int bottommost() const
	{
		return y + h - 1;
	}

	int area() const
	{
		return w * h;
	}

	bool null() const
	{
		return w == 0 || h == 0;
	}

	bool nonnull() const
	{
		return w > 0 && h > 0;
	}

	void get_center(int* center_x, int* center_y) const;
	bool point_is_inside(int point_x, int point_y) const;

	int x;
	int y;
	int w;
	int h;
};

COMMON_DEC bool operator==(const Rect& a, const Rect& b);
COMMON_DEC bool operator!=(const Rect& a, const Rect& b);

COMMON_DEC Rect rect_intersect(const Rect& a, const Rect& b);
COMMON_DEC Rect rect_union(const Rect& a, const Rect& b);

// To and from a Win32 RECT and the engine's ViewRect. (As shipped, a RECT's
// right / bottom edge is rightmost() / bottommost() - 1 and is read back
// with + 1.)
COMMON_DEC RECT Rect_to_RECT(const Rect& rect);
COMMON_DEC Rect RECT_to_Rect(const RECT& rect);
COMMON_DEC ViewRect Rect_to_ViewRect(const Rect& rect);
COMMON_DEC Rect ViewRect_to_Rect(const ViewRect& rect);

#endif // RECT_H
