#pragma once

#ifndef LANCER_SPACE_COCKPIT_H
#define LANCER_SPACE_COCKPIT_H

#include <x86math/3dMath.h>

#include "cmn/ObjectHandle.h"
#include "space/HUDCamera.h"

/*
 * space/Cockpit.h
 *
 * The cameras of the player's views of space (space/Cockpit.cpp): from the
 * cockpit, from behind the ship (the third person's view, with its turn and
 * look-ahead from the ship's camera_* values), from the gun turret and the
 * view behind the ship. Each reads its file (load) and computes its view
 * from the ship it looks at each frame.
 */

// The view from the cockpit: the cockpit's model drawn around the camera, the
// view swaying with the ship's acceleration.
class FirstPersonCamera : public HUDCamera
{
public:
	FirstPersonCamera();

	// GameCamera: no stars' effects from the cockpit.
	void draw_stars() override
	{
	}

	const char* get_name() override
	{
		return "FirstPerson";
	}

	void set_target(IObjRW* object) override;
	bool activate(const ViewRect* pane) override;
	void deactivate() override;
	void update(float dt) override;
	int filter_key_command(ShipKeyCommand* command) override;
	void render(unsigned int flags, unsigned int unknown) override;

	// Event::Handler
	bool handle(int event) override;

	void load(const char* file);
	void release_cockpit();

	Vector cockpitPosition;				// the ship's HpCockpit (0, 0, -4 without one)
	Matrix cockpitOrientation;
	Vector cameraPosition;				// the cockpit model's camera part ("cam")
	Matrix cameraOrientation;
	Vector eyePosition;					// the view's place in space
	Matrix unknown16C;					// (identity)
	ObjectHandle cockpit;				// the cockpit's model
	bool setCameraMode;					// the ship's behaviour told of the cockpit's view at the next update
};

// The view from behind the ship.
class ThirdPersonCamera : public HUDCamera
{
public:
	ThirdPersonCamera();

	const char* get_name() override;
	void set_target(IObjRW* object) override;
	bool activate(const ViewRect* pane) override;
	void deactivate() override;
	void update(float dt) override;
	int filter_key_command(ShipKeyCommand* command) override;
	void render(unsigned int flags, unsigned int unknown) override;

	// Event::Handler (and the key 0x3F: the level camera switched)
	bool handle(int event) override;

	void load(const char* file);
	void release_cockpit();

	// Its view this frame ('reset': from the start); false: none.
	bool compute_view(Transform& view, float dt, bool reset);

	Vector cockpitPosition;				// the ship's HpCockpit (0, 0, -4 without one)
	Matrix cockpitOrientation;
	Vector eyePosition;					// the view's place (set_target)
	bool levelCamera;					// the behaviour manager's level camera (true; key 0x3F)
	Vector offset;						// a ship's camera_offset (0, 7, 60)
	Vector extraOffset;					// added to the offset (always zero)
	Matrix lastView;					// the view's orientation of the last frame
	Matrix unknown17C;					// (set_target: the target's orientation; not read)
	Vector viewDirection;				// where the view looked, in the ship's frame (0, 0, -1)
	float angularSpeed;					// the view's turn speed of the last frame
	Matrix targetOrientation;			// (set_target: the target's orientation)
	float angularAcceleration;			// camera_angular_acceleration (pi / 64)
	float angularSlerpMultiplier;		// camera_angular_slerp_multiplier (2)
	float horizontalTurnAngle;			// camera_horizontal_turn_angle (0.2)
	float verticalTurnUpAngle;			// camera_vertical_turn_up_angle (0.1)
	float verticalTurnDownAngle;		// camera_vertical_turn_down_angle (0.2)
	float turnLookAheadSlerpAmount;		// camera_turn_look_ahead_slerp_amount (0.5)
	float lastSpeed;					// the ship's speed of the last frame
	float distancePerSpeed;				// how far the view hangs back per unit of speed (0.05)
	float catchUpRate;					// how fast the lagged speed catches up (40)
	float laggedSpeed;					// the speed the view follows
	float lag;							// how far the view hangs back for the lag
	float levelRate;					// how fast the view levels (2)
	Vector up;							// (0, 1, 0; set_target: the target's)
	float unknown210;
	bool viewKept;						// the view is kept this frame (update; cleared after)
};

// The gun turret's view: the mouse turns it once the left button has been
// held for a quarter of a second.
class TurretCamera : public HUDCamera
{
public:
	TurretCamera();

	const char* get_name() override;
	void set_target(IObjRW* object) override;
	bool activate(const ViewRect* pane) override;
	void deactivate() override;
	void update(float dt) override;
	int filter_key_command(ShipKeyCommand* command) override;
	void render(unsigned int flags, unsigned int unknown) override;

	// Event::Handler
	bool handle(int event) override;

	void load(const char* file);
	void release_cockpit();

	// Its view this frame ('reset': from the start); true: none.
	bool compute_view(Transform& view, float dt, bool reset);

	Vector offset;						// the turret file's tether (0, 5, 25)
	float viewYaw;						// the view's turn, brought to yaw / pitch at accel_speed
	float yaw;							// the turret's turn (0 - 2 pi)
	float viewPitch;
	float pitch;						// (-pi / 3 - pi / 3)
	float yawKey;						// the keys' turn while held (-keySpeed, 0, keySpeed)
	float pitchKey;
	float keySpeed;						// (0.75)
	float yawRotateSpeed;				// yaw_rotate_speed (2)
	float pitchRotateSpeed;				// pitch_rotate_speed (1.5)
	float accelSpeed;					// accel_speed (5)
	float buttonHeld;					// how long the left button has been held
};

// The view behind the ship.
class RearViewCamera : public HUDCamera
{
public:
	RearViewCamera();

	const char* get_name() override;
	bool activate(const ViewRect* pane) override;
	void deactivate() override;
	void update(float dt) override;
	int filter_key_command(ShipKeyCommand* command) override;
	void render(unsigned int flags, unsigned int unknown) override;

	void load(const char* file);
	void release_cockpit();

	Vector offset;						// the view's place from the ship, turned with it (0, 5, 20)
};

#endif // LANCER_SPACE_COCKPIT_H
