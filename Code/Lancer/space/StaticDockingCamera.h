#pragma once

#ifndef LANCER_SPACE_STATICDOCKINGCAMERA_H
#define LANCER_SPACE_STATICDOCKINGCAMERA_H

#include "space/GameCamera.h"

/*
 * space/StaticDockingCamera.h
 *
 * The camera of a dock (space/StaticDockingCamera.cpp): the view of the
 * player's ship landing or launching from the dock's camera hardpoint
 * (Space_SetDockingCamera), which fades to black before the landing is over
 * (Space_FadeOutDockingCamera). While it is the view the letterbox is on.
 */

class StaticDockingCamera : public GameCamera
{
public:
	StaticDockingCamera();

	void set_target(IObjRW* object) override;
	bool activate(const ViewRect* pane) override;
	void deactivate() override;
	void update(float dt) override;

	// The view fades out before the time (seconds) is up.
	void fade_out(float time);

	bool fading;
	float duration;
	float elapsed;
};

#endif // LANCER_SPACE_STATICDOCKINGCAMERA_H
