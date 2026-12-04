#include <math.h>

#include <algorithm>

#include <Common/INI_Reader.h>
#include <DACOM/FDump.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "cmn/EngineCamera.h"
#include "cmn/Mouse.h"
#include "cmn/RGBA.h"
#include "cmn/Timing.h"
#include "Interface/Colors.h"
#include "Interface/Win3D.h"
#include "space/GameObject.h"
#include "space/HUD_DamageIndicator.h"
#include "space/Space.h"

/*
 * space/HUD_DamageIndicator.cpp
 *
 * The HUD's indicator of where the player's ship is hit from (HUD.ini's
 * [DamageIndicator]). A hit lights the arrow of its side - the quarters
 * around the screen's axes, turned by 22.5 degrees - and a hit from behind
 * the ship's nose lights every arrow a little as well; the light fades with
 * the time.
 */

namespace
{
	HUDFACTORY<HUD_DamageIndicator> factory("DamageIndicator");

	const float MAX_LIGHT = 1.0f;		// an arrow's light at most (seconds)
	const float NEAR_LIGHT = 0.35f;		// each arrow's for a hit from behind the ship's nose
	const float HIT_LIGHT = 0.7f;		// the arrow's of the hit's side; the light that shows fully
	const float MAX_ALPHA = 0.8f;

	const char* const ARROW_MODEL = "interface\\hud\\HUD_damagebottom.3db";

	// The arrow given more light (MAX_LIGHT at most).
	void LightArrow(DamageArrow& arrow, float amount)
	{
		arrow.time = (std::min)(arrow.time + amount, MAX_LIGHT);
	}

	// The light fades.
	void FadeArrow(DamageArrow& arrow, double dt)
	{
		if (arrow.time > 0.0f)
			arrow.time = static_cast<float>(arrow.time - dt);
		else
			arrow.time = 0.0f;
	}

	// The arrow of the side a point is on, seen along the screen's axis (the
	// quarters turned by 22.5 degrees), given HIT_LIGHT more.
	void LightSide(HUD_DamageIndicator& indicator, const Vector& local)
	{
		Matrix turn;
		turn.set_z_rotation(PI / 8);
		Vector side = transpose_mul(turn, local);
		if (side.y > 0.0f)
			LightArrow(side.x > 0.0f ? indicator.top : indicator.left, HIT_LIGHT);
		else
			LightArrow(side.x > 0.0f ? indicator.right : indicator.bottom, HIT_LIGHT);
	}
}

HUD_DamageIndicator* damageIndicator = nullptr;

// ---- DamageArrow ----------------------------------------------------------------

// The model one unit in front of the view, turned by the angle (degrees)
// about the screen's axis.
DamageArrow::DamageArrow(const char* file, float angle) : time(0.0f)
{
	model.load(file, nullptr, true);
	if (model.instance == INVALID_INSTANCE_INDEX)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: HUD_DamageIndicator is missing: %s.", __FILE__,
			__LINE__, file);
		return;
	}
	Transform transform;
	transform.set_position(Vector(0.0f, 0.0f, -1.0f));
	transform.set_z_rotation(angle * MUL_DEG_TO_RAD);
	model.set_transform(transform);
	model.update();
}

DamageArrow::~DamageArrow()
{
	if (model.instance != INVALID_INSTANCE_INDEX)
		model.release();
}

// As bright as the light it has left.
void DamageArrow::draw(const RGBA& base)
{
	float alpha = time / HIT_LIGHT;
	if (alpha > 0.0f)
	{
		RGBA color;
		color.set(base.r / 255.0f, base.g / 255.0f, base.b / 255.0f, (std::min)(alpha, MAX_ALPHA));
		model.set_color(color);
		model.ObjectHandle::draw(&interfaceCamera, 0);
	}
}

// ---- HUD_DamageIndicator --------------------------------------------------------

HUD_DamageIndicator::HUD_DamageIndicator(INI_Reader& ini)
	: top(ARROW_MODEL, 180.0f), bottom(ARROW_MODEL, 0.0f), left(ARROW_MODEL, -90.0f), right(ARROW_MODEL, 90.0f)
{
	damageIndicator = this;
	HUDItem::name = "DamageIndicator";
	setup(nullptr, 0);
	Win3D::name = "HUD_DamageIndicator";
	type = "HUD_DamageIndicator";
}

HUD_DamageIndicator::~HUD_DamageIndicator()
{
	damageIndicator = nullptr;
}

bool HUD_DamageIndicator::setup(Win3D* parent, MsgArg param)
{
	set_offset(Vector(0.0f, 0.0f, -1.0f));
	move_to(transform.translation);
	return WinControl::setup(parent, param);
}

void HUD_DamageIndicator::draw()
{
	if (!GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_HUD) || !Space_GetPlayer())
		return;
	bottom.draw(colorRed);
	top.draw(colorRed);
	left.draw(colorRed);
	right.draw(colorRed);
}

// The children shown while there is a player's ship and the mouse is in use;
// the light fades.
void HUD_DamageIndicator::update()
{
	if (Mouse_IsEnabled() && Space_GetPlayer())
	{
		set_hidden(false);
		active = true;
	}
	else
		set_hidden(true);

	double dt = Timing_GetDelta();
	FadeArrow(bottom, dt);
	FadeArrow(top, dt);
	FadeArrow(left, dt);
	FadeArrow(right, dt);
	Win3D::update();
}

void HUD_DamageIndicator::update_disabled()
{
	if (Mouse_IsEnabled() && Space_GetPlayer())
		set_hidden(false);

	double dt = Timing_GetDelta();
	FadeArrow(bottom, dt);
	FadeArrow(top, dt);
	FadeArrow(left, dt);
	FadeArrow(right, dt);
	Win3D::update_disabled();
}

// From far back along the munition's way.
void HUD_DamageIndicator::add_munition_hit(const Vector& position, const Vector& velocity)
{
	add_hit(position + velocity * -1000.0f);
}

void HUD_DamageIndicator::add_collision(const Vector& position)
{
	GameObject* player = Space_GetPlayer();
	if (!player)
		return;
	LightSide(*this, player->get_transform().inverse_rotate_translate(position));
}

void HUD_DamageIndicator::add_explosion(const Vector& position, float radius)
{
	add_hit(position);
}

// Seen from the ship's nose (the front of its physical sphere): a hit from
// straight ahead lights nothing, from straight behind each arrow a little
// besides the arrow of its side.
void HUD_DamageIndicator::add_hit(const Vector& position)
{
	GameObject* player = Space_GetPlayer();
	if (!player)
		return;

	float radius;
	Vector center;
	player->get_physical_radius(radius, center);
	Transform nose(player->get_orientation(), center);
	nose.move_position(Vector(0.0f, 0.0f, -radius));
	Vector local = nose.inverse_rotate_translate(position);

	float z = fabsf(local.z);
	if (z > fabsf(local.x) && z > fabsf(local.y))
	{
		if (local.z < 0.0f)
			return;
		LightArrow(top, NEAR_LIGHT);
		LightArrow(bottom, NEAR_LIGHT);
		LightArrow(left, NEAR_LIGHT);
		LightArrow(right, NEAR_LIGHT);
	}
	LightSide(*this, local);
}
