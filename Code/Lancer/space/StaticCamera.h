#pragma once

#ifndef LANCER_SPACE_STATICCAMERA_H
#define LANCER_SPACE_STATICCAMERA_H

#include "space/GameCamera.h"

/*
 * space/StaticCamera.h
 *
 * The static camera of space (space/StaticCamera.cpp): the cut scene views
 * the server places (Space_SetStaticCamera). While it is the view the
 * letterbox is on and the player's ship is invincible; the key event 15 goes
 * back to the player's view.
 */

class StaticCamera : public GameCamera
{
public:
	bool activate(const ViewRect* pane) override;
	void deactivate() override;
	int handle_key_event(const int* event) override;
};

#endif // LANCER_SPACE_STATICCAMERA_H
