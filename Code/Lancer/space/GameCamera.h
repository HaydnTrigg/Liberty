#pragma once

#ifndef LANCER_SPACE_GAMECAMERA_H
#define LANCER_SPACE_GAMECAMERA_H

#include <Common/BaseWatcher.h>
#include <Common/IObjRW.h>
#include <x86math/3dMath.h>

#include "cmn/EngineCamera.h"

/*
 * space/GameCamera.h
 *
 * The game's camera in space (space/Gamecam.cpp); the HUD's, the cockpit's,
 * the script's, the static and the docking cameras derive from it. It keeps
 * the object it looks at and its own velocity, clears the background to a
 * colour, and draws the scene: the nebula it is in (its fog and colour),
 * the asteroid fields' cubes, the planet rings' pieces and the objects near
 * it go to the sorted draw lists of space/ZItem.h, which draw them in passes,
 * with the stars' effects and the background around them.
 *
 * Space holds its cameras by name (cameras.ini) and makes one the view:
 * activate when it becomes the view, deactivate when it stops, update each
 * frame, render to draw. The render components reach the cameras through
 * ICamera (EngineCamera).
 */

struct INebula;
struct ShipKeyCommand;

class GameCamera : public EngineCamera
{
public:
	GameCamera();

	// EngineCamera: the camera's velocity; fovx / fovy are kept in fov.
	Vector get_look_pos() const override;
	bool set_parameter(const char* name, const char* value) override;

	// The stars' effects drawn (both passes).
	virtual void draw_stars();

	// The camera's class name (cameras.ini).
	virtual const char* get_name();

	// The object it looks at.
	virtual void set_target(IObjRW* object);

	// Its pane on the screen; the letterbox refreshed.
	virtual void set_view_pane(const ViewRect* pane);

	// The view is done (the death view's time is up, the script ended).
	virtual bool is_finished()
	{
		return false;
	}

	// It becomes the view, with the pane / it stops being the view.
	virtual bool activate(const ViewRect* pane);
	virtual void deactivate();

	// Each frame: its velocity.
	virtual void update(float dt);

	// A command of the keys, before the ship gets it (1: taken).
	virtual int filter_key_command(ShipKeyCommand* command)
	{
		return 0;
	}

	// A key event (true: taken).
	virtual int handle_key_event(const int* event)
	{
		return 0;
	}

	// The scene drawn.
	virtual void render(unsigned int flags, unsigned int unknown);

	// The sound's view mode while it is the view (Sound_SetViewMode: 1
	// outside, 2 the cockpit, 3 a cut scene).
	virtual int get_view_mode();

	// (space/space.cpp) the letterbox, the clear, the viewport.
	void setup();

	// The background cleared to the colour, the depth buffer cleared.
	void clear();

	// The nebula the camera is in found, the nebulae drawn.
	void find_nebulae();

	// The asteroid fields' cubes and the planet rings' pieces into the draw
	// lists.
	void find_asteroid_fields();
	void find_planet_rings();

	// The stars' effects, first and second pass (the cockpit draws them
	// around itself).
	void draw_stars_first();
	void draw_stars_second();

	// The background cleared to a colour.
	void set_clear_color(unsigned char red, unsigned char green, unsigned char blue)
	{
		clearColor = true;
		clearRed = red;
		clearGreen = green;
		clearBlue = blue;
	}

	Watcher<IObjRW> target;				// the object it looks at
	float fov;							// the field of view (35; render restores it)
	unsigned int unknownCC;
	Vector lastPosition;				// the position of the last frame
	Vector velocity;
	bool clearColor : 1;				// the background is cleared to the colour
	bool clearDepth : 1;				// the depth buffer is cleared
	unsigned char clearRed;
	unsigned char clearGreen;
	unsigned char clearBlue;
	unsigned int unknownEC;
	unsigned int unknownF0;
	bool unknownF4;
	bool unknownF5;
	bool unknownF6;
};

// Where the camera is (cameraNebulaState).
enum NebulaState
{
	NEBULA_NONE = 0,					// outside every nebula
	NEBULA_NEAR = 1,					// near one
	NEBULA_INSIDE = 2,					// inside it
};

// The nebula the camera is in or near (find_nebulae), the square of its fade
// distance, and where the camera is (NebulaState).
extern INebula* cameraNebula;
extern float cameraNebulaFadeSq;
extern int cameraNebulaState;

#endif // LANCER_SPACE_GAMECAMERA_H
