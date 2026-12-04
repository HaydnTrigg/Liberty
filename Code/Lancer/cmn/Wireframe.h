#pragma once

#ifndef LANCER_CMN_WIREFRAME_H
#define LANCER_CMN_WIREFRAME_H

#include <EngBase/IEngine.h>

/*
 * cmn/Wireframe.h
 *
 * Instances drawn in one colour, solid or as a wire frame: the engine's
 * appearance override material (IFLAppearance) of the kind gets the colour
 * and the renderer draws the instance with it (the waypoints of space/Solar,
 * the 3D controls of the interface). 'flags' are the renderer's RF_* flags
 * (<EngBase/IEngine.h>); 'children' false adds RF_DONT_RENDER_CHILDREN;
 * 'depth_test' true tests the depth (less-equal) without writing it, false
 * draws over everything and writes the depth; a scale other than 1 scales the
 * instance. The render states touched are put back.
 */

struct ICamera;
struct RGBA;

// The instance solid in a colour (appearance material 0; 'option10' is its
// material option 10). The renderer's result (1 for no instance or no
// material).
int Wireframe_DrawSolid(ICamera* camera, INSTANCE_INDEX instance, bool children, const RGBA* color, bool depth_test, float scale,
	bool option10, int flags);

// The instance's wire frame in a colour (only with the client's wire frame
// option, config option 11).
void Wireframe_Draw(ICamera* camera, INSTANCE_INDEX instance, bool children, const RGBA* color, bool depth_test, float scale,
	int flags);

// The instance solid in black (no depth test), then its wire frame in a
// colour (depth tested): a hidden-line wire frame.
void Wireframe_DrawHiddenLine(ICamera* camera, INSTANCE_INDEX instance, bool children, const RGBA* color, float scale, int flags);

#endif // LANCER_CMN_WIREFRAME_H
