#pragma once

#ifndef LANCER_CMN_BEAMSEGMENT_H
#define LANCER_CMN_BEAMSEGMENT_H

#include <x86math/3dMath.h>

/*
 * cmn/BeamSegment.h
 *
 * Beams and wire spheres drawn through the OpenGL-like layer
 * (cmn/OpenGL.h). A beam is a strip from start to end in pieces whose points
 * wander at random, or (a bulb) an arc around a centre from start to end;
 * with a texture it is drawn as camera-facing quads of the texture added to
 * the screen, without one as a line strip in a colour. The tractor beam's
 * effect draws its arms with Beam_Draw; the HUD's target view draws a wire
 * sphere.
 */

struct ICamera;

struct BeamSegment
{
	bool bulb;							// an arc around 'center' (its radius: start's distance) instead of a strip
	U32 texture;						// the shape's texture (0: lines)
	Vector start;
	Vector end;
	Vector center;						// a bulb's
	Vector eye;							// the camera's position (the quads face it)
	Vector color;						// the lines'
	float segment;						// the length of a piece
	float width;						// the points' random deviation (times the segment)
	float thickness;					// the quads' thickness (a factor; not for a bulb)
};

void Beam_Draw(BeamSegment* beam);

// A wire sphere (segments x rings points, at most 1024) around the
// transform's origin, in the current colour.
void DrawWireSphere(ICamera* camera, const Transform& transform, float radius, int segments, int rings);

#endif // LANCER_CMN_BEAMSEGMENT_H
