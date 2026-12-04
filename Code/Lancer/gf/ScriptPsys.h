#pragma once

#ifndef LANCER_GF_SCRIPTPSYS_H
#define LANCER_GF_SCRIPTPSYS_H

#include "gf/ThornComponent.h"
#include "supt/LightsCamera.h"

/*
 * gf/ScriptPsys.h
 *
 * The particle system entities of a script (gf/ScriptPsys.cpp): an Alchemy
 * effect of a [VisEffect] (supt/LightsCamera.h's AlchemyEffect) at the
 * entity's frame, drawn with the room. The player's ship's engines
 * (PlayerShipEngines) are an entity of their own that drives the engine
 * effects of gf/ShipObject.h.
 */

struct VisEffectArch;

struct Thorn_Psys : Thorn_Component
{
	Thorn_Psys(const Csys& csys, ThornScript* script, const ThornEntity& entity);

	// The [VisEffect] of that nickname.
	void set_effect(const char* name);

	// Stopped, the effect released.
	void stop() override;

	INSTANCE_INDEX get_instance() override
	{
		return -1;
	}

	void draw(ICamera* camera) override;

	// ICompoundControl
	DEFMETHOD(set_transform)(const Transform& transform) override;
	DEFMETHOD(get_transform)(Transform& transform) override;

	// IGeoTransformControl
	DEFMETHOD(set_position)(const Vector& position) override;
	DEFMETHOD(set_orientation)(const Matrix& orientation) override;
	DEFMETHOD(get_position)(Vector& position) override;
	DEFMETHOD(get_orientation)(Matrix& orientation) override;

	// IPSysControl
	DEFMETHOD(start_psys)() override;
	DEFMETHOD(stop_psys)() override;
	DEFMETHOD(update_psys)(U32 deltaTime) override;
	DEFMETHOD(set_sparam)(SINGLE sparam) override;
	DEFMETHOD(get_sparam)(SINGLE& sparam) override;

	AlchemyEffect		effect;
	VisEffectArch*		arch;
	Csys				frame;
	SINGLE				sparam;
};

// The engines of the player's ship (gf/ShipObject.h).
struct Thorn_PlayerEnginePsys : Thorn_Component
{
	Thorn_PlayerEnginePsys(const Csys& csys, ThornScript* script, const ThornEntity& entity);

	// Stopped.
	void stop() override;

	INSTANCE_INDEX get_instance() override;

	// IPSysControl
	DEFMETHOD(start_psys)() override;
	DEFMETHOD(stop_psys)() override;
	DEFMETHOD(set_sparam)(SINGLE sparam) override;
	DEFMETHOD(get_sparam)(SINGLE& sparam) override;

	SINGLE				sparam;
};

#endif // LANCER_GF_SCRIPTPSYS_H
