#pragma once

#ifndef LANCER_GF_SCRIPTSCENE_H
#define LANCER_GF_SCRIPTSCENE_H

#include "gf/ThornComponent.h"

/*
 * gf/ScriptScene.h
 *
 * The scene entity of a script (gf/ScriptScene.cpp): the scenes' fog - one
 * for all scenes, which the rooms apply to the render pipeline
 * (SceneFog_Apply) - the sound manager's reverb, and the scene's ambient
 * light, which the objects of the script's room read through their scene
 * (Thorn_Component::set_scene).
 */

struct Thorn_Scene : Thorn_Component
{
	Thorn_Scene(const Csys& csys, ThornScript* script, const ThornEntity& entity);

	INSTANCE_INDEX get_instance() override
	{
		return -1;
	}

	// IFogControl (the fog is on only while the "fog" slider is enabled)
	DEFMETHOD(set_fog_on)(bool on) override;
	DEFMETHOD(get_fog_on)(bool& on) override;
	DEFMETHOD(set_fog_color)(const LightRGB& color) override;
	DEFMETHOD(get_fog_color)(LightRGB& color) override;
	DEFMETHOD(set_fog_range)(SINGLE start, SINGLE end, SINGLE density) override;
	DEFMETHOD(get_fog_range)(SINGLE& start, SINGLE& end, SINGLE& density) override;
	DEFMETHOD(set_fog_mode)(bool table, U32 mode) override;
	DEFMETHOD(get_fog_mode)(bool& table, U32& mode) override;
	DEFMETHOD(set_fog_properties)(const ThornFogProperties& props) override;
	DEFMETHOD(get_fog_properties)(ThornFogProperties& props) override;

	// IReverbControl
	DEFMETHOD(set_reverb)(U32 env, SINGLE vol, SINGLE decay, SINGLE damping) override;
	DEFMETHOD(get_reverb)(U32& env, SINGLE& vol, SINGLE& decay, SINGLE& damping) override;

	// The scene's ambient light.
	DEFMETHOD(set_ambient)(const LightRGB& ambient);
	DEFMETHOD(get_ambient)(LightRGB& ambient);

	LightRGB	ambient;
};

// The fog off.
void SceneFog_Reset();

// The fog on and enabled in the options (table fog only where the device
// does W fog).
bool SceneFog_IsOn();

// The fog's render states (fog off when it is not on).
void SceneFog_Apply();

#endif // LANCER_GF_SCRIPTSCENE_H
