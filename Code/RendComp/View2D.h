#pragma once

#ifndef VIEW2D_H
#define VIEW2D_H

#include <Core/typedefs.h>

/*
 * View2D.h
 *
 * The 2D view rectangle ICamera::get_pane returns. Conquest's <View2d.h>; the
 * RenderManager of the shipped rendcomp.dll reads x0 and x1 at these offsets.
 */

// x0,y0 - upper left corner of the rectangle.
// x1,y1 - lower right corner of the rectangle.
//
// (x1,y1) is the last point included in the rectangle, i.e. its width is
// (x1 - x0) + 1 (and similar for the height). This is different from the
// Win32 RECT structure, which is not inclusive.
struct ViewRect
{
	S32 x0;		// +0x00
	S32 y0;		// +0x04
	S32 x1;		// +0x08
	S32 y1;		// +0x0C
};

#endif // VIEW2D_H
