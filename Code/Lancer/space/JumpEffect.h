#pragma once

#ifndef LANCER_SPACE_JUMPEFFECT_H
#define LANCER_SPACE_JUMPEFFECT_H

#include <Common/ID_String.h>
#include <x86math/3dMath.h>

#include "space/Effect.h"

/*
 * space/JumpEffect.h
 *
 * The effect of a ship's jump through a gate or hole (Ship::jumpEffect): the
 * ship makes it when it leaves (with the gate) or arrives (without) and moves
 * it through the jump's states - 1 towards the gate, 2 and 3 in the tunnel,
 * 4 arriving, 0 done. Its times and colours come from the gate's
 * [JumpGateEffect] (space/JumpGateEffect.h), its effects from the
 * [JumpShipEffect] of the jump effect ini file (clientConfig.jump_effect);
 * the player's ship also gets the gate's tunnel (space/GateTunnel.h). The
 * cameras read how it shakes the view, its colours, and draw the tunnel.
 */

class GateTunnel;
struct ICamera;
struct JumpShipEffectDesc;
struct RGB;
struct Ship;
struct Solar;

struct JumpEffect
{
	// Leaving through the gate.
	JumpEffect(Ship* ship, Solar* gate);

	// Arriving.
	JumpEffect(Ship* ship);

	~JumpEffect();

	// Each frame: the tunnel; the tunnel effect stopped in time.
	void update(float dt);

	// How much it shakes the view: up towards the gate, full in the tunnel,
	// down while arriving.
	float get_shake();

	// State 1: the tunnel effect at the gate.
	void jump_out();

	// State 2: the jump out effect.
	void tunnel_out();

	// State 3: the jump in effect.
	void tunnel_in();

	// The ship's state 3 (nothing to do).
	void in_tunnel();

	// State 0: the jump done effect.
	void jump_done();

	const RGB* get_ambient();

	// The tunnel's background.
	const RGB* get_color();

	// The tunnel.
	void draw(ICamera* camera);

	// The defaults.
	void init(Ship* ship);

	float get_jump_out_time() const
	{
		return jumpOutTime;
	}

	JumpShipEffectDesc* shipDesc;
	float jumpOutTime;				// jump_out_time (0 through a hole)
	float jumpOutTunnelTime;		// jump_out_tunnel_time (5)
	float jumpInTunnelTime;			// jump_in_tunnel_time (5)
	float jumpInTime;				// jump_in_time
	float killTime;					// kill_time_before_done (0.5)
	ID_String tunnelEffectName;		// jump_tunnel_effect
	const RGB* ambient;				// jump_ambient
	const RGB* backgroundColor;		// jump_background_color
	GateTunnel* tunnel;				// (the player's)
	EffectInstance outEffect;		// jump_out_effect
	EffectInstance tunnelEffect;	// jump_tunnel_effect
	EffectInstance inEffect;		// jump_in_effect
	EffectInstance doneEffect;		// jump_done_effect_player / _nonplayer
	Ship* ship;
	bool unknown6C;
	bool tunnelEffectStopped;
	float time;						// in the current state
	Vector arrivalPosition;			// SYSTEM_SWITCH_IN's point
	Matrix arrivalOrientation;		// and its orientation
	unsigned int destSystem;		// the gate's destination system (the player's)
	Transform transform;			// the gate's jump_out_hp in the world
	bool jumpingIn;					// tunnel_in; cleared in state 4
};

// The jump effect ini file read / let go.
void JumpEffect_Load();
void JumpEffect_Unload();

#endif // LANCER_SPACE_JUMPEFFECT_H
