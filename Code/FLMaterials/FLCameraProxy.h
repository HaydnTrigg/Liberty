#pragma once

#ifndef FLCAMERAPROXY_H
#define FLCAMERAPROXY_H

#include <DACOM.h>
#include <RendComp/ICamera.h>
#include <RP9/RenderPipeline.h>
#include <x86math/3dMath.h>

/*
 * FLCameraProxy.h
 *
 * The camera FLAppearance draws the backdrop and the star sphere through. It
 * stands in for the camera it is given (begin) and answers for it, except
 * that it can have planes of its own (near 1, far 200000, with the side
 * planes of the camera's field of view) and a transform of its own (the
 * camera's orientation at the origin).
 *
 * Made as DAComponent<FLCameraProxy>.
 */

// The planes the proxy has of its own.
#define CAMERA_PROXY_ZNEAR		1.0f
#define CAMERA_PROXY_ZFAR		200000.0f

struct FLCameraProxy : public ICamera
{
	BEGIN_DACOM_MAP_INBOUND(FLCameraProxy)
	DACOM_INTERFACE_ENTRY2(DACOM_MAKE_IID("ICamera"), ICamera)
	END_DACOM_MAP()

	// Stands in for the camera, with planes and / or a transform of its own.
	// The perspective of the render pipeline is set for the proxy's planes.
	void begin(ICamera* new_camera, bool planes, bool transform, IRenderPipeline8B* render_pipeline);

	// Back to no camera; the camera's own perspective back in the render
	// pipeline when the proxy had planes of its own.
	void end(IRenderPipeline8B* render_pipeline);

	// *** ICamera methods ***

	DEFMETHOD_(const Vector&, get_position)(void) const override;
	DEFMETHOD_(const Matrix&, get_orientation)(void) const override;
	DEFMETHOD_(const ViewRect*, get_pane)(void) const override;
	DEFMETHOD_(SINGLE, get_fovx)(void) const override;
	DEFMETHOD_(SINGLE, get_fovy)(void) const override;
	DEFMETHOD_(SINGLE, get_znear)(void) const override;
	DEFMETHOD_(SINGLE, get_zfar)(void) const override;
	DEFMETHOD_(SINGLE, get_aspect)(void) const override;
	DEFMETHOD_(SINGLE, get_hpc)(void) const override;
	DEFMETHOD_(SINGLE, get_vpc)(void) const override;
	DEFMETHOD_(bool, point_to_screen)(float& screen_x, float& screen_y, float& depth, const Vector& world_vector) const override;
	DEFMETHOD_(float, screen_to_point)(Vector& world_vector, float screen_x, float screen_y) const override;
	DEFMETHOD_(vis_state, object_visibility)(const Vector& view_pos, float radius) const override;
	DEFMETHOD_(const Transform&, get_inverse_transform)(void) const override;

protected:

	ICamera*	camera = nullptr;			// the camera stood in for
	bool		own_planes = false;
	bool		own_transform = false;
	Transform	transform;					// the camera's orientation at the origin
	Transform	inverse_transform;
	Vector		side_plane;					// the unit normal of the side planes (x and z; x mirrored)
	Vector		top_plane;					// the unit normal of the top and bottom planes (y and z; y mirrored)
};

#endif // FLCAMERAPROXY_H
