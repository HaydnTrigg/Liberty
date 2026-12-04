#pragma once

#ifndef LANCER_SPACE_HUD_STATUS_H
#define LANCER_SPACE_HUD_STATUS_H

#include <string>
#include <vector>

#include "cmn/WString.h"
#include "Interface/ButtonMover.h"
#include "space/HUD_Target_Base.h"

/*
 * space/HUD_Status.h
 *
 * The HUD's status window (HUD.ini's [Status]): the player's ship in the
 * view of space/HUD_Target_Base.h, its weapon list (by weapon group, then
 * hardpoint) with the weapon groups and the fire keys, the nanobots' and the
 * shield batteries' buttons and counts, the loot button (the loot near the
 * ship tractored in, the most valuable first), and the texts of the special
 * views: the turret's and the rear view, which take the steering from the
 * HUD while they are on.
 *
 * space/HUD.cpp, space/HUD_Core.cpp, space/HUD_Maneuvers.cpp, space/space.cpp
 * and nn/NN_Trade.cpp use the window through hudStatus.
 */

class INI_Reader;
struct WinEvent;
struct Win3D;

// A weapon of the player's ship as the window lists it.
struct WeaponEntry
{
	WeaponEntry(unsigned short subObj, int ammo, unsigned int idsName, bool active, const char* hardpoint, int group)
		: subObj(subObj), ammo(ammo), idsName(idsName), active(active), hardpoint(hardpoint), group(group)
	{
	}

	unsigned short subObj;					// the launcher's
	int ammo;								// CELauncher::GetAmmoCount
	unsigned int idsName;					// its archetype's
	bool active;
	std::string hardpoint;
	int group;								// its hardpoint's weapon group (find_weapon_group)
};

// A hardpoint's weapon group, once found.
struct HardpointGroup
{
	HardpointGroup(const char* hardpoint, int group) : hardpoint(hardpoint), group(group)
	{
	}

	std::string hardpoint;
	int group;
};

class HUD_Status : public HUD_Target_Base, public ButtonScaler
{
public:
	HUD_Status(INI_Reader& ini);
	~HUD_Status() override;

	// Event::Handler: the fire keys, the weapon groups, the views, the repair
	// and the loot keys.
	bool handle(int event) override;

	// HUDItem: the target watched, and the weapon groups given the ship shown.
	void set_target(IObjRW* object) override;

	// Win3D / WinControl (setup: the constructor calls it)
	bool setup(Win3D* parent, MsgArg param) override;
	bool on_mouse_button(const WinEvent* event) override;
	void update() override;
	void draw() override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// ButtonMover / ButtonScaler
	void MoveDone() override;
	void ScaleDone() override;

	// HUD_Target_Base: the window collapsed or expanded (the buttons moved
	// and scaled); the buttons shown with it.
	void toggle() override;
	void set_buttons(bool on) override;

	// The launcher of the sub-object toggled (a gun that is on aimed at the
	// ship's target and sub-target), and the weapon group stored.
	void toggle_weapon(unsigned short id);

	// The nanobots' and the shield batteries' counts in the cargo shown (999
	// at most).
	void show_repair_counts();

	// The weapon list's rows coloured: an active weapon green, else light
	// blue, blinking under the mouse.
	void color_weapon_rows();

	// The key commands' helpers: the player's equipment of a kind fired; a
	// weapon of the list fired at where the HUD aims; a weapon of the list
	// toggled; a weapon group chosen (the active weapons stored as the
	// current group, the group's weapons on) / stored; a weapon group fired
	// at where the HUD aims (fireAllGroup's: every weapon).
	void fire_kind(unsigned int kind);
	void fire_weapon(unsigned int index);
	void pick_weapon(unsigned int index);
	void choose_group(int group);
	void store_group(int group);
	void fire_group(int group);

	// A hardpoint's weapon group (found once, then kept; 0 without one).
	int find_weapon_group(const char* hardpoint);

	// The player's ship's seeking munitions of a kind fired at where the HUD
	// aims (0 missiles, 1 torpedoes, 2 cruise disruptors).
	void fire_seeking(int kind);

	// The weapons listed again (by group and hardpoint); the list shown from
	// its first row (firstWeapon).
	void list_weapons();
	void show_weapon_list();

	// The special view's texts (the turret's, the rear view, a trade lane or
	// docking) and the cancel text with its key's name.
	void show_mode_texts();

	// The loot within 1000 of the player's ship tractored in, the most
	// valuable first; whether there is loot in range the hold has room for.
	void tractor_loot();
	bool has_loot_in_range();

	bool groupsPending;						// weapon group 0 still to be made or activated (once a ship is shown)
	int fireAllGroup;						// the weapon group that fires every weapon
	WinControl* nameTexts[10];				// the weapon list's rows: the weapon's name ...
	WinControl* numberTexts[10];			// ... its number ...
	WinControl* ammoTexts[10];				// ... and its ammunition
	WinControl* closeButton;				// "StatusCloseButton"
	float refreshTimer;						// the counts and the list each second (1: at the next update)
	std::vector<WeaponEntry> weapons;		// by group, then hardpoint
	WinControl* minimizedFrame;				// "StatusMinimizedFrame"
	int weaponListShown;					// the weapon list is shown (the interface state's bit 4)
	int weaponListState;					// what the rows last showed (weaponListShown)
	WinControl* repairButton;				// "HudRepairButton"
	WinControl* repairCount;				// the nanobots' count
	WinControl* batteryButton;				// "UseBatteryButton"
	WinControl* batteryCount;				// the batteries' count
	bool turretView;						// the turret's view is on
	bool rearView;							// the rear view is on
	WinControl* modeText;					// the special view's text
	WinControl* cancelText;					// its cancel text
	WinControl* weaponScroll;				// "WeaponListScroll"
	unsigned int firstWeapon;				// the first weapon the list shows (its scroll bar)
	bool firstUpdate;						// the window still to be opened or closed as the interface state says
	bool modeTextShown;						// the docking or trade lane text is shown
	WString cancelName;						// the docking target's name (the cancel text)
	WinControl* lootButton;					// "LootButton" (drawn while the parts move)
	std::vector<HardpointGroup> groups;
};

// The window (nullptr: no HUD).
extern HUD_Status* hudStatus;

// The archetypes of nanobots and shield batteries ("ge_s_repair_01",
// "ge_s_battery_01"; nn/NN_Trade.cpp and nn/NN_Inventory.cpp read them too).
extern unsigned int nanobotsID;
extern unsigned int batteriesID;

#endif // LANCER_SPACE_HUD_STATUS_H
