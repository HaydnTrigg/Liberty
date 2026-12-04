#pragma once

#ifndef LANCER_SPACE_HUD_MANEUVERS_H
#define LANCER_SPACE_HUD_MANEUVERS_H

#include <vector>

#include <Common/BaseWatcher.h>
#include <Common/IObjAffect.h>
#include <Common/IObjRW.h>
#include <Common/TString.h>
#include <x86math/3dMath.h>

#include "Interface/Event.h"
#include "Interface/WinControl.h"
#include "space/HUDItem.h"

/*
 * space/HUD_Maneuvers.h
 *
 * The HUD's maneuvers (HUD.ini's [Maneuvers]): the buttons of the
 * maneuvers - dock, goto, formation, free flight, trail, cancel ... - of
 * HUD.ini's list, in a frame whose model fits their number, a tab with the
 * cruise button under the running one, and the keys of the maneuvers, the
 * throttle and the trail distance. A maneuver started gives its directive to
 * the player's behaviour manager and tells the server.
 *
 * space/HUD.cpp and nn/NN_Chat.cpp use the window through hudManeuvers.
 */

class INI_Reader;
struct ButtonControl;
struct ButtonIcon;
struct StaticControl;
struct Win3D;

// A maneuver of HUD.ini's list (maneuver = nickname, two numbers, icon, lit
// icon).
struct Maneuver
{
	TString<32> nickname;					// its behaviour by name (BehaviorTypes::get_behavior_id); its voice line
	TString<128> iconName;
	TString<128> litIconName;				// shown while its behaviour runs or the mouse is on it, and refused
	int toolTip;							// the button's tool tips (string resources)
	int toolTip2;
	int key;								// its key event (Dock, Goto, Formation, FreeFlight; else 0)
	int behavior;							// -1: the cancel button
	bool running;							// the running one (update_buttons)
	ButtonIcon* icon;
	ButtonIcon* litIcon;
};

class HUD_Maneuvers : public HUDItem, public WinControl, public Event::Handler, public IObjAffect::RequestCB
{
public:
	HUD_Maneuvers(INI_Reader& ini);
	~HUD_Maneuvers() override;

	// Win3D / WinControl
	bool hit_test(const Vector& mouse) override;			// the frame's and the tab's areas
	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;
	void update_disabled() override;
	void draw() override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// Event::Handler: the keys of the maneuvers, the throttle and the trail
	// distance.
	bool handle(int event) override;

	// IObjAffect::RequestCB: the formation request's answer.
	bool response(unsigned int type, unsigned int response, unsigned int param) override;

	// A maneuver started: its directive given to the player's behaviour
	// manager (the maneuver is the behaviour, BehaviorId: none / free flight
	// cancel, goto, trail, dock, formation, strafe, face ...) and the server told;
	// whether the manager took it. 'answered': the formation's request was
	// answered (else it is asked for).
	bool start_maneuver(int maneuver, bool answered);

	// Each frame: the first four maneuvers' buttons shown, lit while their
	// behaviour runs, grey when the ship's behaviours refuse them.
	void update_buttons();

	// The tab and the cruise button shown at the running behaviour's button.
	void show_tab(int current);

	// The frame's model for the number of buttons (-1: the maneuvers the
	// ship's behaviours take), at most 9.
	void set_frame_model(int count);

	// A maneuver chosen (a button or a key).
	void choose_maneuver(const Maneuver& maneuver);

	// The player's target is a trade lane ring whose shield is down.
	bool is_lane_disrupted();

	// The mouse steering ended while the player's ship's behaviour was the
	// drastic evade (space/HUD.cpp). Does nothing.
	void end_mouse_steering(unsigned int unknown);

	ButtonControl* buttons[4];				// the first four maneuvers' buttons
	std::vector<Maneuver> maneuvers;		// HUD.ini's list
	int requestState;						// the formation request: 1 asked, 2 refused or none, 3 granted
	Watcher<IObjRW> formationTarget;		// the formation to join (the target, or its leader)
	float trailDistance;					// (100 when the trail starts; the keys 20 - 2000)
	int unknown3B0;							// the trail's DirectiveTrailOp::unknown14 (0)
	int frameCount;							// the buttons the frame's model is for (set_frame_model)
	StaticControl* frame;					// "ManeuverFrame"
	StaticControl* tab;						// "ManeuverTab"
	int tabModel;							// the tab's model (1: the first; show_tab)
	ButtonControl* cruiseButton;			// "ManeuverCruiseButton"
	WinSize frameSize;						// the frame's model's (hit_test: the mouse's first area)
	WinSize tabSize;						// the tab's model's (hit_test: the mouse's second area)
	float throttleRate;						// the throttle's change a second while USER_INC_THROTTLE /
											// USER_DEC_THROTTLE is held (1 / -1)
};

// The window (nullptr: no HUD).
extern HUD_Maneuvers* hudManeuvers;

#endif // LANCER_SPACE_HUD_MANEUVERS_H
