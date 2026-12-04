#pragma once

#ifndef LANCER_CMN_ENGINECAMERA_H
#define LANCER_CMN_ENGINECAMERA_H

#include <RendComp/ICamera.h>
#include <RendComp/View2D.h>
#include <x86math/3dMath.h>

/*
 * cmn/EngineCamera.h
 *
 * EngineCamera, the game's implementation of the engine's camera interface
 * ICamera (<RendComp/ICamera.h>): a place in the world, a field of view, the
 * clip planes and the pane on the screen, with the projection constants and
 * the side planes of the view volume worked out from them. The game's cameras
 * derive from it (GameCamera, HUDCamera, the cockpit's camera ...); the
 * interface, the HUD and the neural net keep EngineCamera members.
 *
 * The render components (rendcomp.dll, deformable2.dll, alchemy.dll) call it
 * through ICamera, so its layout and the ICamera slots are the interface's.
 * It has no interfaces and no reference counting. The destructor is not
 * virtual (ICamera has none).
 *
 * The camera data of the game: the far clip of space, the distance at which
 * space objects fade, the clip planes of the cockpit and the interface, and
 * the current camera. (The interface's camera, interfaceCamera, is
 * Interface/Win3D.h's.)
 */

struct EngineCamera : public ICamera
{
	EngineCamera();

	// IDAComponent
	DEFMETHOD(QueryInterface)(const C8* interface_name, void** instance) override
	{
		*instance = nullptr;
		return GR_GENERIC;
	}

	DEFMETHOD_(U32, AddRef)() override
	{
		return 1;
	}

	DEFMETHOD_(U32, Release)() override
	{
		return 1;
	}

	// ICamera
	DEFMETHOD_(const Vector&, get_position)() const override
	{
		return transform.translation;
	}

	DEFMETHOD_(const Matrix&, get_orientation)() const override
	{
		return transform;
	}

	DEFMETHOD_(const ViewRect*, get_pane)() const override
	{
		return &pane;
	}

	DEFMETHOD_(SINGLE, get_fovx)() const override
	{
		return fovx;
	}

	DEFMETHOD_(SINGLE, get_fovy)() const override
	{
		return fovy;
	}

	DEFMETHOD_(SINGLE, get_znear)() const override
	{
		return znear;
	}

	DEFMETHOD_(SINGLE, get_zfar)() const override
	{
		return zfar;
	}

	DEFMETHOD_(SINGLE, get_aspect)() const override
	{
		return aspect;
	}

	DEFMETHOD_(SINGLE, get_hpc)() const override
	{
		return hpc / znear;
	}

	DEFMETHOD_(SINGLE, get_vpc)() const override
	{
		return vpc / znear;
	}

	// False if the point is not in front of the near plane.
	DEFMETHOD_(bool, point_to_screen)(float& screen_x, float& screen_y, float& depth, const Vector& world_vector) const override;
	// The point of the near plane under the screen position, in the world;
	// its depth (znear). (The shipped camera returned nothing; the interface
	// returns a value.)
	DEFMETHOD_(float, screen_to_point)(Vector& world_vector, float screen_x, float screen_y) const override;
	// A sphere in view space against the view volume.
	DEFMETHOD_(vis_state, object_visibility)(const Vector& view_pos, float radius) const override;

	// World to view, rebuilt when the camera has moved.
	DEFMETHOD_(const Transform&, get_inverse_transform)() const override
	{
		if (dirty)
		{
			inverse = transform.get_inverse();
			dirty = false;
		}
		return inverse;
	}

	// EngineCamera's own
	// point_to_screen into a Vector (x, y, depth).
	virtual bool vector_to_screen(Vector& screen, const Vector& world_vector) const;
	// The point the camera looks at (none here: zero).
	virtual Vector get_look_pos() const;
	// A camera value of an ini file: fovx / fovy (full angles), znear, zfar;
	// false for another name.
	virtual bool set_parameter(const char* name, const char* value);

	// Half angles in degrees; the other angle follows the aspect.
	void set_fovx(float fovx);
	void set_fovy(float fovy);
	// The side planes and the projection constants for the tangents of the
	// half angles.
	void update_frustum(float tan_x, float tan_y);
	void set_clip(float znear, float zfar);
	// The pane on the screen ('param' is not used).
	void set_pane(const ViewRect& pane, bool param);
	// The same as set_pane; true.
	bool set_viewport(const ViewRect& pane);

	// A pixel of the pane as the point of the near plane it shows, in view
	// space.
	Vector screen_to_view(float x, float y) const
	{
		Vector result;
		result.x = (x - center_x) * znear / hpc;
		result.y = (y - center_y) * znear / vpc;
		result.z = -znear;
		return result;
	}

	// The camera's place in the world; the inverse is rebuilt at its next
	// use.
	void set_transform(const Transform& t)
	{
		dirty = true;
		transform = t;
	}

	Transform transform;				// the camera in the world (orientation, position)
	mutable bool dirty;					// inverse must be rebuilt
	mutable Transform inverse;			// world to view
	float center_x;						// the pane's centre, pixels
	float center_y;
	float half_width;					// half the pane's size, pixels
	float half_height;
	float hpc;							// pixels per unit at distance 1: half_width / tan(fovx)
	float vpc;							// -(half_height / tan(fovy))
	Vector right;						// the normal of the right side plane, view space (unit)
	Vector top;							// the normal of the top side plane
	float fovx;							// half angles, degrees
	float fovy;
	float aspect;						// width / height
	float znear;
	float zfar;
	ViewRect pane;						// the screen rectangle (inclusive corners)
	bool cut;							// the view has cut (space/Gamecam.cpp): the rocks and clouds are placed again
};

// The constructor's far clip, the clip of space (250000).
extern float cameraMaxZFar;
// The distance at which space objects are gone, and at which they start to
// fade (1000 less); 21000 / 20000 by default.
extern float cameraFarDistance;
extern float cameraFadeDistance;

// The clip planes of the cockpit and of the interface.
inline constexpr float cockpitZNear = 0.05f;
inline constexpr float cockpitZFar = 500.0f;
inline constexpr float interfaceZNear = 0.1f;
inline constexpr float interfaceZFar = 1000.0f;

ICamera* GetCurrentCamera();
void SetCurrentCamera(ICamera* camera);
// The far / fade distances back to their defaults.
void ResetCameraFarDistance();
// The far distance (at least 1000); the fade distance 1000 less.
void SetCameraFarDistance(float distance);

#endif // LANCER_CMN_ENGINECAMERA_H
