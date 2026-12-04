#pragma once

#ifndef LANCER_INTERFACE_MOUSERAY_H
#define LANCER_INTERFACE_MOUSERAY_H

#include "cmn/EngineCamera.h"
#include "cmn/Mouse.h"
#include "Interface/Win3D.h"

/*
 * Interface/MouseRay.h
 *
 * The direction of the mouse's ray in the interface's space (what
 * Win3D::hit_test takes), as the controls that test the mouse while a button
 * is held work it out. Two forms of the pixel's point on the camera's near
 * plane are used: through EngineCamera::screen_to_view (the buttons' clicks,
 * the frame buttons' clicks), and worked out here from the pane's centre and
 * scale (the buttons' and frame buttons' drags, the scroll control). Both
 * turn the point by the camera's orientation and normalise the result.
 */

// A pixel of the screen as a point of the camera's near plane, in the
// camera's world.
inline Vector ScreenToWorld(const EngineCamera& camera, float x, float y)
{
	Vector v = camera.screen_to_view(x, y);
	return mul(Matrix(camera.transform), v);
}

// The direction of the mouse's ray (unit length).
inline void MouseDirection(Vector& dir)
{
	dir = ScreenToWorld(interfaceCamera, static_cast<float>(MousePosition.x), static_cast<float>(MousePosition.y));
	dir.normalize();
}

// The pixel's point in view space, worked out in place: (x - center_x) /
// hpc * znear.
inline Vector PixelToView(const EngineCamera& camera, int x, int y)
{
	Vector v;
	v.x = (x - camera.center_x) / camera.hpc * camera.znear;
	v.y = (y - camera.center_y) / camera.vpc * camera.znear;
	v.z = -camera.znear;
	return v;
}

inline Vector PixelToWorld(const EngineCamera& camera, int x, int y)
{
	Vector v = PixelToView(camera, x, y);
	return mul(Matrix(camera.transform), v);
}

// The direction of the mouse's ray through PixelToView (unit length).
inline void PixelDirection(Vector& dir)
{
	dir = PixelToWorld(interfaceCamera, MousePosition.x, MousePosition.y);
	dir.normalize();
}

#endif // LANCER_INTERFACE_MOUSERAY_H
