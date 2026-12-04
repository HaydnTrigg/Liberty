#pragma once

#ifndef LANCER_GF_ROOMBUTTON_H
#define LANCER_GF_ROOMBUTTON_H

/*
 * gf/RoomButton.h
 *
 * The buttons of a room's hotspots (gf/RoomVendorButtons.cpp):
 * RoomObject::create_buttons makes one for each hotspot of the room data
 * (Common's RoomButtonInfo) by its type, and activates the ones of a location
 * when the NavBar's entry is clicked. The defaults do nothing.
 */

// Types 5 and 6.
class RoomButton
{
public:
	virtual ~RoomButton()
	{
	}

	// The hotspot was clicked.
	virtual void activate()
	{
	}

	// The frame's time step.
	virtual void update(float dt)
	{
	}

	void set(unsigned int location, int type);

	unsigned int location = 0;			// where the hotspot leads (the location id of the base and the hotspot's room; 0: none)
	int type = 0;						// the hotspot's type (RoomButtonInfo)
};

// Type 1: the exit door - fades out, then goes to the location
// (LaunchButton: launches the player's ship).
class ExitDoorButton : public RoomButton
{
public:
	// Starts the fade out.
	void activate() override;
	void update(float dt) override;

	int state = 0;						// 0 idle, 1 fading out, 2 faded out
	int launch = 0;						// 1: LaunchButton
	float time;							// since the fade out began
};

// Type 4: the launch.
class LaunchButton : public ExitDoorButton
{
public:
	LaunchButton()
	{
		launch = 1;
	}
};

// Type 2: the news (the NN_News window).
class NewsVendorButton : public RoomButton
{
public:
	// Closes the window if it is open.
	~NewsVendorButton() override;

	// Opens the window (again).
	void activate() override;
};

// Type 3: the mission vendor (the NN_MissionVendor window).
class MissionVendorButton : public RoomButton
{
public:
	// Closes the window if it is open.
	~MissionVendorButton() override;

	void activate() override;
};

#endif // LANCER_GF_ROOMBUTTON_H
