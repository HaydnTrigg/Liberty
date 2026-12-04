#include <RendComp/ICamera.h>
#include <RendComp/View2D.h>
#include <x86math/3dMath.h>

#include "cmn/FadeToBlack.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"

/*
 * cmn/FadeToBlack.cpp
 *
 * The screen fade: a full-screen quad of one colour (black by default)
 * whose alpha moves towards a target at a rate (1 / the fade time, per
 * second), drawn over everything. The game flow's scripts, the rooms, the
 * cut scenes and the interface start fades; space and the support views
 * update and draw it. The game starts black (alpha 1, fading).
 */

namespace
{
	const float FADE_DEFAULT_TIME = 1.0f;

	// The alpha at which the screen counts as covered.
	const float FADE_COVERED = 0.999f;

	// The longest step of an update, seconds.
	const float FADE_MAX_STEP = 0.1f;

	const Vector fadeBlack(0.0f, 0.0f, 0.0f);
}

float fadeTime = FADE_DEFAULT_TIME;

namespace
{
	float fadeRate = 1.0f / fadeTime;
	Vector fadeColor = fadeBlack;

	float fadeAlpha = 1.0f;
	bool fading = true;
	float fadeTarget = 0.0f;

	// The first update after a start does not move.
	bool fadeFirstFrame = false;

	// The default time and colour.
	void Reset()
	{
		fadeTime = FADE_DEFAULT_TIME;
		fading = false;
		fadeColor = fadeBlack;
		fadeRate = 1.0f / fadeTime;
	}

	// Starts moving towards 'target' at the rate of the current time.
	void Start(float target)
	{
		fadeTarget = target;
		fading = true;
		fadeFirstFrame = true;
		fadeRate = 1.0f / fadeTime;
	}
}

bool FadeToBlack_IsDone()
{
	return fadeAlpha >= FADE_COVERED;
}

float FadeToBlack_GetAlpha()
{
	return fadeAlpha;
}

float FadeToBlack_GetTarget()
{
	return fadeTarget;
}

bool FadeToBlack_Fade(float target, float rate)
{
	fadeTarget = target;
	fading = true;
	fadeRate = rate;
	fadeFirstFrame = true;
	return true;
}

void FadeToBlack_SetAlpha(float alpha)
{
	fadeTarget = alpha;
	fadeAlpha = alpha;
	Reset();
}

bool FadeToBlack_FadeIn(bool from_black)
{
	if (from_black)
	{
		FadeToBlack_SetAlpha(1.0f);
	}
	else
	{
		Reset();
	}

	Start(0.0f);
	return true;
}

bool FadeToBlack_FadeOut()
{
	FadeToBlack_SetAlpha(0.0f);
	Start(1.0f);
	return true;
}

bool FadeToBlack_FadeInFrom(const Vector& color, float time, bool from_full)
{
	if (from_full)
	{
		FadeToBlack_SetAlpha(1.0f);
	}

	fadeColor = color;
	if (time > 0.0f)
	{
		fadeTime = time;
	}

	Start(0.0f);
	return true;
}

bool FadeToBlack_FadeOutTo(const Vector& color, float time)
{
	FadeToBlack_SetAlpha(0.0f);
	fadeColor = color;
	if (time > 0.0f)
	{
		fadeTime = time;
	}

	Start(1.0f);
	return true;
}

void FadeToBlack_Update(float dt)
{
	if (fadeFirstFrame)
	{
		fadeFirstFrame = false;
		dt = 0.0f;
	}
	else if (dt > FADE_MAX_STEP)
	{
		dt = FADE_MAX_STEP;
	}

	if (!fading)
	{
		return;
	}

	if (fadeAlpha < fadeTarget)
	{
		fadeAlpha += fadeRate * dt;
		if (fadeAlpha >= fadeTarget)
		{
			fadeAlpha = fadeTarget;
			fading = false;
		}
	}
	else if (fadeAlpha > fadeTarget)
	{
		fadeAlpha -= fadeRate * dt;
		if (fadeAlpha <= fadeTarget)
		{
			fadeAlpha = fadeTarget;
			fading = false;
		}
	}
	else
	{
		fading = false;
	}
}

void FadeToBlack_Draw(ICamera* camera)
{
	const float alpha = fadeAlpha;
	if (alpha <= 0.0f)
	{
		return;
	}

	glOrthoScreen();
	glViewportCamera(nullptr, __FILE__, __LINE__);
	if (alpha >= FADE_COVERED)
	{
		glDisable(GL_BLEND);
	}
	else
	{
		glEnable(GL_BLEND);
		glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
	}

	glDisable(GL_CULL_FACE);
	glDisable(GL_DEPTH_TEST);
	glDepthMask(FALSE);

	int x0, y0, x1, y1;
	if (camera)
	{
		const ViewRect* pane = camera->get_pane();
		x0 = pane->x0;
		y0 = pane->y0;
		x1 = pane->x1;
		y1 = pane->y1;
	}
	else
	{
		x0 = 0;
		y0 = 0;
		x1 = screenWidth;
		y1 = screenHeight;
	}

	const float left = x0 - 0.5f;
	const float right = x1 + 0.5f;
	const float top = y0 - 0.5f;
	const float bottom = y1 + 0.5f;

	glColor4f(fadeColor.x, fadeColor.y, fadeColor.z, alpha);
	glBegin(GL_QUADS);
	glVertex3f(left, top, 0.0f);
	glVertex3f(right, top, 0.0f);
	glVertex3f(right, bottom, 0.0f);
	glVertex3f(left, bottom, 0.0f);
	glEnd();

	glEnable(GL_DEPTH_TEST);
	glDepthMask(TRUE);
}
