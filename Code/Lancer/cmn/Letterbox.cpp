#include <math.h>

#include <Common/Rect.h>
#include <RendComp/View2D.h>

#include "cmn/EngineCamera.h"
#include "cmn/FadeToBlack.h"
#include "cmn/Letterbox.h"
#include "cmn/RenderMgr.h"
#include "supt/BaseCamera.h"

/*
 * cmn/Letterbox.cpp
 *
 * The letterbox (cinema bars). The amount narrows the visible part of the
 * screen from the screen's own aspect ratio to 1.85 : 1; the camera drawn
 * with gets the centred pane between the bars. Used by the rooms' scripts,
 * the intro and the space cameras; the cockpit and the HUD ask whether it is
 * on.
 */

static float letterboxSpeed = 3.0f;					// per second
static float letterboxTarget;
static float letterboxAmount = 0.0f;
static bool letterboxMoving = false;
static const void* letterboxCamera = nullptr;		// the camera that has the current pane

void Letterbox_Set(float amount, float speed)
{
	if (FadeToBlack_IsDone())
	{
		letterboxAmount = amount;
	}
	letterboxTarget = amount;
	letterboxSpeed = speed;
	letterboxMoving = true;
	letterboxCamera = nullptr;
}

// Moves the amount on; whether it changed.
static bool Letterbox_Step(float dt)
{
	if (!letterboxMoving)
	{
		return false;
	}

	if (letterboxAmount < letterboxTarget)
	{
		letterboxAmount += letterboxSpeed * dt;
		if (letterboxAmount >= letterboxTarget)
		{
			letterboxAmount = letterboxTarget;
			letterboxMoving = false;
		}
	}
	else if (letterboxAmount > letterboxTarget)
	{
		letterboxAmount -= letterboxSpeed * dt;
		if (letterboxAmount <= letterboxTarget)
		{
			letterboxAmount = letterboxTarget;
			letterboxMoving = false;
		}
	}
	else
	{
		letterboxMoving = false;
	}
	return true;
}

// The screen between the bars.
static Rect Letterbox_Rect()
{
	const float width = static_cast<float>(screenWidth);
	const float height = static_cast<float>(screenHeight);
	const float aspect = width / height;
	const int bar = static_cast<int>(floor((height - width / ((1.85f - aspect) * letterboxAmount + aspect)) * 0.5 + 0.5));
	return Rect(0, bar, screenWidth, screenHeight - 2 * bar);
}

// Whether the camera has to get the pane: the amount changed or the camera is
// not the one that has it.
static bool Letterbox_Moved(const void* camera, float dt)
{
	const bool changed = Letterbox_Step(dt);
	if (camera == nullptr)
	{
		return false;
	}
	const bool other = letterboxCamera != camera;
	letterboxCamera = camera;
	return changed || other;
}

void Letterbox_Update(__baseCameraImpl* camera, float dt)
{
	if (Letterbox_Moved(camera, dt))
	{
		const Rect rect = Letterbox_Rect();
		camera->set_view(Rect_to_ViewRect(rect), camera->get_fovx(), rect.width(), rect.height());
	}
}

void Letterbox_Update(EngineCamera* camera, float dt)
{
	if (Letterbox_Moved(camera, dt))
	{
		camera->set_pane(Rect_to_ViewRect(Letterbox_Rect()), false);
	}
}

void Letterbox_Refresh()
{
	letterboxCamera = nullptr;
}

bool Letterbox_IsOn()
{
	return letterboxAmount > 0.0f;
}

float Letterbox_GetAmount()
{
	return letterboxAmount;
}

float Letterbox_GetTarget()
{
	return letterboxTarget;
}
