#include "ThornUtil.h"

#include <float.h>
#include <math.h>
#include <string.h>

#include <algorithm>

/*
 * ThornUtil.cpp
 *
 * Two helpers shared by the script reader and the entity / event classes:
 * building an orientation matrix from a direction and the up / front axes of
 * a look-at, and turning the light properties of a script into a D3D light
 * description.
 */

#ifndef D3DLIGHT_RANGE_MAX
#define D3DLIGHT_RANGE_MAX		((float)sqrt(FLT_MAX))
#endif

void compute_orientation(Matrix& orientation, const Vector& direction, U32 front, U32 up, const Axis* scene_front, const Axis* scene_up)
{
	const Vector axes[6] =
	{
		Vector( 1,  0,  0),
		Vector( 0,  1,  0),
		Vector( 0,  0,  1),
		Vector(-1,  0,  0),
		Vector( 0, -1,  0),
		Vector( 0,  0, -1)
	};

	U32 front_index = kZAxis;
	U32 up_index = kYAxis;

	if (scene_up && (U32)*scene_up < K_AXIS_UNDEFINED)
	{
		up_index = *scene_up;

		if (scene_front && (U32)*scene_front < K_AXIS_UNDEFINED)
		{
			front_index = *scene_front;
		}
	}

	const Vector scene_side_dir = cross_product(axes[up_index], axes[front_index]);

	Vector front_dir = direction;
	front_dir.normalize();

	Vector up_dir = axes[up_index];
	Vector side_dir;

	if (front > kZAxis)
	{
		front_dir = -front_dir;
	}

	if (up > kZAxis)
	{
		up_dir = -up_dir;
	}

	if (fabs(dot_product(front_dir, up_dir)) > 0.99)
	{
		// the direction is (nearly) the up axis: use the side axis of the scene instead
		side_dir = scene_side_dir;

		up_dir = cross_product(front_dir, side_dir);
		up_dir.normalize();

		side_dir = cross_product(up_dir, front_dir);
		side_dir.normalize();
	}
	else
	{
		side_dir = cross_product(up_dir, front_dir);
		side_dir.normalize();

		up_dir = cross_product(front_dir, side_dir);
		up_dir.normalize();
	}

	bool have_i = false;
	bool have_j = false;
	bool have_k = false;

	switch (front)
	{
	case kXAxis:
	case kNXAxis:
		orientation.set_i(front_dir);
		have_i = true;
		break;

	case kYAxis:
	case kNYAxis:
		orientation.set_j(front_dir);
		have_j = true;
		break;

	case kZAxis:
	case kNZAxis:
		orientation.set_k(front_dir);
		have_k = true;
		break;
	}

	switch (up)
	{
	case kXAxis:
	case kNXAxis:
		orientation.set_i(up_dir);
		have_i = true;
		break;

	case kYAxis:
	case kNYAxis:
		orientation.set_j(up_dir);
		have_j = true;
		break;

	case kZAxis:
	case kNZAxis:
		orientation.set_k(up_dir);
		have_k = true;
		break;
	}

	// the third axis follows from the other two
	if (!have_i)
	{
		side_dir = cross_product(orientation.get_j(), orientation.get_k());
		side_dir.normalize();
		orientation.set_i(side_dir);
	}
	else if (!have_j)
	{
		side_dir = cross_product(orientation.get_k(), orientation.get_i());
		side_dir.normalize();
		orientation.set_j(side_dir);
	}
	else if (!have_k)
	{
		side_dir = cross_product(orientation.get_i(), orientation.get_j());
		side_dir.normalize();
		orientation.set_k(side_dir);
	}
}

void compute_d3d_light(const ThornLightProperties* props, D3DLIGHT8* light)
{
	if (props->infinite)
	{
		light->Type = D3DLIGHT_DIRECTIONAL;
	}
	else if (props->cutoff < 0.0f)
	{
		light->Type = D3DLIGHT_POINT;
		light->Theta = PI;
		light->Phi = PI;
	}
	else
	{
		light->Type = D3DLIGHT_SPOT;
		light->Theta = (std::min)(props->cutoff * MUL_DEG_TO_RAD, PI);
		light->Phi = (std::min)(light->Theta * 1.1f, PI);
	}

	light->Diffuse.r = props->color.r * (1.0f / 255);
	light->Diffuse.g = props->color.g * (1.0f / 255);
	light->Diffuse.b = props->color.b * (1.0f / 255);
	light->Diffuse.a = 1.0f;

	memset(&light->Specular, 0, sizeof(light->Specular));
	memset(&light->Ambient, 0, sizeof(light->Ambient));

	light->Falloff = 1.0f;

	if (props->range < 0.0001)
	{
		light->Attenuation1 = 0.0001f;
		light->Attenuation0 = 0;
		light->Attenuation2 = 0;
		light->Range = D3DLIGHT_RANGE_MAX;
	}
	else
	{
		light->Attenuation0 = 1.0f;
		light->Attenuation1 = 0;
		light->Attenuation2 = 1.0f / (props->range * props->range * 0.25f);
		light->Range = props->range * 2;
	}
}
