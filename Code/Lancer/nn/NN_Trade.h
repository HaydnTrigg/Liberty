#pragma once

#ifndef LANCER_NN_NN_TRADE_H
#define LANCER_NN_NN_TRADE_H

#include <x86math/3dMath.h>

#include "Interface/Event.h"
#include "Interface/WinControl.h"

/*
 * nn/NN_Trade.h
 *
 * The trade window between two players: the player's side, the other
 * player's side and the middle list of what is offered, the money typed in,
 * the infocards of the items picked, the cargo bars of both ships as they
 * would be after the trade and the two acceptances. The window is driven by
 * the server's trade messages (IClientImpl) through the other_* members.
 */

class CTradeEquipList;
class CTradeEquipListLine;
class RichTextWin;
struct ButtonControl;
struct CShip;
struct EquipDesc;
struct ScrollControl;
struct ShipViewControl;
struct StaticControl;
struct TextControl;
struct WinKey;

// The modes of the window's middle (NN_Trade::set_mode).
enum TradeMode : int
{
	TRADE_MODE_NONE				= 1,	// none of its controls
	TRADE_MODE_OFFERS			= 2,	// the list of what is offered, the trade's accept button
	TRADE_MODE_QUANTITY			= 3,	// the line picked with the quantity's controls
	TRADE_MODE_QUANTITY_TYPED	= 4	// (set_mode only) mode 3 for an amount typed: more than fits is refused aloud
};

class NN_Trade : public WinControl, private Event::Handler
{
public:
	// Registered as the open trade window, the members cleared.
	NN_Trade();
	// The three sides deleted, no longer the open window.
	~NN_Trade() override;

	// The set-up: the controls made, the sides filled, the player's ship's
	// cargo, nanobots and shield batteries and their limits.
	bool setup(Win3D* parent, MsgArg param) override;
	// Drawn: the money text's cursor, the controls, the parts of the cargo bars
	// beyond what the ships would hold after the trade darkened.
	void draw() override;
	// A key while the money is typed (mode 3).
	bool on_key(int key, const WinKey& state) override;
	// A hardpoint of the window's model moved by the window's offset, on its
	// plane (z 0); false: none.
	bool get_hardpoint_transform(const char* hardpoint, Transform& transform) override;
	// The buttons: close, the infocards' close buttons, the quantity accepted
	// or rejected, the trade accepted, the lines picked; the scroll bars;
	// WIN_COMMAND_HIDE: the HUD's windows back, the window destroyed.
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// Takes every event.
	bool handle(int event) override;

	// The quantity (within the slider's range) shown with a comma between
	// each three digits.
	void set_money(int money);
	// The middle of the window in a mode (TradeMode).
	void set_mode(int mode);
	// A side's infocard shown for its item picked, or hidden.
	void show_infocard(CTradeEquipList* side, bool show);

	// The other player's item added to his side.
	void add_other_item(const EquipDesc& item);
	// The other player's item (some of it) taken from his side.
	void remove_other_item(const EquipDesc& item);
	// The other player's ship when the trade opens: its hold, nanobots and
	// shield batteries, the pilot's name, its owner.
	void set_other_ship(unsigned int target);
	// The other player's acceptance shown.
	void show_other_acceptance(bool accept);
	// The player's own acceptance shown.
	void show_own_acceptance(bool accept);
	// The other player's money offered.
	void set_other_money(unsigned int money);

private:
	// The line picked dropped (its item, if it is still there, unmarked); the
	// middle back to TRADE_MODE_OFFERS.
	void drop_pick(EquipDesc* item);
	// The cargo both ships would hold after the trade.
	void update_cargo();

public:

	CTradeEquipList* otherSide;				// what the other player offers
	CTradeEquipList* middle;				// what the player offers
	CTradeEquipList* playerSide;			// the player's cash and cargo (what he can offer)
	CTradeEquipListLine* middleLine;		// the item picked, above the quantity's controls
	ButtonControl* closeButton;
	TextControl* quantityTitle;				// "give" or "take"
	ScrollControl* quantitySlider;			// its range bounds the amount typed
	StaticControl* quantityFrame;
	ButtonControl* quantityAccept;
	ButtonControl* quantityReject;
	TextControl* quantityText;
	bool digitTyped;						// (on_key) until then a digit replaces the amount
	int quantity;							// the amount shown (set_money, on_key)
	StaticControl* playerInfoFrame;			// the player's infocard: its frame
	ButtonControl* playerInfoClose;			// its close button
	ShipViewControl* playerInfoModel;		// the item's model
	TextControl* playerInfoTitle;			// its name
	RichTextWin* playerInfoText;			// its text
	StaticControl* otherInfoFrame;			// the other player's infocard (the same)
	ButtonControl* otherInfoClose;
	ShipViewControl* otherInfoModel;
	TextControl* otherInfoTitle;
	RichTextWin* otherInfoText;
	int middleMode;							// TradeMode (set_mode)
	TextControl* playerNameText;
	TextControl* otherNameText;				// (set_other_ship)
	StaticControl* titleFrame;
	StaticControl* titleArrow;
	TextControl* titleText;
	TextControl* playerCargoText;
	StaticControl* playerCargoFull;			// the player's cargo bar (draw darkens what will not be used)
	StaticControl* playerCargoEmpty;
	double playerCargo;						// the cargo the player's ship would hold after the trade
	int playerNanobots;
	int playerNanobotLimit;					// (none: 50000000)
	int playerBatteries;					// shield batteries
	int playerBatteryLimit;					// (none: 50000000)
	TextControl* otherCargoText;
	StaticControl* otherCargoFull;			// the other player's cargo bar
	StaticControl* otherCargoEmpty;
	double otherCargo;						// the cargo the other ship would hold after the trade
	double otherHoldSize;
	int otherNanobots;
	int otherNanobotLimit;					// (none: 50000000)
	int otherBatteries;
	int otherBatteryLimit;					// (none: 50000000)
	int nanobotsOffered;					// by the player
	int batteriesOffered;
	TextControl* playerAcceptText;			// (show_own_acceptance)
	TextControl* otherAcceptText;			// (show_other_acceptance)
	ButtonControl* acceptTradeButton;		// the trade accepted (a frame that is a button)
	TextControl* acceptTradeText;
	CTradeEquipListLine* pickedLine;		// the line picked (set_mode 3)
	EquipDesc* pickedItem;					// its item
	int otherShipID;						// (-1; set_other_ship)
	unsigned int otherOwner;				// the other ship's player
	bool targetWasOpen;						// the HUD's target window was open (setup closes it)
	bool statusWasOpen;						// its status window
	CShip* ownShip;							// the player's ship (setup)
	CShip* otherShip;						// the other ship's Common object (set_other_ship)
};

// The open trade window (null: none).
extern NN_Trade* tradeWindow;

// The open trade requests.
extern int tradeRequests;

#endif // LANCER_NN_NN_TRADE_H
