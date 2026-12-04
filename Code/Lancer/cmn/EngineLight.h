#pragma once

#ifndef LANCER_CMN_ENGINELIGHT_H
#define LANCER_CMN_ENGINELIGHT_H

#include <windows.h>

#include <RP9/D3D8Compat.h>
#include <x86math/3dMath.h>

/*
 * cmn/EngineLight.h
 *
 * EngineLight, a light of the render pipeline as the game uses it: a
 * D3DLIGHT8 handed to the pipeline (its address is the light's handle) plus
 * what the game adds - the light's place in the world (the pipeline gets it
 * in its left-handed space, z negated, or in view space when the pipeline
 * wants view-space lights), a colour, and three optional curves of the graph
 * library (IGraph, cmn/GraphLibrary.h): the ambient contribution and the
 * colour over the distance, and the colour over time.
 *
 * The lights that are on in the device are kept in a list; update_all turns
 * on those that reach the viewer each frame. An ambient light is no light of
 * the pipeline: it adds to the pipeline's ambient colour. GameLight
 * (space/GameLit.h) and the head light derive from it; the HUD's comm window,
 * the interface's ship viewer, the cockpit, the nebulae and the base rooms
 * keep EngineLight members.
 */

struct ICamera;
struct IGraph;
struct RGB;
struct RGBA;

struct EngineLight
{
	// What the type member holds: the D3DLIGHTTYPE of the pipeline's light,
	// an ambient light, or none.
	enum
	{
		AMBIENT = -2,
		INVALID = -1,
		POINT = D3DLIGHT_POINT,
		SPOT = D3DLIGHT_SPOT,
		DIRECTIONAL = D3DLIGHT_DIRECTIONAL
	};

	EngineLight(int type);
	virtual ~EngineLight();
	// Adds the light to the pipeline (once).
	virtual bool enable();
	virtual void disable();

	// The lights on in the device.
	static void disable_all();
	static void update_all(EngineLight** lights, unsigned int count, ICamera* camera, const Vector* viewer);
	// The pipeline's ambient light.
	static void set_ambient(const RGB& color);
	// Red, green, blue.
	static void get_ambient(U8 color[3]);
	// AMBIENT, POINT, CONE (SPOT), DIRECTIONAL; INVALID for another name.
	static int type_from_name(const char* name);

	// Whether the light reaches the viewer (and is on in the device); an
	// ambient light adds its share to 'ambient'.
	bool update(ICamera* camera, const Vector* viewer, Vector* ambient);
	// The colour at a distance through the curves; true if it changed.
	bool get_color(float distance, Vector& color) const;
	bool illuminate(const Vector& point, Vector& direction, Vector& ambient, Vector& color) const;
	bool reaches(const Vector& point, float radius) const;
	// The direction towards the light (and the distance to it).
	Vector get_direction(const Vector* point, float* distance) const;
	// Adds the light's ambient share at a distance.
	void add_ambient_share(Vector& ambient, const Vector& color, float distance) const;

	void set_position(const Vector& position);
	void set_orientation(const Matrix& orientation);
	void set_transform(const Transform& transform);
	void set_type(int type, bool flag);
	// The pipeline's values as they are, no curves.
	void set_light(const D3DLIGHT8& values);
	void set_range(float range);

	float get_range() const
	{
		return light.Range;
	}

	void set_attenuation(float constant, float linear, float quadratic);
	// The range and an attenuation to 1/16 at it.
	void set_falloff(float range);
	void set_direction(const Vector& direction);
	void set_color(const RGBA& color);
	void set_color(const RGB& color);
	// The cone's angle, degrees.
	void set_cone(float angle);
	// One value of a [LightSource] section; false for an unknown name.
	bool read(const char* name, const char* value);
	// ambient_curve or atten_curve, by the type.
	void set_curve(const char* name);
	void set_ambient_curve(const char* name);
	void set_atten_curve(const char* name);
	// The colour over time, 'period' seconds a round.
	void set_color_curve(const char* name, float period);

	// The light's values to the pipeline.
	void update_light();
	// On in the device or not (the list of the lights on).
	void set_active(bool on);

	EngineLight* next;					// the lights on in the device
	EngineLight* prev;
	D3DLIGHT8 light;					// the pipeline's light (its address is the handle)
	Transform transform;				// in the world (identity at first); the light shines along -k
	Vector color;						// the light's diffuse colour without the curves
	int type;							// AMBIENT, POINT, SPOT, DIRECTIONAL; INVALID
	bool flag = false;					// set_type's 'flag' (not used here)
	bool animated = false;				// a curve is set: the direction follows the viewer (spot, directional)
	bool added = false;					// given to the pipeline (add_light)
	bool on = false;					// enable / disable
	bool active = false;				// on in the device (in the list)
	bool fixed = false;					// set_light: the pipeline's values as they are, no curves
	IGraph* ambient_curve;				// the ambient colour over the distance (AMBIENT)
	IGraph* atten_curve;				// the colour over the distance
	IGraph* color_curve;				// the colour over time
	float color_period;					// color_curve's period, seconds
};

#endif // LANCER_CMN_ENGINELIGHT_H
