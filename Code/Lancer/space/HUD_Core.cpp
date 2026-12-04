#include <stdio.h>

#include <Common/CEqObj.h>
#include <Common/CEShield.h>
#include <Common/CEquipTraverser.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/CSolar.h>
#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <Common/ObjectType.h>
#include <DALib/DALib.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/QuadCache.h"
#include "cmn/RenderMgr.h"
#include "cmn/RenderStates.h"
#include "Interface/Colors.h"
#include "Interface/Event.h"
#include "Interface/KeyMap.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/WinControl.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/GameObject.h"
#include "space/HUDItem.h"
#include "space/HUD_Core.h"
#include "space/HUD_Status.h"
#include "space/HUD_Target.h"
#include "space/ObjDB.h"
#include "space/Space.h"

/*
 * space/HUD_Core.cpp
 *
 * The HUD's core gauges (HUD.ini's [Core]): the gauge window
 * (HUD_guagewindow.cmp) with the number boxes, the hull, shield and power
 * gauges' models (with their tool tips) and two numbers - the player's
 * ship's speed (forward; the trade lane's while it uses one; at most 300 in
 * cruise; a string above 999) and its thrust in percent (red below 25). Each
 * frame three bars of sixteen segments are drawn through the quad cache (as
 * much of their width as the ratio: power, shields, hull). The key
 * USER_MINIMIZE_HUD shows or hides the target and status windows together.
 *
 * The helpers the other HUD items use (space/HUD_Core.h) come first.
 */

class HUD_Core : public HUDItem, public WinControl, public Event::Handler
{
public:
	HUD_Core(INI_Reader& ini);

	bool setup(Win3D* parent, MsgArg param) override;
	void draw() override;

	// Event::Handler: USER_MINIMIZE_HUD.
	bool handle(int event) override;

	// A bar at y (768ths of the screen's height) in the colour, filled to the
	// ratio.
	void draw_bar(float y, DWORD color, float ratio);

	StaticControl* healthBar;
	StaticControl* shieldBar;
	StaticControl* powerBar;
	TextControl* velocityText;
	TextControl* thrustText;
	int velocity;					// the speed shown (-999: none yet)
	int thrust;						// the thrust shown, percent (-1: none yet)
	StaticControl* background;		// the number boxes
};

namespace
{
	HUDFACTORY<HUD_Core> factory("Core");

	// The bars' colours.
	const DWORD POWER_BAR_COLOR = 0xFFA7A15E;
	const DWORD SHIELD_BAR_COLOR = 0xFF3E3DB5;
	const DWORD HULL_BAR_COLOR = 0xFF782A33;

	// The gauges' tool tips.
	const unsigned int IDS_HULL_GAUGE = 1136;
	const unsigned int IDS_SHIELD_GAUGE = 1137;
	const unsigned int IDS_POWER_GAUGE = 1010;

	// The velocity above 999.
	const unsigned int IDS_VELOCITY_HIGH = 1318;

	// The names of the object types (HUD_GetTypeName).
	const unsigned int IDS_TYPE_MOON = 1184;
	const unsigned int IDS_TYPE_PLANET = 1185;
	const unsigned int IDS_TYPE_SUN = 1186;
	const unsigned int IDS_TYPE_SATELLITE = 1187;
	const unsigned int IDS_TYPE_JUMP_GATE = 1188;
	const unsigned int IDS_TYPE_TRADELANE_RING = 1189;
	const unsigned int IDS_TYPE_STATION = 1190;
	const unsigned int IDS_TYPE_OTHER = 1191;

	// The object whose shields are not shown.
	unsigned int NoShieldsID()
	{
		static const unsigned int id = CreateID("Ku07_02");
		return id;
	}
}

// ---- The helpers ----------------------------------------------------------------

void HUD_GetShieldPoints(CEqObj* object, float* capacity, float* strength, bool* active)
{
	*capacity = 0.0f;
	*strength = 0.0f;
	if (object->get_id() == NoShieldsID())
		return;

	CEquipTraverser traverser(CEquip::SHIELD_TYPE);
	for (const CEquip* equip = object->equipManager.Traverse(traverser); equip;
		equip = object->equipManager.Traverse(traverser))
	{
		const CEShield* shield = CEShield::cast(equip);
		if (shield == nullptr)
			continue;

		float max = shield->GetMaxHitPoints();
		float offline = static_cast<float>(static_cast<int>(shield->GetOfflineThreshold() * max));
		float points = max - offline;
		if (points < 0.0f)
			points = 0.0f;
		*capacity += points;
		if (shield->IsActive() && active)
			*active = true;
		if (shield->IsFunctioning())
		{
			points = shield->GetHitPoints() - offline;
			if (points < 0.0f)
				points = 0.0f;
			*strength += points;
		}
	}
}

// A solar, ship or loot the neural net lists is not one.
bool HUD_IsUnvisitedSolar(CSimple* object)
{
	GameObject* client = ObjDB_FindByID(object->get_id(), OBJDB_ANY);
	if (client)
	{
		unsigned int type;
		client->get_type(type);
		if ((type & (OBJ_SOLARS | OBJ_SHIPS | OBJ_LOOT)) && static_cast<Simple*>(client)->listed)
			return false;
	}
	CSolar* solar = CSolar::cast(static_cast<CObject*>(object));
	if (solar)
	{
		unsigned char visit = solar->GetVisitValue();
		unsigned char state = 0;
		Player_GetVisitedState(object->get_id(), state);
		if (!((state | visit) & VISITED_SEEN))
			return true;
	}
	return false;
}

unsigned char HUD_GetVisitFlags(CSimple* object)
{
	CSolar* solar = CSolar::cast(static_cast<CObject*>(object));
	if (solar)
	{
		unsigned char visit = solar->GetVisitValue();
		unsigned char state = 0;
		Player_GetVisitedState(solar->get_id(), state);
		return state | visit;
	}
	return VISITED_SEEN;
}

unsigned int HUD_GetTypeName(CSimple* object)
{
	unsigned int type = object->get_type();
	if (type & OBJ_MOON)
		return IDS_TYPE_MOON;
	if (type & OBJ_PLANET)
		return IDS_TYPE_PLANET;
	if (type & OBJ_SUN)
		return IDS_TYPE_SUN;
	if (type & (OBJ_SATELLITE | OBJ_MISSION_SATELLITE))
		return IDS_TYPE_SATELLITE;
	if (type & OBJ_JUMP_GATE)
		return IDS_TYPE_JUMP_GATE;
	if (type & OBJ_TRADELANE_RING)
		return IDS_TYPE_TRADELANE_RING;
	if (type & OBJ_STATION)
		return IDS_TYPE_STATION;
	return IDS_TYPE_OTHER;
}

// ---- HUD_Core -------------------------------------------------------------------

HUD_Core::HUD_Core(INI_Reader& ini)
{
	HUDItem::name = "Core";
	setup(nullptr, 0);
	Win3D::name = "HUD_Core";
	type = "HUD_Core";
	velocity = -999;
	thrust = -1;
}

bool HUD_Core::setup(Win3D* parent, MsgArg param)
{
	const Vector none(0.0f, 0.0f, 0.0f);
	const Vector barSize(0.085f, 0.0055f, 0.0f);

	set_model("Interface\\hud\\HUD_guagewindow.cmp", nullptr);
	background = create_static("Background2", "Interface\\hud\\HUD_numberboxes.cmp", Vector(0.005f, -0.365f, -1.0f),
		nullptr, none, false, false, false, true, false, false, true, 0, 0, false, none);
	healthBar = create_static("HealthBar", "Interface\\hud\\HUD_hullgauge.3db", Vector(0.005f, -0.376f, -1.0f), nullptr,
		barSize, false, false, false, true, false, false, true, 0, 0, false, none);
	healthBar->handle_message(WIN_SET_TOOLTIP, IDS_HULL_GAUGE, 0);
	shieldBar = create_static("ShieldBar", "Interface\\hud\\HUD_shieldgauge.3db", Vector(0.005f, -0.366f, -1.0f),
		nullptr, barSize, false, false, false, true, false, false, true, 0, 0, false, none);
	shieldBar->handle_message(WIN_SET_TOOLTIP, IDS_SHIELD_GAUGE, 0);
	powerBar = create_static("PowerBar", "Interface\\hud\\HUD_energygauge.3db", Vector(0.005f, -0.355f, -1.0f), nullptr,
		barSize, false, false, false, true, false, false, true, 0, 0, false, none);
	powerBar->handle_message(WIN_SET_TOOLTIP, IDS_POWER_GAUGE, 0);
	velocityText = create_text("VelocityText", "Normal", Vector(0.108f, 0.008f, 0.0f), nullptr, 0.056f, 0.03f, 1.0f, 0,
		1, 0, true);
	thrustText = create_text("ThrustText", "Normal", Vector(-0.16f, 0.008f, 0.0f), nullptr, 0.056f, 0.03f, 1.0f, 0, 1,
		0, true);
	size = Vector(0.1f, 0.02f, 0.0f);
	mouseAreaOffset = Vector(0.005f, 0.0f, 0.0f);
	add(USER_MINIMIZE_HUD);
	set_offset(Vector(0.005f, -0.365f, -1.0f));
	move_to(transform.translation);
	return WinControl::setup(parent, param);
}

// Both windows shown when neither is; otherwise the shown ones hidden.
bool HUD_Core::handle(int event)
{
	if (NeuroNet_IsUnavailable())
		return false;
	if (event != USER_MINIMIZE_HUD || !hudStatus || !hudTarget)
		return false;

	if (!hudStatus->shown && !hudTarget->shown)
	{
		hudStatus->handle(USER_MINIMIZE_HUD);
		hudTarget->handle(USER_MINIMIZE_HUD);
	}
	else
	{
		if (hudStatus->shown)
			hudStatus->handle(USER_MINIMIZE_HUD);
		if (hudTarget->shown)
			hudTarget->handle(USER_MINIMIZE_HUD);
	}
	NeuroNet_CloseWindow();
	return true;
}

// The segments are an eighth of 8.5 % of the screen's width apart, each 80 %
// of that wide; the bar is centred on the screen.
void HUD_Core::draw_bar(float y, DWORD color, float ratio)
{
	float height = static_cast<float>(screenHeight * (1.0 / 192.0));
	float total = static_cast<float>(screenWidth * 0.08544921875);
	int segment = static_cast<int>(total / 8.0);
	float width = static_cast<float>(segment * 0.8);
	float length = static_cast<float>(segment * 16);
	float half = static_cast<float>(length * 0.5);

	QuadCache::SetGroup(QuadGroup("core_bars"));
	QuadCache::Batch* batch = QuadCache::GetBatch(QuadCache::defaultImage, 0, false);
	QuadRect rect;
	rect.x0 = static_cast<float>(screenWidth / 2 - half + segment * 0.5);
	rect.y0 = static_cast<float>(screenHeight * (y / 768.0));
	rect.x1 = rect.x0 + width;
	rect.y1 = rect.y0 + height * 2.0f;
	float end = rect.x0 + length * ratio;
	if (rect.x1 > end)
		rect.x1 = end;
	for (int i = 0; i < 16; i++)
	{
		batch->add_quad(rect, QuadCache::defaultImage.uv, color);
		rect.x0 += segment;
		if (rect.x0 > end)
			break;
		rect.x1 += segment;
		if (rect.x1 > end)
			rect.x1 = end;
	}

	ScopedRenderState zfunc(DALib::Pipeline, D3DRS_ZFUNC, D3DCMP_ALWAYS);
	QuadCache::Flush(DALib::Pipeline, QuadCache::currentGroupKey);
}

void HUD_Core::draw()
{
	char buffer[32];

	if (Space_IsLoading() || !GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_HUD) || !Mouse_IsEnabled() ||
		!Space_GetPlayer() || Letterbox_IsOn())
		return;
	background->draw();
	draw_model();

	GameObject* player = Space_GetPlayer();
	if (!player)
		return;
	CShip* ship = CShip::cast(player->cobj);
	if (!ship)
		return;

	draw_bar(735.0f, POWER_BAR_COLOR, ship->get_power_ratio());

	float capacity = 0.0f;
	float strength = 0.0f;
	CEqObj* object = CEqObj::cast(player->cobj);
	if (object)
		HUD_GetShieldPoints(object, &capacity, &strength, nullptr);
	float shields = 0.0f;
	if (capacity > 0.0f)
	{
		shields = strength / capacity;
		if (shields > 1.0f)
			shields = 1.0f;
	}
	draw_bar(745.0f, SHIELD_BAR_COLOR, shields);

	if (!object)
		return;
	draw_bar(755.0f, HULL_BAR_COLOR, object->get_relative_health());

	// The speed forward; a speed below 1 shows as 1.
	float speed;
	if (ship->is_using_tradelane())
		speed = ship->get_tradelane_speed();
	else
	{
		speed = -dot_product(ship->get_orientation().get_k(), ship->get_velocity());
		if (ship->is_cruise_active() && speed > 300.0f)
			speed = 300.0f;
	}
	if (speed > 0.00001f && speed < 1.0f)
		speed = 1.0f;
	else if (speed < -0.00001f && speed > -1.0f)
		speed = -1.0f;

	int value = static_cast<int>(speed);
	if (velocity != value)
	{
		velocity = value;
		if (value > 999)
			velocityText->handle_message(TEXT_SET_IDS, IDS_VELOCITY_HIGH, 0);
		else
		{
			sprintf_s(buffer, "%d", value);
			velocityText->set_text_ascii(buffer);
		}
	}

	value = static_cast<int>(ship->get_thrust_power_ratio() * 100.0f);
	if (thrust != value)
	{
		thrust = value;
		const RGBA& color = value < 25 ? colorRed : colorLightBlue;
		thrustText->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
		// The text is drawn through printf again: "%%" shows the percent sign.
		sprintf_s(buffer, "%d%%%%", value);
		thrustText->set_text_ascii(buffer);
	}

	velocityText->draw();
	thrustText->draw();
	post_draw();
}
