#pragma once

#ifndef LANCER_SPACE_HUD_DAMAGEINDICATOR_H
#define LANCER_SPACE_HUD_DAMAGEINDICATOR_H

#include <x86math/3dMath.h>

#include "Interface/Object3D.h"
#include "Interface/WinControl.h"
#include "space/HUDItem.h"

/*
 * space/HUD_DamageIndicator.h
 *
 * The HUD's indicator of where the player's ship is hit from (HUD.ini's
 * [DamageIndicator]): four arrows of interface\hud\HUD_damagebottom.3db
 * around the centre of the screen that light up red on the side a hit comes
 * from and fade again (a second of light at most; fully lit from 0.7 on, at
 * an alpha of 0.8 at most). An explosion near the player's ship
 * (space/explosion.cpp), a collision and a munition hit (space/ship.cpp) are
 * passed to it through damageIndicator.
 */

class INI_Reader;
struct RGBA;
struct Win3D;

// One arrow: the model turned about the screen's axis, and the light it has
// left (seconds).
struct DamageArrow
{
	DamageArrow(const char* file, float angle);
	~DamageArrow();

	// Drawn lit in the colour (space/HUD_DamageIndicator.cpp).
	void draw(const RGBA& base);

	Object3D model;
	float time;
};

class HUD_DamageIndicator : public HUDItem, public WinControl
{
public:
	HUD_DamageIndicator(INI_Reader& ini);
	~HUD_DamageIndicator() override;

	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;
	void update_disabled() override;
	void draw() override;						// the lit arrows drawn

	// A munition hit at the position, coming with the velocity; a collision
	// at the position; an explosion at the position (the radius is not
	// used); a hit from the position.
	void add_munition_hit(const Vector& position, const Vector& velocity);
	void add_collision(const Vector& position);
	void add_explosion(const Vector& position, float radius);
	void add_hit(const Vector& position);

	DamageArrow top;							// turned 180 degrees
	DamageArrow bottom;
	DamageArrow left;							// -90 degrees
	DamageArrow right;							// 90 degrees
};

// The indicator (nullptr: no HUD).
extern HUD_DamageIndicator* damageIndicator;

#endif // LANCER_SPACE_HUD_DAMAGEINDICATOR_H
