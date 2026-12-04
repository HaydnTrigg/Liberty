#pragma once

#ifndef LANCER_SPACE_HUD_TARGET_H
#define LANCER_SPACE_HUD_TARGET_H

#include <map>
#include <string>
#include <vector>

#include <Common/Common.h>
#include <Common/RenderDisplayList.h>

#include "Interface/ButtonMover.h"
#include "space/HUD_Target_Base.h"
#include "space/SubObjectFlash.h"

/*
 * space/HUD_Target.h
 *
 * The HUD's target window (HUD.ini's [Target]): the player's target in the
 * view of space/HUD_Target_Base.h (a planet, moon or sun as a wire sphere, any
 * other as its wireframe) with a scan line over it, its name and its
 * sub-target's, its rank, the buttons of the target (scan, tractor, trade,
 * comm, group request, the previous and the next part, the next enemy), and
 * the switch between it and the contact list (the window's mode).
 *
 * space/HUD_Core.cpp, space/HUD_ContactList.cpp and nn/NN_Trade.cpp use the
 * window through hudTarget.
 */

class INI_Reader;
struct ButtonControl;
struct CSimple;
struct IFont;
struct StaticControl;
struct TextControl;
struct WinEvent;
struct Win3D;

// The target window's modes: what it shows.
enum
{
	TARGET_MODE_CONTACT_LIST = 0,
	TARGET_MODE_TARGET = 1,
	TARGET_MODE_FORMATION = 2,
	TARGET_MODE_BUSY = 3			// (get_mode: the window is closed, moving or scaling)
};

class HUD_Target : public HUD_Target_Base, public ButtonScaler
{
public:
	HUD_Target(INI_Reader& ini);
	~HUD_Target() override;

	// Event::Handler: the target's keys (the parts, the next enemy, scan,
	// tractor, trade, comm, the group request).
	bool handle(int event) override;

	// Win3D / WinControl (setup: the constructor calls it)
	bool setup(Win3D* parent, MsgArg param) override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;
	void update() override;
	void draw() override;
	bool on_mouse_button(const WinEvent* event) override;

	// ButtonScaler / ButtonMover
	void ScaleDone() override;
	void MoveDone() override;

	// HUD_Target_Base: the window opened or closed; the buttons shown with it.
	void toggle() override;
	void set_buttons(bool on) override;

	// The view of the target drawn (with the HUD shown and the window open):
	// a planet, moon or sun as a wire sphere of its radius, any other as its
	// wireframe; the picked sub-object flashing; the scan line.
	void draw_view() override;

	// The names: the target's and its sub-target's.
	void show_names() override;

	// The object shown changed: its names, parts, hardpoints and scan line
	// anew.
	void object_changed() override;

	void draw_sphere(CSimple* simple);
	void draw_flash(CSimple* simple);

	// The window's mode (TARGET_MODE_*). get_mode returns it now, or once the
	// window is open and nothing moves or scales in it; else
	// TARGET_MODE_BUSY.
	void set_mode(int value);
	int get_mode(bool now);

	// The target's own target checked first; when the object shown is gone
	// from the database (or going), the target told to let go of its target.
	IObjRW* verify_target();

	// The name of the sub-object picked on the object shown (empty: none).
	void get_picked_name(wchar_t* name);

	// The parts of the object shown (its collision groups and its connected,
	// named attached equipment) by sub-object, each with its engine root
	// instance; their count.
	int list_parts(std::map<unsigned short, INSTANCE_INDEX>& parts);

	// The next / previous of the shown object's parts targeted (wrapping).
	void target_next_part();
	void target_previous_part();

	// The sub-object of the shown object's part of an index, the parts listed
	// anew into the map (SUBOBJ_ID_NONE: no such part).
	unsigned short part_id(std::map<unsigned short, INSTANCE_INDEX>& list, int index)
	{
		list_parts(list);
		int i = 0;
		for (auto it = list.begin(); it != list.end(); ++it, ++i)
		{
			if (index == i)
				return it->first;
		}
		return SUBOBJ_ID_NONE;
	}

	// The scan line's next point (the next of the shown object's hardpoints,
	// in pixels of the view's pane); the scan line drawn over the view.
	void next_scan_point(Vector& point);
	void draw_scan_line();

	// The cargo of the player's target scanned (a ship's only).
	void scan_cargo();

	// The trade with the object shown: given up beyond 1500 of the player's
	// ship; the trade button shown for another player's ship within 1500.
	void update_trade_button();

	// Each second: the names coloured by the shown object's standing, the
	// part buttons, the rank (false with the contact list's switch).
	void update_details(bool full);

	TextControl* nameText;							// "TargetShipName"
	TextControl* subTargetText;						// "SubtargetName"
	ButtonControl* scanButton;						// "TargetScanButton"
	ButtonControl* tractorButton;					// "TargetTractorButton"
	WinControl* tradeButton;						// "TargetTradeButton" (drawn while the parts move)
	WinControl* previousButton;						// "TargetPreviousButton"
	WinControl* nextButton;							// "TargetNextButton"
	ButtonControl* commButton;						// "TargetCommButton"
	ButtonControl* requestGroupButton;				// "TargetRequestGroupButton"
	WinControl* closeButton;						// "TargetCloseButton"
	RenderDisplayList title;						// (infocard 0x60070)
	SubObjectFlash flash;							// the sub-object picked flashing (SUBOBJ_ID_NONE: none)
	float detailsTimer;								// update_details each second (1: at the next frame)
	bool hadObject;									// an object was shown in the last frame
	std::map<unsigned short, INSTANCE_INDEX> parts;			// the shown object's parts (list_parts), for the part keys
	int partIndex;									// the part targeted last
	int partCount;									// how many parts there were
	std::vector<std::string> hardpoints;			// the shown object's hardpoints, for the scan line
	int scanPoints;									// how many of the hardpoints the scan line visits (0: no scan line)
	int scanNext;									// the hardpoint it visits next
	bool scannerOpen;								// the scanner window is open (else no scan line)
	Vector scanFrom;								// the scan line's point moves from here ...
	Vector scanTo;									// ... to here in 0.3 s
	float scanTime;
	bool scanRestart;								// (set while there is no scan line: both points anew)
	Vector scanTrail[10];							// its last points (pixels), oldest first
	int scanCount;
	StaticControl* minimizedFrame;					// "TargetMinimizedFrame"
	ButtonControl* contactListButton;				// "SwitchToContactList" (selected in mode 0)
	ButtonControl* targetButton;					// "SwitchToTarget" (selected in mode 1)
	ButtonControl* nextEnemyButton;					// "NextEnemyButton"
	ButtonControl* formationList;					// "FormationList" (hidden)
	int mode;										// TARGET_MODE_*
	int shownMode;									// the mode the controls were last shown for
	bool formationShown;							// the formation list's switch is shown
	WinControl* rankText;							// "TargetRankText"
	float rankShown;								// the rank last shown (-1 at first)
	float rank;										// the object's toughness
	bool hostile;									// the object shown is hostile (the scan sound when it goes)
	IFont* smallFont;								// "HudSmall"
	IFont* playerNameFont;							// "PlayerName"
	bool firstUpdate;								// the window still to be opened or closed as the interface state says
};

// The window (nullptr: no HUD).
extern HUD_Target* hudTarget;

// The player asked another player to trade (the trade button); cleared when
// the request is answered, withdrawn or given up (IClientPlayer.cpp too).
extern bool tradeRequestSent;

#endif // LANCER_SPACE_HUD_TARGET_H
