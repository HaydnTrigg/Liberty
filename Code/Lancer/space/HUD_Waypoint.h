#pragma once

#ifndef LANCER_SPACE_HUD_WAYPOINT_H
#define LANCER_SPACE_HUD_WAYPOINT_H

#include <Common/BaseWatcher.h>
#include <x86math/3dMath.h>

#include "Interface/WinControl.h"
#include "space/GameObject.h"
#include "space/HUDItem.h"

/*
 * space/HUD_Waypoint.h
 *
 * The HUD's waypoint (HUD.ini's [Waypoint]): a "waypoint" solar made at the
 * position of one of the player's waypoints or of a mission objective,
 * targeted, turning about its y axis and fading out as the player's ship
 * comes near; "objective reached" is said within 150, and the next of the
 * player's waypoints follows. space/HUD.cpp, space/HUD_ContactList.cpp,
 * space/Solar.cpp and nn/NN_Help.cpp use it through hudWaypoint.
 */

class INI_Reader;
struct ICamera;
struct Win3D;

class HUD_Waypoint : public HUDItem, public WinControl
{
public:
	HUD_Waypoint(INI_Reader& ini);
	~HUD_Waypoint() override;

	void render(ICamera* camera, float dt) override;		// each frame
	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;
	void update_disabled() override;

	// The waypoint's kind and index while it is the player's target (false:
	// none).
	bool get_waypoint(bool& player, int& index);

	// The waypoint set at the position: a "waypoint" solar made there and
	// targeted (the same waypoint again: targeted again).
	void set_waypoint(const Vector& position, bool player, int index, int number);

	// The targeted waypoint is within 2 of the position on each axis.
	bool is_at(const Vector& position);

	float get_fade();
	GameObject* get_object();				// the waypoint's solar
	bool is_targeted();

	// The waypoint's solar let go (it vanishes).
	void remove_object()
	{
		if (solar.get())
		{
			solar.get()->set_vanished(true);
			solar = nullptr;
		}
	}

	Watcher<GameObject> solar;				// the waypoint's solar
	int solarCount;							// numbers the solars' nicknames ("waypoint_target%d")
	float angle;							// the solar's turn about its y axis (degrees; 250 a second)
	bool player;							// one of the player's waypoints (else a mission objective)
	int index;								// its index among them
	float fade;								// 1; nearer than 100 down to 0 at 15
	bool reached;							// "objective reached" was said
	int number;								// the player's waypoint's number (-1: none)
	bool targeted;							// the player's target
};

// The waypoint (nullptr: no HUD).
extern HUD_Waypoint* hudWaypoint;

// The waypoints were cleared (nn/Player.cpp): the player's ship drops its
// target when it is the HUD's waypoint.
void HUDWaypoint_OnWaypointsCleared();

#endif // LANCER_SPACE_HUD_WAYPOINT_H
