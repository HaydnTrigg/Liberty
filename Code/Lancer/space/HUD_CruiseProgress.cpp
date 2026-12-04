#include <math.h>
#include <wchar.h>

#include <iterator>

#include <Common/CEEngine.h>
#include <Common/CShip.h>
#include <Common/INI_Reader.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "cmn/Font.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/ResourceString.h"
#include "Interface/Colors.h"
#include "Interface/TextControl.h"
#include "Interface/WinControl.h"
#include "space/GameObject.h"
#include "space/HUDItem.h"
#include "space/Space.h"

/*
 * space/HUD_CruiseProgress.cpp
 *
 * The HUD's cruise engine line (HUD.ini's [CruiseProgress]): while the
 * player's engine is engaged in cruise and its charge is not complete, the
 * charge in percent (light blue, flashing from the moment it shows), or,
 * while the charge time elapsed is negative - the cruise disrupted - the
 * seconds left (red). Not updated without the player's ship or while the
 * letterbox is on.
 */

class HUD_CruiseProgress : public HUDItem, public WinControl
{
public:
	HUD_CruiseProgress(INI_Reader& ini);

	bool setup(Win3D* parent, MsgArg param) override;
	void draw() override;
	void update() override;
	void update_disabled() override;

	TextControl* text;
	wchar_t chargingText[48];
	wchar_t disruptedText[48];
	bool charging;					// the charge shows
};

namespace
{
	HUDFACTORY<HUD_CruiseProgress> factory("CruiseProgress");

	const unsigned int IDS_CRUISE_CHARGING = 1413;
	const unsigned int IDS_CRUISE_DISRUPTED = 1615;
}

HUD_CruiseProgress::HUD_CruiseProgress(INI_Reader& ini) : text(nullptr)
{
	chargingText[0] = 0;
	disruptedText[0] = 0;
	HUDItem::name = "HUD_CruiseProgress";
	setup(nullptr, 0);
	Win3D::name = "HUD_CruiseProgress";
	active = false;
	type = "HUD_CruiseProgress";
	charging = false;
}

bool HUD_CruiseProgress::setup(Win3D* parent, MsgArg param)
{
	text = create_text("CruiseProgressText", "SubHeader", Vector(-0.243f, -0.263f, 0.0f), nullptr, 0.485f, 0.04f,
		0.9f, 0, 1, 0, true);
	text->block->set_wrap(true);
	set_offset(Vector(0.0f, 0.0f, -1.0f));
	LoadResourceString(resourceModule, IDS_CRUISE_CHARGING, chargingText, 48);
	LoadResourceString(resourceModule, IDS_CRUISE_DISRUPTED, disruptedText, 48);
	return WinControl::setup(parent, param);
}

void HUD_CruiseProgress::draw()
{
	wchar_t buffer[64];

	if (!GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_HUD))
		return;
	GameObject* player = Space_GetPlayer();
	if (!player || !Mouse_IsEnabled() || Letterbox_IsOn())
		return;
	CShip* ship = CShip::cast(player->cobj);
	if (!ship)
		return;
	CEEngine* engine = CEEngine::cast(ship->equipManager.FindFirst(CEquip::ENGINE_TYPE));
	if (!engine)
		return;

	if (!engine->cruiseEngaged)
	{
		charging = false;
		return;
	}

	float chargeTime = engine->EngineArch()->cruiseChargeTime;
	if (chargeTime == 0.0f)
		return;
	float elapsed = engine->cruiseChargeTimeElapsed;
	float charge = elapsed / chargeTime;
	if (charge < 0.0f)
	{
		charging = false;
		text->keep_place(false, false);
		text->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&colorRed), 1);
		// (The shipped format ends in a lone '%', which printed nothing; the
		// UCRT rejects it.)
		swprintf(buffer, std::size(buffer), L"%ls - %d", disruptedText, static_cast<int>(ceil(-elapsed)));
		text->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);
		text->draw();
	}
	else if (charge < 1.0f)
	{
		text->keep_place(true, !charging);
		charging = true;
		text->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&colorLightBlue), 1);
		swprintf(buffer, std::size(buffer), L"%ls - %d%%", chargingText, static_cast<int>(charge * 100.0f + 0.5));
		text->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);
		text->draw();
	}
}

// The children shown while there is a player's ship and the mouse is in use.
void HUD_CruiseProgress::update()
{
	if (Mouse_IsEnabled() && Space_GetPlayer())
	{
		set_hidden(false);
		active = true;
	}
	else
		set_hidden(true);
	Win3D::update();
}

void HUD_CruiseProgress::update_disabled()
{
	if (Mouse_IsEnabled() && Space_GetPlayer())
		set_hidden(false);
	Win3D::update_disabled();
}
