#pragma once

#ifndef LANCER_SPACE_HUDCAMERA_H
#define LANCER_SPACE_HUDCAMERA_H

#include <x86math/3dMath.h>

#include "Interface/Event.h"
#include "space/GameCamera.h"

/*
 * space/HUDCamera.h
 *
 * The camera of space with the HUD (space/HUDCamera.cpp): while it is the
 * view the cockpit's keys and the HUD are on, the HUD gets the key commands
 * first and is drawn over the scene, and the view shakes with the hits on
 * the player's ship and its jump. The cockpit's cameras derive from it
 * (space/Cockpit.h) and shake their view through shake.
 */

class HUDCamera : public GameCamera, public Event::Handler
{
public:
	HUDCamera();

	// GameCamera
	const char* get_name() override;
	void set_target(IObjRW* object) override;
	void set_view_pane(const ViewRect* pane) override;
	bool is_finished() override
	{
		return target.get() == nullptr;
	}
	bool activate(const ViewRect* pane) override;
	void deactivate() override;
	void update(float dt) override;
	int filter_key_command(ShipKeyCommand* command) override;
	int handle_key_event(const int* event) override;
	void render(unsigned int flags, unsigned int unknown) override;
	int get_view_mode() override
	{
		return 2;
	}

	// Event::Handler: the keys of the cockpit.
	bool handle(int event) override;

	// The shake fades; the hits on the ship and its jump set it.
	void update_shake();

	// The view's orientation shaken.
	void shake(Matrix& orientation);

	bool unknownFC;						// the cockpit's cameras clear it
	bool unknownFD;
	bool unknownFE;
};

// How far the view shakes at most, in radians (space/space.cpp sets it too).
extern float cameraShake;

#endif // LANCER_SPACE_HUDCAMERA_H
