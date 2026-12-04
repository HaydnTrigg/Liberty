#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <x86math/Transform.h>

#include "cmn/EngineCamera.h"

/*
 * cmn/EngineCamera.cpp
 *
 * The game's camera, the current camera (space sets it, the HUD reads it)
 * and the far distances the space cameras clip with (each system can set
 * its own).
 */

static ICamera* currentCamera = nullptr;

static const float cameraDefaultZNear = 3.0f;
float cameraMaxZFar = 250000.0f;

// Space objects fade over the last 1000 units before the far distance.
static const float CAMERA_FADE_RANGE = 1000.0f;
static const float CAMERA_FADE_DISTANCE = 20000.0f;

float cameraFarDistance = CAMERA_FADE_DISTANCE + CAMERA_FADE_RANGE;
float cameraFadeDistance = CAMERA_FADE_DISTANCE;

ICamera* GetCurrentCamera()
{
	return currentCamera;
}

void SetCurrentCamera(ICamera* camera)
{
	currentCamera = camera;
}

// A 640 x 480 view (the pane itself is not set), 70 degrees wide.
EngineCamera::EngineCamera()
{
	transform.set_identity();
	dirty = true;
	cut = false;
	aspect = 4.0f / 3.0f;
	set_clip(cameraDefaultZNear, cameraMaxZFar);
	half_width = 320.0f;
	half_height = 240.0f;
	set_fovx(35.0f);
}

bool EngineCamera::vector_to_screen(Vector& screen, const Vector& world_vector) const
{
	return point_to_screen(screen.x, screen.y, screen.z, world_vector);
}

float EngineCamera::screen_to_point(Vector& world_vector, float screen_x, float screen_y) const
{
	Vector v;
	v.x = znear / hpc * (screen_x - center_x);
	v.y = znear / vpc * (screen_y - center_y);
	v.z = -znear;
	world_vector = Matrix(transform) * v;
	return znear;
}

Vector EngineCamera::get_look_pos() const
{
	return Vector(0.0f, 0.0f, 0.0f);
}

bool EngineCamera::set_parameter(const char* name, const char* value)
{
	if (_stricmp(name, "fovx") == 0)
	{
		set_fovx(static_cast<float>(atof(value) * 0.5));
	}
	else if (_stricmp(name, "fovy") == 0)
	{
		set_fovy(static_cast<float>(atof(value) * 0.5));
	}
	else if (_stricmp(name, "znear") == 0)
	{
		znear = static_cast<float>(atof(value));
	}
	else if (_stricmp(name, "zfar") == 0)
	{
		zfar = static_cast<float>(atof(value));
	}
	else
	{
		return false;
	}
	return true;
}

void EngineCamera::update_frustum(float tan_x, float tan_y)
{
	right.set(1.0f, 0.0f, tan_x);
	right.normalize();
	if (tan_x > 0.0f)
	{
		hpc = half_width / tan_x;
	}

	top.set(0.0f, 1.0f, tan_y);
	top.normalize();
	if (tan_y > 0.0f)
	{
		vpc = -(half_height / tan_y);
	}
}

void EngineCamera::set_fovx(float _fovx)
{
	fovx = _fovx;

	const float tx = static_cast<float>(tan(fovx * MUL_DEG_TO_RAD));
	const float ty = tx / aspect;
	fovy = static_cast<float>(atan(ty) * (180.0 / PI));

	update_frustum(tx, ty);
}

void EngineCamera::set_fovy(float _fovy)
{
	fovy = _fovy;

	const float ty = static_cast<float>(tan(fovy * MUL_DEG_TO_RAD));
	const float tx = ty * aspect;
	fovx = static_cast<float>(atan(tx) * (180.0 / PI));

	update_frustum(tx, ty);
}

void EngineCamera::set_clip(float _znear, float _zfar)
{
	znear = _znear;
	zfar = _zfar;
}

void EngineCamera::set_pane(const ViewRect& _pane, bool)
{
	set_viewport(_pane);
}

bool EngineCamera::set_viewport(const ViewRect& _pane)
{
	pane = _pane;

	const float width = static_cast<float>(pane.x1 - pane.x0 + 1);
	const float height = static_cast<float>(pane.y1 - pane.y0 + 1);
	aspect = width / height;
	half_width = width * 0.5f;
	half_height = height * 0.5f;
	center_x = pane.x0 + half_width;
	center_y = pane.y0 + half_height;

	set_fovx(fovx);
	return true;
}

bool EngineCamera::point_to_screen(float& screen_x, float& screen_y, float& depth, const Vector& world_vector) const
{
	const Vector view = transform.inverse_rotate_translate(world_vector);
	if (view.z <= -znear)
	{
		const float w = -1.0f / view.z;
		screen_x = view.x * hpc * w + center_x;
		screen_y = view.y * vpc * w + center_y;
		depth = -view.z;
		return true;
	}
	return false;
}

vis_state EngineCamera::object_visibility(const Vector& view_pos, float radius) const
{
	vis_state result = VS_FULLY_VISIBLE;

	const float nearest = -view_pos.z - radius;
	const float farthest = radius - view_pos.z;
	if (farthest < znear)
	{
		return VS_NOT_VISIBLE;
	}
	if (nearest < znear)
	{
		result = VS_PARTIALLY_VISIBLE;
	}

	// The side planes (the view volume is symmetric).
	float d = fabsf(view_pos.x) * right.x + right.z * view_pos.z;
	if (d > radius)
	{
		return VS_NOT_VISIBLE;
	}
	if (d > -radius)
	{
		result = VS_PARTIALLY_VISIBLE;
	}

	d = fabsf(view_pos.y) * top.y + top.z * view_pos.z;
	if (d > radius)
	{
		return VS_NOT_VISIBLE;
	}
	if (d > -radius)
	{
		result = VS_PARTIALLY_VISIBLE;
	}

	if (nearest > zfar)
	{
		return VS_NOT_VISIBLE;
	}
	if (farthest > zfar)
	{
		result = VS_PARTIALLY_VISIBLE;
	}

	return result;
}

void ResetCameraFarDistance()
{
	cameraFadeDistance = CAMERA_FADE_DISTANCE;
	cameraFarDistance = CAMERA_FADE_DISTANCE + CAMERA_FADE_RANGE;
}

void SetCameraFarDistance(float distance)
{
	if (distance <= CAMERA_FADE_RANGE)
	{
		distance = CAMERA_FADE_RANGE;
	}
	cameraFarDistance = distance;
	cameraFadeDistance = distance - CAMERA_FADE_RANGE;
}
