#include <algorithm>

#include "Rect.h"

/*
 * Rect.cpp
 *
 * Rect's out-of-line members and the functions on rectangles.
 */

void Rect::get_center(int* center_x, int* center_y) const
{
	if (center_x != nullptr)
	{
		*center_x = (leftmost() + rightmost()) / 2;
	}
	if (center_y != nullptr)
	{
		*center_y = (topmost() + bottommost()) / 2;
	}
}

bool Rect::point_is_inside(int point_x, int point_y) const
{
	return point_x >= leftmost() && point_x <= rightmost() && point_y >= topmost() && point_y <= bottommost();
}

// Equal, or both empty.
bool operator==(const Rect& a, const Rect& b)
{
	const bool same = a.x == b.x && a.y == b.y && a.w == b.w && a.h == b.h;
	return same || (a.null() && b.null());
}

bool operator!=(const Rect& a, const Rect& b)
{
	const bool different = a.x != b.x || a.y != b.y || a.w != b.w || a.h != b.h;
	return different && (a.nonnull() || b.nonnull());
}

// The common part; an empty rectangle at 0, 0 when there is none.
Rect rect_intersect(const Rect& a, const Rect& b)
{
	const int left = (std::max)(a.leftmost(), b.leftmost());
	const int right = (std::min)(a.rightmost(), b.rightmost());
	if (right < left)
	{
		return Rect(0, 0, 0, 0);
	}

	const int top = (std::max)(a.topmost(), b.topmost());
	const int bottom = (std::min)(a.bottommost(), b.bottommost());
	if (bottom < top)
	{
		return Rect(0, 0, 0, 0);
	}

	Rect result;
	result.init_from_ltrb(left, top, right, bottom);
	return result;
}

// The bounding rectangle of both; an empty one does not count.
Rect rect_union(const Rect& a, const Rect& b)
{
	if (a.null())
	{
		return b;
	}
	if (b.null())
	{
		return a;
	}

	Rect result;
	result.init_from_ltrb((std::min)(a.leftmost(), b.leftmost()), (std::min)(a.topmost(), b.topmost()),
		(std::max)(a.rightmost(), b.rightmost()), (std::max)(a.bottommost(), b.bottommost()));
	return result;
}

RECT Rect_to_RECT(const Rect& rect)
{
	RECT result;
	result.left = rect.x;
	result.right = rect.rightmost() - 1;
	result.top = rect.y;
	result.bottom = rect.bottommost() - 1;
	return result;
}

Rect RECT_to_Rect(const RECT& rect)
{
	Rect result;
	result.init_from_ltrb(rect.left, rect.top, rect.right + 1, rect.bottom + 1);
	return result;
}

ViewRect Rect_to_ViewRect(const Rect& rect)
{
	ViewRect result;
	result.x0 = rect.leftmost();
	result.y0 = rect.topmost();
	result.x1 = rect.rightmost();
	result.y1 = rect.bottommost();
	return result;
}

Rect ViewRect_to_Rect(const ViewRect& view)
{
	Rect result;
	result.init_from_ltrb(view.x0, view.y0, view.x1, view.y1);
	return result;
}
