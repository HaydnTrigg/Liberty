#pragma once

#ifndef LANCER_SPACE_GATETUNNEL_H
#define LANCER_SPACE_GATETUNNEL_H

#include <vector>

#include <Common/ID_String.h>
#include <x86math/3dMath.h>

#include "cmn/ShapeDB.h"
#include "space/GameLit.h"

/*
 * space/GateTunnel.h
 *
 * The tunnel of a jump the player sees, one per [gate_tunnel] of the
 * tunnels' file: a tube along a random spline that the ship flies through,
 * textured in up to two layers, its colours and radii varying along it, lit
 * by a light of its own. The player's jump effect (space/JumpEffect.h) moves
 * it through the jump's states (0 - 3) and draws it. The members are named
 * after the file's keys where it has them.
 */

struct ICamera;
struct Ship;

// A [gate_tunnel]'s layer: a texture and how it is drawn.
struct GateTunnelLayer : public TextureRef
{
	Vector color;					// color (0 - 255 each; 0.5, 0.5, 0.5)
	float nearAlpha;				// near_alpha (1)
	float farAlpha;					// far_alpha (0)
	float radiusFactor;				// radius_factor (1)
	float uOffset;					// u_offset
	float vOffset;					// v_offset
	float du;						// du (0.09)
	float dv;						// dv (0.07)
	float vScale;					// v_scale (10)
};

// A cubic of a spline's span: c0 + c1 t + c2 t^2 + c3 t^3.
struct SplineSpan
{
	float evaluate(float t) const
	{
		return ((c3 * t + c2) * t + c1) * t + c0;
	}

	float c0;
	float c1;
	float c2;
	float c3;
};

// A spline's values and the spans between them.
struct SplineValues
{
	SplineValues();

	// The values (every stride-th), the spans.
	void set(int count, const float* from, int stride);

	// At t (0 - 1).
	float evaluate(float t);

	std::vector<float> values;
	std::vector<SplineSpan> spans;
};

// A natural cubic spline through evenly spaced values drawn at random between
// tMin and tMax.
struct GateTunnelSpline : public SplineValues
{
	GateTunnelSpline()
	{
		tMin = 0.0f;
		tMax = 1.0f;
	}

	// Count values drawn between min and max, the first zeroFirst and the
	// last zeroLast of them 0.
	void init(int count, float min, float max, int zeroFirst, int zeroLast);

	// The last keep values first, the rest drawn anew.
	float shift(int keep);

	float tMin;
	float tMax;
};

class GateTunnel
{
public:
	GateTunnel();
	virtual ~GateTunnel();

	// The jump's states (set_state).
	virtual void on_state0();		// no ship, nothing going on
	virtual void on_state1();		// the jump begins: the splines made anew, the light made
	virtual void on_state2();
	virtual void on_state3();		// its light let go

	void set_state(int state);
	void set_ship(Ship* ship);
	void update(float dt);
	void draw(ICamera* camera);
	void draw_layer(float a, float b, GateTunnelLayer* layer, int index);

	// The tube's frame at t (0 - 1).
	Transform frame_at(float t);

	// The centre line's splines made anew (keep 0) or moved on by keep values.
	void make_center_line(int keep);

	// The colour splines made anew (keep 0) or moved on.
	void make_colors(int keep);

	// The tube's centre line at t, in the transform.
	Vector point_at(float t)
	{
		return transform * Vector(centerX.evaluate(t), centerY.evaluate(t), centerZ.evaluate(t));
	}

	// Its light let go.
	void release_light()
	{
		if (light)
		{
			if (light->on)
			{
				light->disable();
			}
			light->release();
			light = nullptr;
		}
	}

	ID_String nickname;				// nickname
	int layerCount;					// the layers read
	GateTunnelLayer layers[2];		// [layer] (two at most)
	bool writeDepthBuffer;			// write_depth_buffer (true)
	int controlPoints;				// num_spline_control_points (11)
	float xRange;					// x_range
	float yRange;					// y_range
	float zRange;					// z_range
	float minRadius;				// min_radius (50)
	float maxRadius;				// max_radius (50)
	float farRadiusFactor;			// far_radius_factor (1)
	float minSpeed;					// min_speed
	float maxSpeed;					// max_speed
	float timeToMaxSpeed;			// time_to_max_speed (8)
	float tSteps;					// num_t_steps (200)
	float sSteps;					// num_s_steps (12)
	float minRotation;				// min_rotation (-pi)
	float maxRotation;				// max_rotation (pi)
	Vector minRGB;					// min_rgb
	Vector maxRGB;					// max_rgb
	GateTunnelSpline centerX;		// the centre line
	GateTunnelSpline centerY;
	GateTunnelSpline centerZ;
	GateTunnelSpline radius;		// min_radius - max_radius
	GateTunnelSpline rotation;		// min_rotation - max_rotation
	GateTunnelSpline intensity;		// the layers' intensity (0.5 - 1)
	GateTunnelSpline red;			// min_rgb - max_rgb
	GateTunnelSpline green;
	GateTunnelSpline blue;
	Transform transform;			// where it starts (the gate's jump_out_hp)
	Ship* ship;						// the ship jumping (set_ship)
	float time;						// in the tunnel (update)
	unsigned char unknown268[4];
	int span;						// the spline span the ship is in
	float progress;					// where the ship is along the splines (0 - 1)
	Vector shipPosition;			// where update puts the ship
	Matrix shipOrientation;			// and how it faces
	int state;						// set_state
	GameLight* light;				// null: none
	Vector lightDirection;			// its light's (0, 1, 0; drawn anew at each jump)
};

// The tunnel of the nickname (null: not loaded).
GateTunnel* GateTunnel_Get(const ID_String& name);

// The [gate_tunnel] sections of a file.
int GateTunnel_Load(const char* file);

// Every tunnel deleted.
void GateTunnel_Unload();

#endif // LANCER_SPACE_GATETUNNEL_H
