#pragma once

#ifndef LANCER_NN_NN_INVENTORY_H
#define LANCER_NN_NN_INVENTORY_H

#include <vector>

#include <Common/CacheString.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>

#include "Interface/WinControl.h"
#include "nn/InventoryItems.h"

/*
 * nn/NN_Inventory.h
 *
 * The neural net's inventory window: the player's ship (a ship view) and the
 * list of its equipment and cargo in five rows a page under five category
 * tabs, with the item's information, the cargo bar and the jettison dialog.
 * A dealer window (NN_Dealer, private to nn/NN_Inventory.cpp) derives from it
 * and opens beside it; the cargo scanner (NN_Scanner) derives from it too and
 * lists another ship's cargo.
 *
 * Inventory categories (NN_Inventory_GetCategory): 0 weapons (guns, turrets,
 * torpedoes, mine and countermeasure droppers), 1 ammunition, 2 shields and
 * thrusters, 3 internal equipment, 4 the rest, 5 what cannot be traded here.
 *
 * Also FormatNumber, the number format of the neural net's windows.
 */

class NN_Dealer;
class RichTextWin;
struct FLPACKET_REPRELATION;
struct TextControl;

// The inventory categories (NN_Inventory_GetCategory; the window's tabs).
enum InventoryCategory : int
{
	INVENTORY_WEAPONS		= 0,	// guns, turrets, torpedoes, mine and countermeasure droppers
	INVENTORY_AMMO			= 1,
	INVENTORY_EQUIPMENT		= 2,	// shields and thrusters
	INVENTORY_INTERNAL		= 3,	// internal equipment (the cargo bay tab)
	INVENTORY_COMMODITIES	= 4,	// the rest
	INVENTORY_NOT_TRADED	= 5		// cannot be traded here
};

// The dealer window's modes (NN_Inventory_OpenDealer).
enum DealerMode : int
{
	DEALER_NONE			= 0,
	DEALER_COMMODITIES	= 1,
	DEALER_SHIPS		= 2,
	DEALER_EQUIPMENT	= 3
};

// Called once when the inventory window closes, with its closing flag and the
// data given with it (NN_Inventory_OpenDealer).
using InventoryCloseCallback = void (*)(bool closing, MsgArg data);

class NN_Inventory : public WinControl
{
public:
	NN_Inventory();
	// The dealer window destroyed with it (the nav bar's buttons back in
	// place), the neural net's inventory button back in place.
	~NN_Inventory() override;

	// Moved, the dealer window with it.
	void move_to(const Vector& position) override;
	// Set up hidden; the list is refreshed in the next update.
	bool setup(Win3D* parent, MsgArg param) override;
	// Every frame: the children, the list refreshed when asked, the ship's
	// equipment shown, the jettison timer run down.
	void update() override;
	// Every frame: the rows' order and wires, then the cargo bar with what the
	// chosen good would take or free darkened over it.
	void draw() override;
	// 0xEF02 closes the window, 0xEF01 shows it with the dealer window.
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
	// The window's messages: tool tips, the mouse on and off the rows, the
	// hardpoints of the view chosen or dropped on, the buttons.
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// The window's controls made (the dealer's: its own panel).
	virtual void create_controls();
	// True for the cargo scanner: nothing can be jettisoned.
	virtual bool is_scanner();

	// The members reset (the constructor).
	void reset();
	// The jettison dialog shown (the information text hidden) or hidden.
	void show_jettison_dialog(bool show);
	// The window closed: the dealer hidden, the ship's own equipment listed
	// again, the closing callback called once, the window destroyed.
	void close();
	// (The dealer's ship mode, a package chosen) the player's equipment moved
	// onto the new ship, dearest first: each to a free hardpoint for it, else
	// into the hold as far as it takes them.
	void transfer_equipment();
	// A row chosen (-1: the list back at its top): the item shown in the view,
	// the dealer's count for it, the dealer's own choice cleared.
	void select_row(int row);
	// The category tabs drawn selected - the one of the category shown.
	void update_tabs();
	// The chosen item jettisoned (not when mounted): one at once, several
	// through the jettison dialog.
	void jettison();
	// The item chosen (nullptr: none); kept until the choice changes.
	EquipDesc* get_selected_item();
	// The item on a hardpoint of the view chosen: its tab and its row.
	void select_hardpoint(const char* hardpoint);
	// A good's price at the base with its free ammunition (as many rounds as
	// the base has, the hold takes and the player may still carry).
	int get_price_with_ammo(unsigned int good);
	// The dealer's chosen good bought, count of it: mounted or carried, the
	// market and the server told.
	void buy(unsigned int count);
	// An item mounted (unmount 0) or unmounted: weapons and shields on a free
	// hardpoint or into the hold; the view updated.
	void mount_item(EquipDesc* item, int unmount);
	// The dealer's chosen item taken in the count chosen: installed on a free
	// hardpoint, else carried in the hold.
	void take_dealer_item();
	// The information texts cleared and scrolled back.
	void clear_info();
	// The chosen item sold (up to the count held): the cash, the market and
	// the server told, the ship's list again.
	void sell(unsigned int count);
	// The window's controls found by name.
	void find_controls();
	// The item list filled; with ownShip the player's ship and equipment
	// shown again when they changed.
	void fill_list(const EquipDescList* list, bool ownShip);
	// The information of an item (its archetype, or only the infocard ids).
	void show_info(unsigned int archID, int ids);
	// A row of the item list filled - nothing without an archetype or a string;
	// false when the item is not listed. count counts the items so far up. The
	// flags are read as bytes (highlighted may come from a market good's byte).
	bool add_row(unsigned int* count, unsigned int archID, int category, int itemCount, int price, int health,
		bool mountable, bool mounted, bool noPrice, unsigned char highlighted, int ids, int unused, bool showCount);
	// An item's inventory category (5 without one).
	int get_category(const EquipDesc* item);
	// An item of the archetype's class is mounted on the ship.
	bool is_class_mounted(unsigned int archID);
	// A category tab chosen (the dealer's too with dealerToo): the list at its
	// top, nothing chosen, the ship view's mode for the category.
	void select_category(int category, bool dealerToo);
	// The five rows' controls for the items listed (count), the buy, sell,
	// mount and jettison buttons.
	void update_rows(unsigned int count);
	// Nothing chosen: the view without an item, the jettison dialog hidden,
	// the dealer's prices cleared.
	void deselect();

	int tab;								// the category shown (InventoryCategory; the dealer takes its partner's)
	InventoryItems items;
	bool isDealer;							// the window is the dealer's (an NN_Dealer)
	NN_Dealer* dealer;						// the dealer window opened with it
	WinControl* transfer[7];				// the dealer's transfer row: button, view, mesh, name, damage, price, good deal
	WinControl* transferPrice;				// TransferPriceText (hidden with the dealer's message)
	TextControl* title;
	int chosenPrice;						// the chosen row's price, count and archetype (the dealer keeps the
	int chosenCount;						// inventory's)
	unsigned int chosenArch;
	CacheString freeHardpoint;				// a free hardpoint for the dealer's chosen good
	RichTextWin* facts;						// the dealer's three information panes (facts, statistics' names,
	RichTextWin* stats;						// their values); the inventory borrows them
	RichTextWin* values;
	int selected;							// the row chosen (-1: none)
	EquipDescList openingEquipment;			// the player's equipment when the window opened (a used item's price)
	WinControl* cash;						// PlayerCash
	bool traded;							// something was bought or sold: the dealer's buttons off until the
											// player's equipment changes
	bool boughtMountable;					// a weapon / shield was bought: the dealer's choice dropped when no
											// hardpoint is left for it
	unsigned int lastBought;				// the good bought last
	bool boughtCargo;						// something else was bought: the dealer's message cleared ...
	bool boughtCargoListed;					// ... and, once listed, the dealer's choice dropped when it ran out
	unsigned int first;						// the first item shown
	unsigned int count;						// the items listed
	int hoverRow;							// the row under the mouse (-1: none)
	WinControl* scrollBar;
	WinControl* tabs[5];					// the category tabs: weapons, cargo bay, equipment, commodities, ammunition
	WinControl* rowNames[5];				// the five rows' controls
	WinControl* rowViews[5];
	WinControl* rowPrices[5];
	WinControl* rowCounts[5];
	WinControl* rowButtons[5];
	WinControl* rowMeshes[5];
	WinControl* rowDeals[5];
	WinControl* rowDamage[5];
	WinControl* rowMountToggles[5];
	WinControl* rowMissionTexts[5];
	WinControl* jettisonButton;
	WinControl* infoBackground;				// InfoCard_Background
	WinControl* infoName;					// InfoCard_Name: the item's name
	RichTextWin* info;						// the item's information (hidden with the jettison dialog)
	WinControl* infoCard[3];				// InfoCard_Close, InfoCard_View, InfoCard_Scroll
	WinControl* emptyCargoBar;
	WinControl* fullCargoBar;
	WinControl* selectedCargoBar;
	WinControl* closeButton;
	WinControl* cargoLabel;
	bool showShip;							// the ship's information is shown, not an item's
	bool unknown4E1;
	bool unknown4E2;
	bool unknown4E3;						// cleared when the window closes; no jettison while it is set
	bool unknown4E4;						// set when the window opens with a dealer
	bool nothingTraded;						// the closing callback's first argument
	bool chosenTradable;					// the item chosen can be sold at the base
	bool refresh;							// the controls are found and the list refreshed in the next update
	unsigned int shownArch;					// the archetype / infocard whose information is shown
	int shownIds;
	int unknown4F0;
	EquipDesc* selectedItem;				// the item chosen (get_selected_item finds it again when nullptr)
	unsigned char unknown4F8[8];
	InventoryCloseCallback onClose;			// called once when the window closes
	MsgArg onCloseData;						// its second argument (INVENTORY_OPEN's arg1)
	wchar_t buffer[255];					// a text buffer: counts, prices, the cargo bar's tool tip
	wchar_t format[255];					// the cargo bar's tool tip's format (string 0x49B)
	int unknown904;
	int equipmentVersion;					// the player's equipment version listed (-1)
	int collisionGroupsVersion;				// the collision groups' version shown (-1)
	int pendingVolume;						// the volume the chosen item would take or free
	float jettisonTimer;					// run down to 0 after a jettison (no other until then)
	int unknown918;
	WinControl* jettisonDialog[8];			// the jettison dialog's controls (the second the slider, the fourth the count)
	int jettisonCount;						// the count to jettison (1)
	int jettisonMax;						// the count there is (1)
	WinControl* infoTitle;					// Infocard_Title (hidden with the jettison dialog)
	unsigned short chooseID;				// the item to choose when the list is filled next (SUBOBJ_ID_NONE)
	EquipDesc ammoItem;						// the item of an ammunition row without ammunition in the hold
	WinControl* tradeRouteText;				// TradeRouteText: the commodity's bases button's text
	WinControl* tradeRouteButton;			// TradeRouteButton: the commodity's bases
};

// The inventory and dealer windows opened, the dealer in its mode (1, 2
// ships, 3 equipment) on a good - not while a dealer is open. The closing
// callback and its data go to the inventory window (both 0 from the nav bar).
void NN_Inventory_OpenDealer(int mode, InventoryCloseCallback onClose, MsgArg onCloseData, unsigned int good);

// The ship dealer opened on the base's index-th ship package (the first when
// there are fewer).
void NN_Inventory_OpenShipDealer(unsigned int index, InventoryCloseCallback onClose, MsgArg onCloseData);

// An equipment archetype's inventory category (0 - 4; 5 when it cannot be
// traded: no archetype or name, no price at the current base, not a good).
int NN_Inventory_GetCategory(unsigned int archID);

// A gun, mine dropper or countermeasure dropper of the list fires the
// ammunition.
bool NN_Inventory_HasLauncherFor(const EquipDescList& list, unsigned int ammoID);

// The player's feeling towards the faction of the base they are docked at (1
// without one).
float NN_Inventory_GetBaseFeeling();

// The open dealer's reputation taken from the player's reputations the server
// sent: the one with the faction of the base the player is docked at.
void NN_Inventory_SetDealerReputation(const std::vector<FLPACKET_REPRELATION>& feelings);

// A number with thousands separators written into the buffer after an
// optional string resource (prefix 0: none, below 0: string 0x2140). The
// buffer holds 255 characters; the result is the buffer.
wchar_t* FormatNumber(wchar_t* buffer, int value, int prefix);

#endif // LANCER_NN_NN_INVENTORY_H
