#pragma once

#ifndef LANCER_SUPT_BASECAMERA_H
#define LANCER_SUPT_BASECAMERA_H

#include <math.h>

#include <Common/Csys.h>
#include <Common/Rect.h>
#include <DACOM/TComponent.h>
#include <RendComp/ICamera.h>
#include <RendComp/View2D.h>
#include <x86math/3dMath.h>

/*
 * supt/BaseCamera.h
 *
 * The camera of the bases' rooms and of the intro (supt/LightsCamera.cpp): a
 * DACOM ICamera of the game's own with a pane of the screen, a field of view,
 * the clip planes and a world transform. The rooms make one for the screen
 * (BaseCamera_CreateDefault) and set it from the room data's cameras and the
 * scripts' camera entities; the letterbox (cmn/Letterbox) sets its pane.
 *
 * __baseCameraImpl is the projection: the ICamera slots that do not depend on
 * the transform, the visibility test and the conversions between the screen
 * and the world. BaseCamera adds DAComponent's reference count and the
 * transform with four slots of its own. rendcomp.dll draws through the
 * ICamera slots, so their order and the layout up to the transform are the
 * interface's. Angles are half the field of view, in degrees.
 */

struct __baseCameraImpl : public ICamera
{
	BEGIN_DACOM_MAP_INBOUND(__baseCameraImpl)
	DACOM_INTERFACE_ENTRY2(DACOM_MAKE_IID("ICamera"), __baseCameraImpl)
	END_DACOM_MAP()

	// The pane (default 640 x 480) and the projection for it: 90 degrees wide,
	// 4 : 3, clip planes 1 and 100000.
	void init(const ViewRect* p)
	{
		vpc = 1.0f;
		hpc = -1.0f;
		znear = 1.0f;
		zfar = 100000.0f;
		aspect = 4.0f / 3.0f;
		tan_x = 1.0f;
		tan_y = 0.75f;
		if (p != nullptr)
		{
			pane = *p;
		}
		else
		{
			pane.x0 = 0;
			pane.y0 = 0;
			pane.x1 = 639;
			pane.y1 = 479;
		}
		const float width = static_cast<float>(pane.x1 - pane.x0);
		const float height = static_cast<float>(pane.y1 - pane.y0);
		half_width = width * 0.5f;
		half_height = height * 0.5f;
		hpc = half_width / tan_x;
		vpc = half_height / -tan_y;
		update_x();
		update_y();
	}

	virtual const ViewRect* DACOM_API get_pane() const override
	{
		return &pane;
	}

	virtual SINGLE DACOM_API get_fovx() const override
	{
		return fovx;
	}

	virtual SINGLE DACOM_API get_fovy() const override
	{
		return fovy;
	}

	virtual SINGLE DACOM_API get_znear() const override
	{
		return znear;
	}

	virtual SINGLE DACOM_API get_zfar() const override
	{
		return zfar;
	}

	virtual SINGLE DACOM_API get_aspect() const override
	{
		return aspect;
	}

	virtual SINGLE DACOM_API get_hpc() const override
	{
		return hpc / znear;
	}

	virtual SINGLE DACOM_API get_vpc() const override
	{
		return vpc / znear;
	}

	// The horizontal angle, the right side plane and the scale for tan_x.
	void update_x()
	{
		fovx = static_cast<float>(atan(tan_x) * (180.0 / PI));
		right.set(1.0f, 0.0f, tan_x);
		right.normalize();
		hpc = half_width / tan_x;
	}

	// The vertical angle, the top side plane and the scale for tan_y.
	void update_y()
	{
		fovy = static_cast<float>(atan(tan_y) * (180.0 / PI));
		top.set(0.0f, 1.0f, tan_y);
		top.normalize();
		vpc = -(half_height / tan_y);
	}

	// A sphere in view space against the view volume; sub-pixel when it covers
	// less than a pixel.
	virtual vis_state DACOM_API object_visibility(const Vector& view_pos, float radius) const override
	{
		if (view_pos.z > radius - znear)
		{
			return VS_NOT_VISIBLE;
		}

		vis_state result = VS_FULLY_VISIBLE;
		const float nearest = radius + view_pos.z;
		if (!(nearest < -znear))
		{
			result = VS_PARTIALLY_VISIBLE;
		}
		if (nearest < -zfar)
		{
			return VS_NOT_VISIBLE;
		}
		if (!(radius - zfar < view_pos.z))
		{
			result = VS_PARTIALLY_VISIBLE;
		}

		float d = fabsf(view_pos.x) * right.x + right.z * view_pos.z;
		if (d > radius)
		{
			return VS_NOT_VISIBLE;
		}
		if (!(d < -radius))
		{
			result = VS_PARTIALLY_VISIBLE;
		}

		d = fabsf(view_pos.y) * top.y + top.z * view_pos.z;
		if (d > radius)
		{
			return VS_NOT_VISIBLE;
		}
		if (!(d < -radius))
		{
			result = VS_PARTIALLY_VISIBLE;
		}

		if (fabs(view_pos.z) >= 0.0001)
		{
			const float s = -(radius / view_pos.z);
			if (vpc * hpc * s * s * -PI < 1.0f)
			{
				return VS_SUB_PIXEL;
			}
		}
		return result;
	}

	// False if the point is not in front of the near plane.
	virtual bool DACOM_API point_to_screen(float& screen_x, float& screen_y, float& depth, const Vector& world_vector) const override
	{
		const Vector view = transpose_mul(get_orientation(), world_vector - get_position());
		if (view.z <= -znear)
		{
			const float w = -1.0f / view.z;
			screen_x = view.x * hpc * w + pane.x0 + half_width;
			screen_y = view.y * vpc * w + pane.y0 + half_height;
			depth = -view.z;
			return true;
		}
		return false;
	}

	// The direction under the screen position, scaled to the near plane: the
	// way from the camera to the point of the near plane there. Returns the
	// point's depth (znear). (The shipped camera returned nothing; the
	// interface returns a value.)
	virtual float DACOM_API screen_to_point(Vector& world_vector, float screen_x, float screen_y) const override
	{
		const float x = (screen_x - (pane.x0 + half_width)) / hpc;
		const float y = (screen_y - (pane.y0 + half_height)) / vpc;
		const Matrix& orientation = get_orientation();
		world_vector = orientation.get_i() * x + orientation.get_j() * y - orientation.get_k();
		world_vector *= znear;
		return znear;
	}

	virtual ~__baseCameraImpl()
	{
	}

	// The tangent of half the horizontal angle; the aspect ratio follows.
	void set_tan_x(float t)
	{
		tan_x = t;
		update_x();
		aspect = tan_x / tan_y;
	}

	// The tangent of half the vertical angle; the aspect ratio follows.
	void set_tan_y(float t)
	{
		tan_y = t;
		update_y();
		aspect = tan_x / tan_y;
	}

	// The horizontal field of view (half the angle).
	void set_fovx(float fov)
	{
		set_tan_x(static_cast<float>(tan((fov + fov) * (PI / 360))));
	}

	// The vertical field of view (half the angle).
	void set_fovy(float fov)
	{
		set_tan_y(static_cast<float>(tan((fov + fov) * (PI / 360))));
	}

	// The horizontal field of view as the whole angle.
	void set_fovx_angle(float angle)
	{
		fovx = angle * 0.5f;
		set_tan_x(static_cast<float>(tan(fovx * MUL_DEG_TO_RAD)));
	}

	// The vertical field of view as the whole angle.
	void set_fovy_angle(float angle)
	{
		fovy = angle * 0.5f;
		set_tan_y(static_cast<float>(tan(fovy * MUL_DEG_TO_RAD)));
	}

	// The aspect ratio width : height; the vertical field of view follows.
	void set_aspect(int width, int height)
	{
		aspect = static_cast<float>(width) / height;
		tan_y = tan_x / aspect;
		update_y();
	}

	// The pane and the projection scales for it.
	void set_pane(const ViewRect& p)
	{
		pane = p;
		const float width = static_cast<float>(pane.x1 - pane.x0);
		const float height = static_cast<float>(pane.y1 - pane.y0);
		half_width = width * 0.5f;
		half_height = height * 0.5f;
		hpc = half_width / tan_x;
		vpc = -(half_height / tan_y);
	}

	// The horizontal field of view (half the angle) for the aspect ratio
	// width : height.
	void set_fov(float fov, int width, int height)
	{
		set_fovx(fov);
		set_aspect(width, height);
	}

	// The pane and the field of view for it.
	void set_view(const ViewRect& p, float fov, int width, int height)
	{
		set_pane(p);
		set_fov(fov, width, height);
	}

	ViewRect pane;						// the screen rectangle (inclusive corners)
	float fovx;							// half angles, degrees
	float fovy;
	float znear;
	float zfar;
	float tan_x;						// the tangents of the half angles
	float tan_y;
	float aspect;						// width / height
	float half_width;					// half the pane's size, pixels
	float half_height;
	float hpc;							// half_width / tan_x (get_hpc divides it by znear)
	float vpc;							// -(half_height / tan_y)
	Vector right;						// the normal of the right side plane, view space (unit)
	Vector top;							// the normal of the top side plane
};

// The camera made for a room: the projection with the world transform.
struct BaseCamera : public DAComponent<__baseCameraImpl>
{
	explicit BaseCamera(const ViewRect* pane)
	{
		init(pane);
	}

	virtual const Vector& DACOM_API get_position() const override
	{
		return transform.translation;
	}

	virtual const Matrix& DACOM_API get_orientation() const override
	{
		return transform;
	}

	virtual const Transform& DACOM_API get_inverse_transform() const override
	{
		inverse = transform.get_inverse();
		return inverse;
	}

	virtual const Transform& DACOM_API get_transform() const
	{
		return transform;
	}

	virtual void DACOM_API set_position(const Vector& position)
	{
		transform.translation = position;
	}

	virtual void DACOM_API set_orientation(const Matrix& orientation)
	{
		transform.set_orientation(orientation);
	}

	virtual void DACOM_API set_transform(const Transform& value)
	{
		transform = value;
	}

	// The near clip plane; the field of view is set again from its angles.
	void set_znear(float z)
	{
		znear = z;
		set_fovx(fovx);
		set_fovy(fovy);
	}

	void set_zfar(float z)
	{
		zfar = z;
	}

	// The projection made again from the angles.
	void update_fov()
	{
		set_fovx_angle(fovx * 2);
		set_fovy_angle(fovy * 2);
	}

	Transform transform;
	mutable Transform inverse;			// get_inverse_transform's result
};

// A camera at a frame for a pane of the screen: fov is half the horizontal
// angle (degrees), the vertical one follows from the pane's aspect ratio.
BaseCamera* BaseCamera_Create(const Csys& frame, Rect rect, float fov, float znear, float zfar);

// A camera for the whole screen at the origin, 70 degrees wide.
BaseCamera* BaseCamera_CreateDefault();

void BaseCamera_Destroy(BaseCamera* camera);

// Set from the room data's cameras and the scripts' camera entities
// (gf/ScriptCamera, gf/RoomControl). SetFov keeps the pane's aspect ratio.
void BaseCamera_SetPosition(BaseCamera* camera, const Vector& position);
void BaseCamera_SetOrientation(BaseCamera* camera, const Matrix& orientation);
void BaseCamera_SetTransform(BaseCamera* camera, const Transform& transform);
void BaseCamera_SetFov(BaseCamera* camera, float fov);
void BaseCamera_SetZNear(BaseCamera* camera, float znear);
void BaseCamera_SetZFar(BaseCamera* camera, float zfar);

#endif // LANCER_SUPT_BASECAMERA_H
