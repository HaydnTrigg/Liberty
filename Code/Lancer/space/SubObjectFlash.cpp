#include <math.h>

#include <Common/Archetype.h>

#include "cmn/OpenGL.h"
#include "cmn/RGBA.h"
#include "Interface/InterfaceSound.h"
#include "space/SubObjectFlash.h"

/*
 * space/SubObjectFlash.cpp
 *
 * The flash of the target window's sub-object (HUD_Target keeps one): a
 * frame of lines around the sub-object's point on the screen, shrinking from
 * a large size while the flash lasts, with two dimmer frames outside it.
 */

// A vertex of the flash's frame in the screen's plane.
static inline void FrameVertex(float x, float y)
{
	glVertex3f(x, y, 0.0f);
}

SubObjectFlash::SubObjectFlash()
{
	subObj = SUBOBJ_ID_NONE;
	time = 0;
	duration = 0.6f;
	baseSize = 16.0f;
	unknown10 = 32.0f;
	cornerSize = 2.5f / 11.0f;
	triangleWidth = 3.0f / 11.0f;
	triangleDepth = 4.0f / 11.0f;
	color = RGBA(255, 0, 0, 255);
}

RGBA SubObjectFlash::get_color(float factor) const
{
	return ScaleColor(color, factor);
}

void SubObjectFlash::update(float dt, unsigned short id)
{
	if (id != subObj)
	{
		subObj = id;
		time = duration;
		if (id != SUBOBJ_ID_NONE)
		{
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SUBTARGET);
		}
	}
	if (time > 0)
	{
		time -= dt;
		if (time < 0)
		{
			time = 0;
		}
	}
}

// The frame around the point, as lines: a square in each corner and between
// them a triangle pointing in from each side - the lower left corner, the
// bottom, then round anticlockwise.
void SubObjectFlash::draw_ring(const Vector& position, float size)
{
	const float corner = size * cornerSize * 2.0f;	// a corner square's side
	const float half = size * triangleWidth;		// half a triangle's base
	const float depth = size * triangleDepth * 2.0f;	// a triangle's depth
	const float left = position.x - size;
	const float right = position.x + size;
	const float bottom = position.y - size;
	const float top = position.y + size;

	glBegin(GL_LINES);

	FrameVertex(left, bottom);
	FrameVertex(left + corner, bottom);
	FrameVertex(left + corner, bottom);
	FrameVertex(left + corner, bottom + corner);
	FrameVertex(left + corner, bottom + corner);
	FrameVertex(left, bottom + corner);
	FrameVertex(left, bottom + corner);
	FrameVertex(left, bottom);

	FrameVertex(position.x, bottom + depth);
	FrameVertex(position.x - half, bottom);
	FrameVertex(position.x - half, bottom);
	FrameVertex(position.x + half, bottom);
	FrameVertex(position.x + half, bottom);
	FrameVertex(position.x, bottom + depth);

	FrameVertex(right, bottom);
	FrameVertex(right - corner, bottom);
	FrameVertex(right - corner, bottom);
	FrameVertex(right - corner, bottom + corner);
	FrameVertex(right - corner, bottom + corner);
	FrameVertex(right, bottom + corner);
	FrameVertex(right, bottom + corner);
	FrameVertex(right, bottom);

	FrameVertex(right - depth, position.y);
	FrameVertex(right, position.y - half);
	FrameVertex(right, position.y - half);
	FrameVertex(right, position.y + half);
	FrameVertex(right, position.y + half);
	FrameVertex(right - depth, position.y);

	FrameVertex(right, top);
	FrameVertex(right - corner, top);
	FrameVertex(right - corner, top);
	FrameVertex(right - corner, top - corner);
	FrameVertex(right - corner, top - corner);
	FrameVertex(right, top - corner);
	FrameVertex(right, top - corner);
	FrameVertex(right, top);

	FrameVertex(position.x, top - depth);
	FrameVertex(position.x + half, top);
	FrameVertex(position.x + half, top);
	FrameVertex(position.x - half, top);
	FrameVertex(position.x - half, top);
	FrameVertex(position.x, top - depth);

	FrameVertex(left, top);
	FrameVertex(left + corner, top);
	FrameVertex(left + corner, top);
	FrameVertex(left + corner, top - corner);
	FrameVertex(left + corner, top - corner);
	FrameVertex(left, top - corner);
	FrameVertex(left, top - corner);
	FrameVertex(left, top);

	FrameVertex(left + depth, position.y);
	FrameVertex(left, position.y + half);
	FrameVertex(left, position.y + half);
	FrameVertex(left, position.y - half);
	FrameVertex(left, position.y - half);
	FrameVertex(left + depth, position.y);

	glEnd();
}

// At the point (snapped to whole pixels), in the interface camera's screen
// space: the frame in the colour, its size growing with the time left (2 to
// the power 7 x time / duration, times baseSize); while the flash lasts two
// dimmer frames outside it first (a quarter of the colour at 1.4 times the
// size, half at 1.2). Then the camera's own projection back.
void SubObjectFlash::draw(ICamera* camera, Vector& position)
{
	glDisable(GL_TEXTURE_2D);
	glDisable(GL_DEPTH_TEST);
	glOrthoCamera(camera);
	glEnable(GL_BLEND);
	glBlendFunc(D3DBLEND_ONE, D3DBLEND_INVSRCCOLOR);

	position.x = static_cast<float>(static_cast<int>(position.x + 0.5));
	position.y = static_cast<float>(static_cast<int>(position.y + 0.5));
	const float size = static_cast<float>(pow(2.0, 7.0f / duration * time)) * baseSize;
	if (time > 0.0f)
	{
		RGBA dim = get_color(0.25f);
		glColor3ubv(&dim.r);
		draw_ring(position, static_cast<float>(size * 1.4));
		dim = get_color(0.5f);
		glColor3ubv(&dim.r);
		draw_ring(position, static_cast<float>(size * 1.2));
	}
	glColor3ubv(&color.r);
	draw_ring(position, size);
	glCamera(camera);
}
