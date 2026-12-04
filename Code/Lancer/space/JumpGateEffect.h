#pragma once

#ifndef LANCER_SPACE_JUMPGATEEFFECT_H
#define LANCER_SPACE_JUMPGATEEFFECT_H

#include <x86math/3dMath.h>

#include "space/Effect.h"

/*
 * space/JumpGateEffect.h
 *
 * The effect of a jump gate or hole: a Solar makes one when its gate opens
 * and drops it when the gate closes for good; the jump effect of a ship
 * leaving through it borrows the solar's (Solar::get_jump_gate_effect) or
 * makes a temporary one. It reads the solar's jump_effect
 * ("jump_effect_default" when empty) and finds its [JumpGateEffect] of the
 * jump effect ini file: the glow rings are made at their hardpoints of the
 * solar, each at its time after the gate opened.
 */

struct JumpGateEffectDesc;
struct Solar;

// A glow ring of the gate.
struct JumpGateGlow
{
	JumpGateGlow() : position(0.0f, 0.0f, 0.0f)
	{
		created = false;
		time = 0.0f;
	}

	bool created;
	float time;						// when it is made (seconds after the gate opened)
	Vector position;				// its hardpoint on the solar
	EffectInstance effect;
};

struct JumpGateEffect
{
	JumpGateEffect(Solar* solar);
	~JumpGateEffect();

	// Each frame.
	void update(float dt);

	// The gate closes.
	void close();

	// Its [JumpGateEffect] (null: not found).
	JumpGateEffectDesc* get_desc() const
	{
		return desc;
	}

	JumpGateEffectDesc* desc;		// null: not found (an error)
	Solar* solar;
	float time;						// since the gate opened (stops when it closes)
	Vector position;				// the solar's jump_out_hp
	bool closed;
	EffectInstance effect;			// (not made here)
	JumpGateGlow glows[5];
};

#endif // LANCER_SPACE_JUMPGATEEFFECT_H
