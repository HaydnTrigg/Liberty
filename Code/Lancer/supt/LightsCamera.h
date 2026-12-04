#pragma once

#ifndef LANCER_SUPT_LIGHTSCAMERA_H
#define LANCER_SUPT_LIGHTSCAMERA_H

#include <windows.h>

#include <RP9/D3D8Compat.h>

#include <Alchemy/IAlchemy.h>
#include <Common/Csys.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

/*
 * supt/LightsCamera.h
 *
 * The lights of the bases' rooms and the Alchemy effects of the scripts
 * (supt/LightsCamera.cpp; the room's camera is supt/BaseCamera.h, the light
 * bulbs supt/LightBulb.h):
 *
 * - SceneLight: an EngineLight with the light group of the script entity or
 *   room data light it was made for. The room lights each of its objects with
 *   the four lights of the object's group that reach it best
 *   (LightsCamera_LightInstance).
 * - AlchemyEffect: an Alchemy effect of a [VisEffect] (gf/ScriptPsys's particle
 *   entities, gf/ObjectShip's engine flames), made through DALib's effect
 *   library; it holds a reference to its VisEffectArch while it runs.
 */

struct EngineLight;
struct ICamera;
struct VisEffectArch;

struct SceneLight
{
	EngineLight* light = nullptr;
	unsigned char group = 0;			// the entity's light group ("lt_grp")
};

// A light at a frame (the direction turned by the frame's orientation; a
// point light gets a cone of pi), turned on.
SceneLight* CreateSceneLight(const Csys& frame, const D3DLIGHT8& values, const Vector& direction, unsigned char group);

// Deletes the light and clears the pointer.
void DestroySceneLight(SceneLight*& light);

// The ambient colour of the pipeline (white when config option 24, the room
// lighting, is off).
void LightsCamera_SetAmbient(float r, float g, float b);

// Turns on the four lights of 'group' (of 'lights') that light the instance
// best.
void LightsCamera_LightInstance(SceneLight** lights, int count, INSTANCE_INDEX instance, unsigned char group, ICamera* camera);

// Every light of the pipeline off.
void LightsCamera_LightsOff();

struct AlchemyEffect
{
	IFxEffect* get_effect() const
	{
		return effect;
	}

	// False if the effect could not be created.
	bool start(VisEffectArch* arch);

	// Ends the effect and lets go of it and the archetype.
	void stop();

	// Drawn when the effects are on (config options 37 and 38) and its bounds
	// are visible.
	void draw(ICamera* camera);

	IFxEffect* effect = nullptr;
	VisEffectArch* arch = nullptr;
};

#endif // LANCER_SUPT_LIGHTSCAMERA_H
