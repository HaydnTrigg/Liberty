#include <DACOM.h>
#include <math.h>

#include <RendComp/View2D.h>		// ViewRect

#include "FLCameraProxy.h"

/*
 * FLCameraProxy.cpp
 *
 * flmaterials.dll - the camera of FLAppearance's backdrop and star sphere
 * draws.
 */

void FLCameraProxy::begin(ICamera* new_camera, bool planes, bool own, IRenderPipeline8B* render_pipeline)
{
	camera = new_camera;
	own_planes = planes;
	own_transform = own;

	if (own_planes)
	{
		render_pipeline->set_perspective(get_fovy(), get_aspect(), get_znear(), get_zfar());

		// The side planes through the edges of the pane.
		const ViewRect* pane = camera->get_pane();
		const float half_width = (pane->x1 - pane->x0) * 0.5f;
		const float tan_x = half_width / get_hpc();
		const float tan_y = tan_x / get_aspect();
		side_plane.set(1.0f, 0.0f, tan_x);
		side_plane.normalize();
		top_plane.set(0.0f, 1.0f, tan_y);
		top_plane.normalize();
	}

	if (own_transform)
	{
		transform = Transform(new_camera->get_orientation(), Vector(0.0f, 0.0f, 0.0f));
		inverse_transform = transform.get_inverse();
	}
}

void FLCameraProxy::end(IRenderPipeline8B* render_pipeline)
{
	if (own_planes)
	{
		own_planes = false;
		render_pipeline->set_perspective(get_fovy(), get_aspect(), get_znear(), get_zfar());
	}
	own_transform = false;
	camera = nullptr;
}

//--------------------------------------------------------------------------//
// ICamera
//--------------------------------------------------------------------------//

const Vector& FLCameraProxy::get_position(void) const
{
	return own_transform ? transform.translation : camera->get_position();
}

const Matrix& FLCameraProxy::get_orientation(void) const
{
	return own_transform ? transform : camera->get_orientation();
}

const Transform& FLCameraProxy::get_inverse_transform(void) const
{
	return own_transform ? inverse_transform : camera->get_inverse_transform();
}

const ViewRect* FLCameraProxy::get_pane(void) const
{
	return camera->get_pane();
}

SINGLE FLCameraProxy::get_fovx(void) const
{
	return camera->get_fovx();
}

SINGLE FLCameraProxy::get_fovy(void) const
{
	return camera->get_fovy();
}

SINGLE FLCameraProxy::get_znear(void) const
{
	return own_planes ? CAMERA_PROXY_ZNEAR : camera->get_znear();
}

SINGLE FLCameraProxy::get_zfar(void) const
{
	return own_planes ? CAMERA_PROXY_ZFAR : camera->get_zfar();
}

SINGLE FLCameraProxy::get_aspect(void) const
{
	return camera->get_aspect();
}

// The projection constants of the camera's planes, scaled by its near plane
// for the proxy's.
SINGLE FLCameraProxy::get_hpc(void) const
{
	const float hpc = camera->get_hpc();
	return own_planes ? camera->get_znear() * hpc : hpc;
}

SINGLE FLCameraProxy::get_vpc(void) const
{
	const float vpc = camera->get_vpc();
	return own_planes ? camera->get_znear() * vpc : vpc;
}

bool FLCameraProxy::point_to_screen(float& screen_x, float& screen_y, float& depth, const Vector& world_vector) const
{
	return camera->point_to_screen(screen_x, screen_y, depth, world_vector);
}

float FLCameraProxy::screen_to_point(Vector& world_vector, float screen_x, float screen_y) const
{
	return camera->screen_to_point(world_vector, screen_x, screen_y);
}

/*
 * With planes of its own: a sphere in view space (looking down -z) against
 * the near and far planes and the side planes. Partly visible when it
 * crosses any of them.
 */
vis_state FLCameraProxy::object_visibility(const Vector& view_pos, float radius) const
{
	if (!own_planes)
	{
		return camera->object_visibility(view_pos, radius);
	}

	const float znear = get_znear();
	const float zfar = get_zfar();

	if (radius - znear < view_pos.z)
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

	float distance = fabsf(view_pos.x) * side_plane.x + side_plane.z * view_pos.z;
	if (distance > radius)
	{
		return VS_NOT_VISIBLE;
	}
	if (!(distance < -radius))
	{
		result = VS_PARTIALLY_VISIBLE;
	}

	distance = fabsf(view_pos.y) * top_plane.y + top_plane.z * view_pos.z;
	if (distance > radius)
	{
		return VS_NOT_VISIBLE;
	}
	if (!(distance < -radius))
	{
		return VS_PARTIALLY_VISIBLE;
	}

	return result;
}
