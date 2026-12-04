#include <stdio.h>
#include <string.h>
#include <wchar.h>
#include <windows.h>

#include <algorithm>
#include <bit>
#include <iterator>
#include <list>
#include <vector>

#include <Common/Archetype.h>
#include <Common/CacheString.h>
#include <Common/CollisionGroupDesc.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/RenderDisplayList.h>
#include <Common/Reputation.h>
#include <Common/RoomButtonInfo.h>
#include <Common/ShieldEquipConsts.h>
#include <Common/StyleNode.h>
#include <Common/TString.h>
#include <Common/Universe.h>
#include <DALib/DALib.h>
#include <RendComp/IRenderer.h>
#include <RP9/RenderPipeline.h>
#include <Server/IServer.h>

#include "Config.h"
#include "cmn/Font.h"
#include "cmn/OpenGL.h"
#include "cmn/ResourceString.h"
#include "cmn/Timing.h"
#include "gf/LocationController.h"
#include "gf/LocationMarket.h"
#include "gf/NavBar.h"
#include "gf/ShipObject.h"
#include "Interface/ButtonControl.h"
#include "Interface/CargoBarControl.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextWin.h"
#include "Interface/ShipViewControl.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "network/ServerConnect.h"
#include "nn/NN_Buttons.h"
#include "nn/NN_CommodityByBase.h"
#include "nn/NN_Inventory.h"
#include "nn/NN_Messaging.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/PlayerStats.h"
#include "nn/SortedGood.h"
#include "nn/ToolTip.h"
#include "space/GameObject.h"
#include "space/HUD_Status.h"
#include "space/Space.h"
#include "space/WeaponGroups.h"

/*
 * nn/NN_Inventory.cpp
 *
 * The neural net's inventory window and the dealer window that opens beside
 * it at a base's commodity, equipment and ship dealers.
 *
 * The inventory lists the player's ship: in the weapon and equipment tabs the
 * ship's hardpoints first (each with what is mounted on it), then the items
 * of the tab's category, five rows a page; an item can be mounted, unmounted
 * (by its button or by choosing a hardpoint in the ship view) and, in space,
 * jettisoned. The dealer (NN_Dealer) lists the base's goods of its mode - or,
 * at the ship dealer, the new ship's package - and buys and sells between its
 * list and the inventory's (its partner). The two windows share the
 * information panes the dealer makes and the dealer's transfer row.
 *
 * The prices are the base market's (gf/LocationMarket); an item the player
 * already had when the window opened and that does not combine sells at 30
 * percent of its price times its health. Everything bought or sold is asked
 * of the server through nn/Player.
 */

namespace
{
	// The inventory window's own messages (handle_message).
	enum
	{
		INVENTORY_SHOW_PACKAGE		= 0x13,		// arg1: a ship package's good (the dealer's ship mode)
		INVENTORY_HARDPOINT_CHOSEN	= 0x15,		// arg1: an instance of the ship view: the item on its hardpoint chosen
		INVENTORY_HARDPOINT_DROPPED	= 0x16,		// arg1: a hardpoint's name: the item chosen mounted there
		INVENTORY_SET_DEALER_MODE	= 0x47,		// arg1: the dealer's mode (DealerMode)
		INVENTORY_OPEN				= 0x48		// arg1: the closing callback's data, arg2: the callback
	};

	// The rows a page of the lists.
	const int ROWS = 5;

	// Why NN_Dealer::get_buy_count allows none (the dealer's message by it).
	enum BuyLimit
	{
		BUY_OK				= 0,
		BUY_NO_ROOM			= 1,		// the hold is full
		BUY_NO_MONEY		= 2,		// not the money for one
		BUY_NO_SHIP			= 3,
		BUY_HOLD_FULL		= 4,		// (the ship dealer) the hold takes none
		BUY_LOW_RANK		= 5,		// (single player) the player's level is too low
		BUY_LOW_REPUTATION	= 6,		// the base's faction does not like the player enough
		BUY_NO_HARDPOINT	= 7,		// the ship has no hardpoint for it
		BUY_NO_FREE_HARDPOINT = 8,		// every hardpoint for it is taken
		BUY_NANOBOT_LIMIT	= 9,
		BUY_BATTERY_LIMIT	= 10,
		BUY_AMMO_LIMIT		= 11
	};

	// The voice lines of the two windows (Messaging_Say).
	unsigned int VoiceLine(const char* name)
	{
		return CreateID(name);
	}

	MsgArg AsArg(const void* pointer)
	{
		return reinterpret_cast<MsgArg>(pointer);
	}
}

// The dealer window: an inventory window that lists the base's goods of its
// mode (or the ship package of the ship dealer) with its own panel - the
// welcome text, the buy / sell button, the count and the total, the messages
// why nothing can be bought.
class NN_Dealer : public NN_Inventory
{
public:
	// A dealer of commodities until the mode is set; the player's feeling
	// towards the base's faction, the player's stats asked for (their
	// reputations set the dealer's, NN_Inventory_SetDealerReputation).
	NN_Dealer();

	// Shown with its partner: the list of its mode, the panel by what is
	// chosen on either side and what the count allows.
	void update() override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;
	// The dealer's rows, panes and panel.
	void create_controls() override;

	// (The ship dealer) the trade-in: the player's ship's value, the
	// partner's list back to the package's ship and the player's equipment
	// moved onto it.
	void reset_trade_in();
	// A row chosen: the count back to 1, the item shown in the view, the
	// partner's tab and free hardpoint for the good.
	void choose_row(int row);
	// The partner's free hardpoint for the good chosen (weapons and
	// equipment only): where it is mounted when it is bought.
	void update_free_hardpoint();
	// The good of the row chosen (0: none).
	unsigned int get_chosen_good();
	// The base's goods sorted: those the player can buy first, then by name
	// (commodities) or by class, kind and price (equipment).
	void sort_commodities(std::list<const LocationMarketGood*>& goods);
	void sort_equipment(std::list<const LocationMarketGood*>& goods);
	// (The equipment dealer) the player can buy the good here.
	bool can_buy(unsigned int good);
	// A message in place of the trade's controls: the string (with a value:
	// the string formatted with it).
	void show_message(unsigned int ids, int value);
	// (The ship dealer) a ship package shown.
	void show_package(unsigned int good);
	// (The ship dealer) the package bought.
	void buy_ship();
	// How many of a good the player can buy here (0: none, reason says why).
	int get_buy_count(unsigned int good, int* reason);
	// The base's goods of the mode listed.
	void list_goods();

	NN_Inventory* partner;			// the inventory window
	int mode;						// DealerMode
	unsigned int package;			// the ship package shown (its good)
	int unknown980;					// (1)
	bool unknown984;				// (cleared when a row's button is clicked)
	int quantity;					// the count chosen
	bool tradeInPending;			// (the ship dealer) the trade-in is still to be made: no rows
	float reputation;				// the player's reputation with the base's faction
	WinControl* welcomeText;		// shown while something is chosen
	WinControl* welcomeLine;
	WinControl* welcomeHelp;		// (the ship dealer) shown while nothing is chosen on either side
	WinControl* buyText;
	WinControl* buyArrow;
	WinControl* sellText;
	WinControl* sellArrow;
	WinControl* tradeButton;		// BuySellTradeButton
	WinControl* quantityPrompt;
	WinControl* quantitySlider;
	WinControl* quantityText;
	WinControl* quantityPrice;
	WinControl* quantityTotal;
	WinControl* quantityTotalText;
	WinControl* quantityEdit;
	WinControl* transferQuantity;	// the count there can be
	WinControl* messageText;		// ErrorHelp
	WinControl* plusMinus;
	WinControl* continueButton;		// (the ship dealer) the package bought
	WinControl* continueText;
	WinControl* shipBuyProblem;		// (the ship dealer) the cash the package is short of
	WinControl* backButton;			// (the ship dealer) BackToShipDealer
	WinControl* shipPrice;			// (the ship dealer) the package's cost
	bool noneChosen;				// nothing was chosen on either side (true)
	int hullPrice;					// the package's hull's price here
	int tradeInValue;				// the player's ship's value
};

static WINFACTORY<NN_Inventory> inventoryFactory("NN_Inventory");
static WINFACTORY<NN_Dealer> dealerFactory("NN_Dealer");

// The inventory window's category tab, kept while the window is closed.
static int inventoryTab = INVENTORY_WEAPONS;

// The good deal's icons of a dealer's row: sold well, badly, between; bought
// well, badly, between.
static const char* const dealIcons[6] =
{
	"Interface\\NeuroNet\\Inventory\\INV_green_circle.3db",
	"Interface\\NeuroNet\\Inventory\\INV_red_circle.3db",
	"Interface\\NeuroNet\\Inventory\\INV_yellow_circle.3db",
	"Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
	"Interface\\NeuroNet\\Inventory\\INV_red_square.3db",
	"Interface\\NeuroNet\\Inventory\\INV_yellow_square.3db"
};

// An empty hardpoint's information by its group (ShipViewHardpoint::group).
static const int emptyHardpointIds[10] = { 0x38B, 0x38C, 0x394, 0x38F, 0x38D, 0x38E, 0x390, 0x391, 0x392, 0x393 };

// The best special hardpoint type of an equipment: its own, or for a gun the
// largest of the types it takes.
static HpAttachmentType GetBestHardpointType(Archetype::Equipment* arch)
{
	HpAttachmentType type = arch->get_hp_type();
	if (arch->get_class_type() == Archetype::GUN)
	{
		const Archetype::Gun* gun = static_cast<const Archetype::Gun*>(arch);
		const int types = gun->get_number_of_hp_types();
		for (int i = 0; i < types; i++)
		{
			if (gun->get_hp_type_by_index(i) > type)
				type = gun->get_hp_type_by_index(i);
		}
	}
	return type;
}

// The class number of a special hardpoint type (gun, turret, shield: 1 - 10;
// 0 for any other type).
static int GetHardpointClass(HpAttachmentType type)
{
	switch (type)
	{
	case HP_GUN_SPECIAL_1:
	case HP_TURRET_SPECIAL_1:
	case HP_FIGHTER_SHIELD_SPECIAL_1:
	case HP_ELITE_SHIELD_SPECIAL_1:
	case HP_FREIGHTER_SHIELD_SPECIAL_1:
		return 1;
	case HP_GUN_SPECIAL_2:
	case HP_TURRET_SPECIAL_2:
	case HP_FIGHTER_SHIELD_SPECIAL_2:
	case HP_ELITE_SHIELD_SPECIAL_2:
	case HP_FREIGHTER_SHIELD_SPECIAL_2:
		return 2;
	case HP_GUN_SPECIAL_3:
	case HP_TURRET_SPECIAL_3:
	case HP_FIGHTER_SHIELD_SPECIAL_3:
	case HP_ELITE_SHIELD_SPECIAL_3:
	case HP_FREIGHTER_SHIELD_SPECIAL_3:
		return 3;
	case HP_GUN_SPECIAL_4:
	case HP_TURRET_SPECIAL_4:
	case HP_FIGHTER_SHIELD_SPECIAL_4:
	case HP_ELITE_SHIELD_SPECIAL_4:
	case HP_FREIGHTER_SHIELD_SPECIAL_4:
		return 4;
	case HP_GUN_SPECIAL_5:
	case HP_TURRET_SPECIAL_5:
	case HP_FIGHTER_SHIELD_SPECIAL_5:
	case HP_ELITE_SHIELD_SPECIAL_5:
	case HP_FREIGHTER_SHIELD_SPECIAL_5:
		return 5;
	case HP_GUN_SPECIAL_6:
	case HP_TURRET_SPECIAL_6:
	case HP_FIGHTER_SHIELD_SPECIAL_6:
	case HP_ELITE_SHIELD_SPECIAL_6:
	case HP_FREIGHTER_SHIELD_SPECIAL_6:
		return 6;
	case HP_GUN_SPECIAL_7:
	case HP_TURRET_SPECIAL_7:
	case HP_FIGHTER_SHIELD_SPECIAL_7:
	case HP_ELITE_SHIELD_SPECIAL_7:
	case HP_FREIGHTER_SHIELD_SPECIAL_7:
		return 7;
	case HP_GUN_SPECIAL_8:
	case HP_TURRET_SPECIAL_8:
	case HP_FIGHTER_SHIELD_SPECIAL_8:
	case HP_ELITE_SHIELD_SPECIAL_8:
	case HP_FREIGHTER_SHIELD_SPECIAL_8:
		return 8;
	case HP_GUN_SPECIAL_9:
	case HP_TURRET_SPECIAL_9:
	case HP_FIGHTER_SHIELD_SPECIAL_9:
	case HP_ELITE_SHIELD_SPECIAL_9:
	case HP_FREIGHTER_SHIELD_SPECIAL_9:
		return 9;
	case HP_GUN_SPECIAL_10:
	case HP_TURRET_SPECIAL_10:
	case HP_FIGHTER_SHIELD_SPECIAL_10:
	case HP_ELITE_SHIELD_SPECIAL_10:
	case HP_FREIGHTER_SHIELD_SPECIAL_10:
		return 10;
	default:
		return 0;
	}
}

// The name of a special hardpoint type's class (gun, turret, fighter, elite,
// freighter shield; 0: none).
static unsigned int GetHardpointClassName(HpAttachmentType type)
{
	switch (type)
	{
	case HP_GUN_SPECIAL_1:
	case HP_GUN_SPECIAL_2:
	case HP_GUN_SPECIAL_3:
	case HP_GUN_SPECIAL_4:
	case HP_GUN_SPECIAL_5:
	case HP_GUN_SPECIAL_6:
	case HP_GUN_SPECIAL_7:
	case HP_GUN_SPECIAL_8:
	case HP_GUN_SPECIAL_9:
	case HP_GUN_SPECIAL_10:
		return 0x395;
	case HP_TURRET_SPECIAL_1:
	case HP_TURRET_SPECIAL_2:
	case HP_TURRET_SPECIAL_3:
	case HP_TURRET_SPECIAL_4:
	case HP_TURRET_SPECIAL_5:
	case HP_TURRET_SPECIAL_6:
	case HP_TURRET_SPECIAL_7:
	case HP_TURRET_SPECIAL_8:
	case HP_TURRET_SPECIAL_9:
	case HP_TURRET_SPECIAL_10:
		return 0x396;
	case HP_FIGHTER_SHIELD_SPECIAL_1:
	case HP_FIGHTER_SHIELD_SPECIAL_2:
	case HP_FIGHTER_SHIELD_SPECIAL_3:
	case HP_FIGHTER_SHIELD_SPECIAL_4:
	case HP_FIGHTER_SHIELD_SPECIAL_5:
	case HP_FIGHTER_SHIELD_SPECIAL_6:
	case HP_FIGHTER_SHIELD_SPECIAL_7:
	case HP_FIGHTER_SHIELD_SPECIAL_8:
	case HP_FIGHTER_SHIELD_SPECIAL_9:
	case HP_FIGHTER_SHIELD_SPECIAL_10:
		return 0x397;
	case HP_ELITE_SHIELD_SPECIAL_1:
	case HP_ELITE_SHIELD_SPECIAL_2:
	case HP_ELITE_SHIELD_SPECIAL_3:
	case HP_ELITE_SHIELD_SPECIAL_4:
	case HP_ELITE_SHIELD_SPECIAL_5:
	case HP_ELITE_SHIELD_SPECIAL_6:
	case HP_ELITE_SHIELD_SPECIAL_7:
	case HP_ELITE_SHIELD_SPECIAL_8:
	case HP_ELITE_SHIELD_SPECIAL_9:
	case HP_ELITE_SHIELD_SPECIAL_10:
		return 0x398;
	case HP_FREIGHTER_SHIELD_SPECIAL_1:
	case HP_FREIGHTER_SHIELD_SPECIAL_2:
	case HP_FREIGHTER_SHIELD_SPECIAL_3:
	case HP_FREIGHTER_SHIELD_SPECIAL_4:
	case HP_FREIGHTER_SHIELD_SPECIAL_5:
	case HP_FREIGHTER_SHIELD_SPECIAL_6:
	case HP_FREIGHTER_SHIELD_SPECIAL_7:
	case HP_FREIGHTER_SHIELD_SPECIAL_8:
	case HP_FREIGHTER_SHIELD_SPECIAL_9:
	case HP_FREIGHTER_SHIELD_SPECIAL_10:
		return 0x399;
	default:
		return 0;
	}
}

// The ammunition a launcher of the archetype fires (a gun, mine dropper or
// countermeasure dropper; 0: none).
static unsigned int GetLauncherAmmo(unsigned int archID)
{
	Archetype::Equipment* arch = Archetype::GetEquipment(archID);
	if (arch == nullptr)
		return 0;
	const Archetype::AClassType type = arch->get_class_type();
	if (type != Archetype::GUN && type != Archetype::MINE_DROPPER && type != Archetype::COUNTER_MEASURE_DROPPER)
		return 0;
	const Archetype::Launcher* launcher = static_cast<const Archetype::Launcher*>(arch);
	if (launcher->projectileArchID.IsEmpty())
		return 0;
	return launcher->projectileArchID.get_id();
}

// A gun fires munitions that need no ammunition: it goes into the weapon
// groups when it is mounted.
static bool FiresWithoutAmmo(unsigned int archID)
{
	Archetype::Equipment* arch = Archetype::GetEquipment(archID);
	if (arch == nullptr || arch->get_class_type() != Archetype::GUN)
		return false;
	const Archetype::Launcher* launcher = static_cast<const Archetype::Launcher*>(arch);
	if (launcher->projectileArchID.IsEmpty())
		return false;
	const Archetype::Munition* ammo =
		static_cast<const Archetype::Munition*>(Archetype::GetEquipmentByName(launcher->projectileArchID));
	return ammo != nullptr && !ammo->requiresAmmo;
}

// An equipment archetype's volume (0 without one).
static float GetArchVolume(unsigned int archID)
{
	Archetype::Equipment* arch = Archetype::GetEquipment(archID);
	return arch != nullptr ? arch->volume : 0.0f;
}

// A good's volume (0 without an equipment archetype).
static float GetGoodVolume(unsigned int good)
{
	const unsigned int archID = Good2Arch(good);
	return archID != 0 ? GetArchVolume(archID) : 0.0f;
}

// The used price of an item bought back: 30 percent of the price, rounded.
static int UsedPrice(int price)
{
	return static_cast<int>(price * 0.3f + 0.49999f);
}

// The player's ship's equipment asked of the server and loaded onto the
// room's ship (a base only).
static void SendEquipment(const EquipDescList& equipment)
{
	if (!Player_InBase())
		return;
	Player_ReqEquipment(equipment);
	ShipObject* ship = ShipObject_GetPlayer();
	if (ship != nullptr)
	{
		ship->set_equipment(&equipment);
		ship->load();
	}
}

// A rich text window's text replaced by the list, scrolled back.
static void SetRichText(RichTextWin* window, const RenderDisplayList& list)
{
	window->set_scroll(0, 0);
	window->clear();
	window->append(list);
}

// ---- Free functions ---------------------------------------------------------

wchar_t* FormatNumber(wchar_t* buffer, int value, int prefix)
{
	if (prefix < 0)
		prefix = 0x2140;
	else if (prefix == 0)
		buffer[0] = 0;
	if (prefix != 0)
		LoadResourceString(resourceModule, prefix, buffer, 255);
	if (value == 0)
		return wcscat(buffer, L"0");
	if (value < 0)
		wcscat(buffer, L"-");

	wchar_t text[64];
	unsigned int rest = value < 0 ? 0u - static_cast<unsigned int>(value) : static_cast<unsigned int>(value);
	unsigned int divisor = 1000000;
	bool started = false;
	do
	{
		if (rest >= divisor || started)
		{
			const unsigned int part = rest / divisor;
			if (started)
				swprintf(text, std::size(text), L"%03u", part);
			else
				swprintf(text, std::size(text), L"%u", part);
			wcscat(buffer, text);
			if (divisor > 1)
				wcscat(buffer, L",");
			rest -= part * divisor;
			started = true;
		}
		divisor /= 1000;
	}
	while (divisor > 0);

	// (The shipped function returns nothing here; no caller reads it.)
	return buffer;
}

void NN_Inventory_OpenDealer(int mode, InventoryCloseCallback onClose, MsgArg onCloseData, unsigned int good)
{
	if (Win3D_Find("NN_Dealer") != nullptr)
		return;

	Win3D* window = Win3D_Find("NN_Inventory");
	bool created = false;
	if (window == nullptr || window->closed)
	{
		window = Win3D_CreateWindow("NN_Inventory", "NN_Inventory", NeuroNet_GetButton(USER_INVENTORY), 0);
		if (window == nullptr)
			return;
		window->hide();
		created = true;
	}
	NeuroNet_SetWindowPosition(USER_INVENTORY, Vector(-0.64f, 0.33f, -1.288f));
	openMainButton->use_info_card();

	NN_Inventory* inventory = static_cast<NN_Inventory*>(window->as_control());
	Win3D* dealer = Win3D_CreateWindow("NN_Dealer", "NN_Dealer", inventory->parent, 0);
	if (dealer != nullptr)
	{
		dealer->hide();
		inventory->dealer = static_cast<NN_Dealer*>(dealer->as_control());
		inventory->handle_message(INVENTORY_SET_DEALER_MODE, mode, 0);
		inventory->dealer->find_controls();
		if (created)
			inventory->find_controls();
		if (inventory->dealer != nullptr)
		{
			inventory->dealer->partner = inventory;
			inventory->dealer->hide();
		}
	}
	inventory->handle_message(INVENTORY_OPEN, onCloseData, reinterpret_cast<MsgArg>(onClose));
	inventory->handle_message(INVENTORY_SHOW_PACKAGE, good, 0);
}

void NN_Inventory_OpenShipDealer(unsigned int index, InventoryCloseCallback onClose, MsgArg onCloseData)
{
	LocationMarket* market = locationController.get_market(locationController.base);
	std::list<const LocationMarketGood*> goods;
	market->find_goods(goods, GoodInfo::SHIP);
	if (goods.empty())
		return;

	const LocationMarketGood* good = goods.front();
	unsigned int i = 0;
	for (const LocationMarketGood* package : goods)
	{
		if (i++ == index)
		{
			good = package;
			break;
		}
	}
	NN_Inventory_OpenDealer(DEALER_SHIPS, onClose, onCloseData, good->info.goodID);
}

int NN_Inventory_GetCategory(unsigned int archID)
{
	Archetype::Equipment* arch = Archetype::GetEquipment(archID);
	if (arch == nullptr || arch->idsName == 0)
		return INVENTORY_NOT_TRADED;

	if (locationController.base != 0)
	{
		LocationMarket* market = locationController.get_market(locationController.base);
		if (market != nullptr && market->get_price(Arch2Good(archID)) == 0.0f)
			return INVENTORY_NOT_TRADED;
	}
	if (GoodList::find_by_id(Arch2Good(archID)) == nullptr)
		return INVENTORY_NOT_TRADED;

	switch (arch->get_hp_type())
	{
	case HP_GUN:
	case HP_TORPEDO:
	case HP_MINE_DROPPER:
	case HP_COUNTERMEASURE_DROPPER:
	case HP_TURRET:
	case HP_GUN_SPECIAL_1:
	case HP_GUN_SPECIAL_2:
	case HP_GUN_SPECIAL_3:
	case HP_GUN_SPECIAL_4:
	case HP_GUN_SPECIAL_5:
	case HP_GUN_SPECIAL_6:
	case HP_GUN_SPECIAL_7:
	case HP_GUN_SPECIAL_8:
	case HP_GUN_SPECIAL_9:
	case HP_GUN_SPECIAL_10:
	case HP_TURRET_SPECIAL_1:
	case HP_TURRET_SPECIAL_2:
	case HP_TURRET_SPECIAL_3:
	case HP_TURRET_SPECIAL_4:
	case HP_TURRET_SPECIAL_5:
	case HP_TURRET_SPECIAL_6:
	case HP_TURRET_SPECIAL_7:
	case HP_TURRET_SPECIAL_8:
	case HP_TURRET_SPECIAL_9:
	case HP_TURRET_SPECIAL_10:
	case HP_TORPEDO_SPECIAL_1:
	case HP_TORPEDO_SPECIAL_2:
		return INVENTORY_WEAPONS;
	case HP_AMMO:
		return INVENTORY_AMMO;
	case HP_SHIELD_GENERATOR:
	case HP_FIGHTER_SHIELD_GENERATOR:
	case HP_ELITE_SHIELD_GENERATOR:
	case HP_FREIGHTER_SHIELD_GENERATOR:
	case HP_THRUSTER:
	case HP_FIGHTER_SHIELD_SPECIAL_1:
	case HP_FIGHTER_SHIELD_SPECIAL_2:
	case HP_FIGHTER_SHIELD_SPECIAL_3:
	case HP_FIGHTER_SHIELD_SPECIAL_4:
	case HP_FIGHTER_SHIELD_SPECIAL_5:
	case HP_FIGHTER_SHIELD_SPECIAL_6:
	case HP_FIGHTER_SHIELD_SPECIAL_7:
	case HP_FIGHTER_SHIELD_SPECIAL_8:
	case HP_FIGHTER_SHIELD_SPECIAL_9:
	case HP_FIGHTER_SHIELD_SPECIAL_10:
	case HP_ELITE_SHIELD_SPECIAL_1:
	case HP_ELITE_SHIELD_SPECIAL_2:
	case HP_ELITE_SHIELD_SPECIAL_3:
	case HP_ELITE_SHIELD_SPECIAL_4:
	case HP_ELITE_SHIELD_SPECIAL_5:
	case HP_ELITE_SHIELD_SPECIAL_6:
	case HP_ELITE_SHIELD_SPECIAL_7:
	case HP_ELITE_SHIELD_SPECIAL_8:
	case HP_ELITE_SHIELD_SPECIAL_9:
	case HP_ELITE_SHIELD_SPECIAL_10:
	case HP_FREIGHTER_SHIELD_SPECIAL_1:
	case HP_FREIGHTER_SHIELD_SPECIAL_2:
	case HP_FREIGHTER_SHIELD_SPECIAL_3:
	case HP_FREIGHTER_SHIELD_SPECIAL_4:
	case HP_FREIGHTER_SHIELD_SPECIAL_5:
	case HP_FREIGHTER_SHIELD_SPECIAL_6:
	case HP_FREIGHTER_SHIELD_SPECIAL_7:
	case HP_FREIGHTER_SHIELD_SPECIAL_8:
	case HP_FREIGHTER_SHIELD_SPECIAL_9:
	case HP_FREIGHTER_SHIELD_SPECIAL_10:
		return INVENTORY_EQUIPMENT;
	case HP_INTERNAL:
		return INVENTORY_INTERNAL;
	default:
		return INVENTORY_COMMODITIES;
	}
}

bool NN_Inventory_HasLauncherFor(const EquipDescList& list, unsigned int ammoID)
{
	for (const EquipDesc& item : list.equip)
	{
		Archetype::Equipment* arch = Archetype::GetEquipment(item.get_arch_id());
		if (arch == nullptr)
			continue;
		const Archetype::AClassType type = arch->get_class_type();
		if (type != Archetype::GUN && type != Archetype::MINE_DROPPER && type != Archetype::COUNTER_MEASURE_DROPPER)
			continue;
		const Archetype::Launcher* launcher = static_cast<const Archetype::Launcher*>(arch);
		if (launcher->projectileArchID.IsEmpty())
			continue;
		Archetype::Equipment* ammo = Archetype::GetEquipmentByName(launcher->projectileArchID);
		if (ammo != nullptr && ammo->archID.get_id() == ammoID)
			return true;
	}
	return false;
}

// The faction of the base the player is docked at (false: none - no system,
// or no object of it the player docks with).
static bool GetBaseFaction(unsigned int& faction)
{
	const Universe::ISystem* system = Universe::get_system(Player_GetSystem());
	if (system == nullptr)
		return false;

	const unsigned int base = *Player_GetBase();
	Universe::ISystem::Object object;
	const unsigned int count = system->get_object_count();
	for (unsigned int i = 0; i < count; i++)
	{
		if (system->get_object(i, object) && object.dockWith == base)
		{
			faction = Reputation::get_id(TString<16>(object.reputation.data));
			return true;
		}
	}
	return false;
}

float NN_Inventory_GetBaseFeeling()
{
	unsigned int faction;
	if (!GetBaseFaction(faction))
		return 1.0f;

	const int reputation = Player_GetReputation();
	float feeling;
	if (Reputation::Vibe::GetGroupFeelingsTowards(reputation, faction, feeling) == 0)
		return feeling;
	return 1.0f;
}

void NN_Inventory_SetDealerReputation(const std::vector<FLPACKET_REPRELATION>& feelings)
{
	NN_Dealer* dealer = static_cast<NN_Dealer*>(Win3D_Find("NN_Dealer"));
	if (dealer == nullptr)
		return;

	unsigned int faction;
	if (!GetBaseFaction(faction) || faction == static_cast<unsigned int>(-1))
		return;
	for (const FLPACKET_REPRELATION& feeling : feelings)
	{
		if (feeling.group == faction)
		{
			dealer->reputation = feeling.feeling;
			return;
		}
	}
}

// ---- NN_Inventory -----------------------------------------------------------

NN_Inventory::NN_Inventory()
{
	reset();
}

NN_Inventory::~NN_Inventory()
{
	if (dealer != nullptr)
	{
		Win3D_SetParent(dealer, nullptr);
		Win3D_Destroy(dealer);
		dealer = nullptr;
		NavBar_RestoreEntries();
	}
	NeuroNet_SetWindowPosition(USER_INVENTORY, Vector(0.0f, 0.076f, -1.288f));
}

void NN_Inventory::reset()
{
	first = 0;
	count = static_cast<unsigned int>(-1);
	selected = -1;
	hoverRow = -1;
	selectedItem = nullptr;
	scrollBar = nullptr;
	cash = nullptr;
	for (WinControl*& control : tabs)
		control = nullptr;
	jettisonButton = nullptr;
	infoBackground = nullptr;
	infoName = nullptr;
	info = nullptr;
	for (WinControl*& control : infoCard)
		control = nullptr;
	emptyCargoBar = nullptr;
	selectedCargoBar = nullptr;
	fullCargoBar = nullptr;
	closeButton = nullptr;
	for (int i = 0; i < ROWS; i++)
	{
		rowNames[i] = nullptr;
		rowViews[i] = nullptr;
		rowPrices[i] = nullptr;
		rowCounts[i] = nullptr;
		rowButtons[i] = nullptr;
		rowMeshes[i] = nullptr;
		rowDeals[i] = nullptr;
		rowMissionTexts[i] = nullptr;
		rowDamage[i] = nullptr;
		rowMountToggles[i] = nullptr;
	}
	equipmentVersion = -1;
	collisionGroupsVersion = -1;
	unknown4E1 = false;
	unknown4E2 = false;
	unknown4E3 = false;
	unknown4E4 = false;
	nothingTraded = false;
	showShip = false;
	chosenTradable = false;
	refresh = false;
	isDealer = false;
	unknown4F0 = 0;
	dealer = nullptr;
	unknown904 = 0;
	onClose = nullptr;
	for (WinControl*& control : transfer)
		control = nullptr;
	chosenPrice = 0;
	chosenCount = 0;
	pendingVolume = 0;
	chosenArch = 0;
	cargoLabel = nullptr;
	jettisonTimer = 0.0f;
	unknown918 = 0;
	facts = nullptr;
	stats = nullptr;
	values = nullptr;
	for (WinControl*& control : jettisonDialog)
		control = nullptr;
	jettisonCount = 1;
	jettisonMax = 1;
	infoTitle = nullptr;
	chooseID = SUBOBJ_ID_NONE;
	boughtMountable = false;
	traded = false;
	boughtCargo = false;
	boughtCargoListed = false;
	shownArch = 0;
	shownIds = 0;
	tradeRouteButton = nullptr;
	tradeRouteText = nullptr;
}

// The controls of the window: the title, the cash, the five rows, the scroll
// bar, the category tabs, the cargo bars, the ship view; alone (not the
// dealer's partner) the information card with its text and close button and
// the commodity's bases button; outside a base the jettison button and its
// dialog. Beside a dealer the window takes the big information card and moves
// its prices for the commodity dealer's good deal icons.
void NN_Inventory::create_controls()
{
	char name[256];
	bool showTabs = true;
	bool commodityTab = true;
	Vector origin(0.0f, 0.0f, 0.0f);
	Vector tabOrigin(0.0f, 0.0f, 0.0f);
	bool alone = false;
	float priceOffset = 0.025f;
	if (dealer != nullptr)
	{
		set_model("Interface\\NeuroNet\\Inventory\\INV_biginforcard.cmp", nullptr);
		size = WinSize(0.66f, 0.397f, 0.0f);
		mouseAreaOffset = Vector(0.64f, -0.398f, 0.0f);
		if (dealer->mode == DEALER_COMMODITIES)
		{
			commodityTab = showTabs = false;
			priceOffset = 0.0f;
		}
		else if (dealer->mode == DEALER_EQUIPMENT)
			commodityTab = false;
	}
	else if (!isDealer)
	{
		set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", nullptr);
		closeButton = create_button_control("Inventory_Close", "Interface\\NeuroNet\\Inventory\\x.3db", nullptr,
			"ui_select_item", nullptr, Vector(0.401f, 0.237f, 0.0f), nullptr, Vector(0.02f, 0.02f, 0.0f), false, true,
			false, false, IDS_CLOSE, 0, 0);
		size.set(&object);
		origin = Vector(-0.43f, 0.258f, 0.0f);
		tabOrigin = Vector(-0.43f, 0.244f, 0.0f);
		alone = true;
	}
	if (Player_GetShipArch() == 0 && dealer == nullptr)
		commodityTab = showTabs = false;

	if (alone)
		create_text("PlayerTitle", "PageHeader", Vector(-0.42f, 0.261f, 0.0f), nullptr, 0.839f, 0.03f, 1.65f, 0x213F, 1,
			0, true);
	else
		create_text("PlayerTitle", "PageHeader", origin + Vector(0.219f, -0.039f, 0.0f), nullptr, 0.394f, 0.03f, 1.65f,
			0x213F, 1, 0, false);
	create_text("PlayerCash", "SubHeader", origin + Vector(0.219f, -0.072f, 0.0f), nullptr, 0.394f, 0.03f, 1.4f, 0, 1,
		0, false);

	for (int i = 0; i < ROWS; i++)
	{
		const int row = i + 1;
		const float y = i * -0.068f;
		sprintf(name, "ItemButton%d", row);
		create_button(name, "ui_item_select", origin + Vector(0.067f, y - 0.131f, 0.0f), Vector(0.035f, 0.0335f, 0.0f),
			false, false, 0, 0, 0);
		sprintf(name, "ItemView0%d", row);
		create_button(name, "ui_item_select", origin + Vector(0.248f, y - 0.131f, 0.0f), Vector(0.138f, 0.034f, 0.0f),
			false, false, 0, 0, 0);
		sprintf(name, "ItemMesh%d", row);
		create_static(name, "equipment\\models\\weapons\\li_rad_launcher.cmp", origin + Vector(0.067f, y - 0.131f, 0.0f),
			nullptr, Vector(0.036f, 0.041f, 0.0f), false, false, false, true, true, true, true, 0x50, 0, false,
			Vector(0.0f, 0.0f, 0.0f));
		sprintf(name, "ItemName0%d", row);
		create_text(name, "ItemName", origin + Vector(0.256f, y - 0.118f, 0.0f), nullptr, 0.27f, 0.04f, 1.5f, 0, 0, 0,
			false);
		sprintf(name, "ItemQuantity0%d", row);
		create_text(name, "ItemName", origin + Vector(0.171f, y - 0.148f, 0.0f), nullptr, 0.1f, 0.04f, 1.5f, 0, 0, 0xBCF,
			false);
		sprintf(name, "EquipToggle%d", row);
		create_toggle_button(name, "Interface\\neuronet\\inventory\\unmount.3db",
			"Interface\\neuronet\\inventory\\mount.3db", nullptr, nullptr, origin + Vector(0.047f, y - 0.11f, 0.001f),
			nullptr, Vector(0.012f, 0.012f, 0.0f), false, false, false, false, 0x426, 0x425);
		sprintf(name, "ItemDamage%d", row);
		create_cargobar(name, "", origin + Vector(0.067f, y - 0.158f, 0.001f), nullptr, Vector(0.03f, 0.003f, 0.0f),
			true, 0x43C, colorGreen, colorGreen);
		sprintf(name, "ItemPrice0%d", row);
		create_text(name, "ItemName", origin + Vector(priceOffset + 0.293f, y - 0.152f, 0.0f), nullptr, 0.12f, 0.04f,
			1.5f, 0xBD4, 2, 0xBD4, false);
		if (dealer != nullptr && dealer->mode == DEALER_COMMODITIES)
		{
			sprintf(name, "ItemGoodDeal0%d", row);
			create_static(name, "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
				origin + Vector(0.365f, y - 0.148f, 0.001f), nullptr, Vector(0.012f, 0.012f, 0.0f), false, false, false,
				true, false, false, true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));
		}
		sprintf(name, "CargoMissionText%d", row);
		rowMissionTexts[i] = create_text(name, "ItemName", origin + Vector(0.183f, y - 0.131f, 0.0f), nullptr, 0.17f,
			0.04f, 1.5f, 0, 2, 0, true);
	}
	if (alone)
		create_rich_text("InfoCard_Info", 0.36f, 0.31f, Vector(0.027f, 0.151f, 0.0f), true);
	create_scroll("Inventory_Scroll", origin + Vector(0.3989f, -0.099f, 0.0f), 0.019f, 0.335f, 0, ROWS, ROWS, false);

	if (showTabs)
	{
		create_button_control("Filter_Weapons", "Interface\\NeuroNet\\Inventory\\weaponsicon.3db", nullptr,
			"ui_filter_select", nullptr, tabOrigin + Vector(0.226f, -0.463f, 0.0f), nullptr, Vector(0.017f, 0.017f, 0.0f),
			false, true, false, false, 0x2135, 0, 0);
		create_button_control("Filter_Ammo", "Interface\\NeuroNet\\Inventory\\ammo.3db", nullptr, "ui_filter_select",
			nullptr, tabOrigin + Vector(0.26f, -0.463f, 0.0f), nullptr, Vector(0.017f, 0.017f, 0.0f), false, true, false,
			false, 0x214A, 0, 0);
		create_button_control("Filter_Equipment", "Interface\\NeuroNet\\Inventory\\equipmenticon.3db", nullptr,
			"ui_filter_select", nullptr, tabOrigin + Vector(0.294f, -0.463f, 0.0f), nullptr, Vector(0.017f, 0.017f, 0.0f),
			false, true, false, false, 0x2142, 0, 0);
		create_button_control("Filter_CargoBay", "Interface\\NeuroNet\\Inventory\\cargobay.3db", nullptr,
			"ui_filter_select", nullptr, tabOrigin + Vector(0.33f, -0.463f, 0.0f), nullptr, Vector(0.017f, 0.017f, 0.0f),
			false, true, false, false, 0x2141, 0, 0);
	}
	if (commodityTab)
		create_button_control("Filter_Commodity", "Interface\\NeuroNet\\Inventory\\commodities.3db", nullptr,
			"ui_filter_select", nullptr, tabOrigin + Vector(0.364f, -0.463f, 0.0f), nullptr, Vector(0.017f, 0.017f, 0.0f),
			false, true, false, false, 0x2138, 0, 0);
	if (alone)
	{
		tradeRouteButton = create_button("TradeRouteButton", "ui_item_select", origin + Vector(0.641f, -0.455f, 0.0f),
			Vector(0.146f, 0.026f, 0.0f), false, false, 0x3D4, 0, 0);
		tradeRouteText = create_text("TradeRouteText", "ButtonText", origin + Vector(0.54f, -0.433f, 0.0f), nullptr,
			0.201f, 0.06f, 1.6f, 0x3DC, 1, 0, true);
	}

	if (Player_GetShipArch() != 0)
	{
		const Vector barPosition = tabOrigin + Vector(0.0984f, -0.453f, 0.0f);
		fullCargoBar = create_static("Full_Cargobar", "Interface\\NeuroNet\\Inventory\\cargofull.3db", barPosition,
			nullptr, Vector(0.06f, 0.014f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
			Vector(0.0f, 0.0f, 0.0f));
		fullCargoBar->toolTip = 0x43B;
		emptyCargoBar = create_static("Empty_Cargobar", "Interface\\NeuroNet\\Inventory\\cargoempty.3db", barPosition,
			nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
			Vector(0.0f, 0.0f, 0.0f));
		emptyCargoBar->handle_message(WIN_HIDE, 1, 0);
		selectedCargoBar = create_static("SelectedCargobar", "Interface\\NeuroNet\\Inventory\\cargoselected.3db",
			barPosition, nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
			Vector(0.0f, 0.0f, 0.0f));
		selectedCargoBar->handle_message(WIN_HIDE, 1, 0);
		cargoLabel = create_text("CargoLabel", "Normal", tabOrigin + Vector(0.166f, -0.489f, 0.0f), nullptr, 0.26f, 0.06f,
			1.5f, 0x43B, 0, 0, false);
	}
	create_ship_view("ShipView_Control", Vector(0.0f, 0.0f, 0.0f), origin + Vector(0.25f, -0.245f, 0.0f),
		Vector(0.0f, 0.0f, 0.0f), Vector(0.13f, -0.147f, 0.0f), nullptr, false, false, colorLightBlueAlpha,
		RGBA(0xFF, 0xFF, 0xFF, 0xFF))->hide();
	if (Player_GetShipArch() != 0)
	{
		if (alone)
			infoTitle = create_text("Infocard_Title", "SubHeader", Vector(0.027f, 0.202f, 0.0f), nullptr, 0.364f, 0.016f,
				1.4f, 0x387, 1, 0, true);
		else if (dealer != nullptr && dealer->mode != DEALER_COMMODITIES)
			create_button_control("ShipView_Info", "Interface\\NeuroNet\\Inventory\\question.3db", nullptr,
				"ui_open_infocard", nullptr, Vector(0.478f, -0.424f, 0.388f), nullptr, Vector(0.012f, 0.012f, 0.0f), false,
				true, false, false, 0xBC4, 0, 0);
	}
	if (locationController.base != 0)
		return;

	create_button_control("JettisonButton", "Interface\\NeuroNet\\Inventory\\INV_dump.3db", nullptr, "ui_item_select",
		nullptr, origin + Vector(0.42f, -0.076f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true, false, false,
		0xBC6, 0, 0);
	jettisonDialog[0] = create_text("Inv_Jettison_Title", "SubHeader", origin + Vector(0.62f, -0.121f, 0.0f), nullptr,
		0.26f, 0.016f, 1.4f, 0x638, 1, 0, false);
	UIScroll* slider = create_scroll("JettisonQuantitySlider", origin + Vector(0.494f, -0.182f, 0.0f), 0.253f, 0.019f,
		0, ROWS, 1, true);
	jettisonDialog[1] = slider;
	slider->discrete = true;
	slider->page = 1.0f;
	jettisonDialog[2] = create_text("JettisonQuantityText", "Normal", origin + Vector(0.706f, -0.258f, 0.0f), nullptr,
		0.384f, 0.06f, 1.6f, 0x47A, 0, 0, false);
	jettisonDialog[3] = create_edit("JettisonQuantityEdit", "Normal", origin + Vector(0.864f, -0.258f, 0.0f), nullptr,
		0.384f, 0.06f, 1.6f, 0, 0, 0);
	jettisonDialog[3]->handle_message(EDIT_SET_ACTIVE, 1, 8);
	jettisonDialog[3]->handle_message(EDIT_SET_DIGITS, 1, 0);
	jettisonDialog[4] = create_button("JettisonCancelButton", "ui_item_select", origin + Vector(0.621f, -0.319f, 0.0f),
		Vector(0.104f, 0.026f, 0.0f), false, false, 0x639, 0, 0);
	jettisonDialog[5] = create_text("JettisonCancelText", "ButtonText", origin + Vector(0.52f, -0.297f, 0.0f), nullptr,
		0.201f, 0.06f, 1.6f, IDS_CANCEL, 1, 0, true);
	jettisonDialog[6] = create_button("JettisonAcceptButton", "ui_item_select", origin + Vector(0.621f, -0.391f, 0.0f),
		Vector(0.104f, 0.026f, 0.0f), false, false, 0x63A, 0, 0);
	jettisonDialog[7] = create_text("JettisonAcceptText", "ButtonText", origin + Vector(0.52f, -0.369f, 0.0f), nullptr,
		0.201f, 0.06f, 1.6f, 0x2146, 1, 0, true);
	jettisonCount = 1;
	jettisonMax = 100;
	show_jettison_dialog(false);
}

void NN_Inventory::deselect()
{
	selected = -1;
	selectedItem = nullptr;
	items.show(nullptr, false, INVENTORY_NOT_TRADED);
	show_jettison_dialog(false);
	if (dealer != nullptr)
	{
		dealer->shownArch = 0;
		dealer->shownIds = 0;
	}
}

void NN_Inventory::show_jettison_dialog(bool show)
{
	if (jettisonDialog[0] == nullptr)
		return;

	for (WinControl* control : jettisonDialog)
	{
		if (show)
			control->show();
		else
			control->hide();
	}
	if (info != nullptr && infoTitle != nullptr)
	{
		if (show)
		{
			info->hide();
			infoTitle->hide();
		}
		else
		{
			info->show();
			infoTitle->show();
		}
	}
}

bool NN_Inventory::is_scanner()
{
	return false;
}

// The rows' controls drawn above the others while the mouse is on the row
// (order 1) or the row is chosen (order 2). Then, with the cargo bars, the
// part of the hold that is free darkened over the full bar - and the volume
// the dealer's chosen good would take (or, with nothing chosen, the part
// of the hold it would free) darkened over the selected bar.
void NN_Inventory::draw()
{
	if (!GetConfigOption(CONFIG_HUD) || refresh)
		return;

	int hover = -1;
	if (hoverRow >= 0)
	{
		hover = hoverRow - first;
		if (hover < 0 || hover >= ROWS)
			hover = -1;
	}
	int shown = -1;
	if (selected >= 0)
	{
		shown = selected - first;
		if (shown < 0 || shown >= ROWS)
			shown = -1;
	}
	for (Win3D* window = child; window != nullptr; window = window->next)
	{
		window->zOrder = 0;
		if (hover >= 0)
		{
			WinControl* control = window->as_control();
			if (control == rowButtons[hover] || control == rowViews[hover] || control == rowDamage[hover] ||
				control == rowMountToggles[hover] || control == rowMeshes[hover])
				window->zOrder = 1;
		}
		if (shown >= 0)
		{
			WinControl* control = window->as_control();
			if (control == rowButtons[shown] || control == rowViews[shown] || control == rowDamage[shown] ||
				control == rowMountToggles[shown] || control == rowMeshes[shown])
				window->zOrder = 2;
		}
	}
	WireControls_ShareSides(reinterpret_cast<WireButtonControl**>(rowButtons), ROWS);
	WireControls_ShareSides(reinterpret_cast<WireButtonControl**>(rowViews), ROWS);
	WinControl::draw();

	if (emptyCargoBar == nullptr || fullCargoBar == nullptr || selectedCargoBar == nullptr)
		return;

	int freed = 0;
	if (pendingVolume == 0 && dealer != nullptr && dealer->chosenArch != 0)
	{
		Archetype::Equipment* arch = Archetype::GetEquipment(dealer->chosenArch);
		if (arch != nullptr)
		{
			if (selected != -1)
			{
				pendingVolume = static_cast<int>(dealer->quantity * arch->volume);
				if (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT)
				{
					EquipDesc* item = get_selected_item();
					if (isDealer || (item != nullptr && item->is_equipped()))
						pendingVolume = 0;
				}
			}
			else
			{
				pendingVolume = 0;
				if (*freeHardpoint.value == 0)
					freed = static_cast<int>(dealer->quantity * arch->volume);
				if (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT)
					freed = 0;
			}
		}
	}

	float capacity, used;
	items.get_cargo(capacity, used);
	float freeShare = 0.0f;
	float taken = 0.0f;
	float given = 0.0f;
	if (capacity > 0.0f)
	{
		const float scale = 1.0f / capacity;
		freeShare = (capacity - used) * scale;
		taken = pendingVolume * scale;
		given = freed * scale;
	}

	WinControl* bar = fullCargoBar;
	const WinSize size = bar->size;
	const float width = size.x + size.x;
	float x = size.x - width * freeShare;
	if (pendingVolume > 0 || freed > 0)
	{
		float end;
		if (pendingVolume > 0)
		{
			if (taken < 0.025f)
				taken = 0.025f;
			end = x - width * taken;
		}
		else
		{
			end = x;
			x = width * given + x;
		}
		DALib::Pipeline->set_render_state(D3DRS_ZENABLE, TRUE);
		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_ALWAYS);
		DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, TRUE);
		glWorldTransform(nullptr, Transform(bar->transform, bar->transform.translation + bar->offset));
		glDisable(GL_TEXTURE_2D);
		glEnable(GL_BLEND);
		glBlendFunc(GL_ONE, D3DBLEND_INVSRCCOLOR);
		glColor4ub(0, 0, 0, 10);
		glBegin(GL_QUADS);
		glVertex3f(end, size.y, 0.001f);
		glVertex3f(end, -size.y, 0.001f);
		glVertex3f(-size.x, -size.y, 0.001f);
		glVertex3f(-size.x, size.y, 0.001f);
		glEnd();
		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
		DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, FALSE);
		bar = selectedCargoBar;
		DALib::Renderer->render_instance(&interfaceCamera, bar->object.instance, 1.0f, 0, nullptr, nullptr);
	}

	DALib::Pipeline->set_render_state(D3DRS_ZENABLE, TRUE);
	DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_ALWAYS);
	DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, TRUE);
	glWorldTransform(nullptr, Transform(bar->transform, bar->transform.translation + bar->offset));
	glDisable(GL_TEXTURE_2D);
	glEnable(GL_BLEND);
	glBlendFunc(GL_ONE, D3DBLEND_INVSRCCOLOR);
	glColor4ub(0, 0, 0, 10);
	glBegin(GL_QUADS);
	glVertex3f(x, size.y, 0.001f);
	glVertex3f(x, -size.y, 0.001f);
	glVertex3f(-size.x, -size.y, 0.001f);
	glVertex3f(-size.x, size.y, 0.001f);
	glEnd();
	DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
	DALib::Renderer->render_instance(&interfaceCamera, emptyCargoBar->object.instance, 1.0f, 0, nullptr, nullptr);
}

// An item fits a hardpoint of the ship view: a weapon on a weapon's, a
// shield or thruster on an equipment's (the view's types of the hardpoint
// asked for first).
static bool ItemFitsHardpoint(ShipViewControl* view, const char* hardpoint, const EquipDesc* item)
{
	view->get_types(hardpoint);
	switch (NN_Inventory_GetCategory(item->get_arch_id()))
	{
	case INVENTORY_WEAPONS:
		return view->has_kind(HARDPOINT_KIND_WEAPON);
	case INVENTORY_EQUIPMENT:
		return view->has_kind(HARDPOINT_KIND_EQUIPMENT);
	default:
		return false;
	}
}

// The chosen item jettisoned in the dialog's count (not mounted, not while
// the window blocks it; in space only).
static void JettisonChosen(NN_Inventory& inventory)
{
	if (inventory.selected == -1 || inventory.unknown4E3)
		return;

	EquipDesc* item = inventory.get_selected_item();
	if (item == nullptr || item->is_equipped())
		return;
	GameObject* player = Space_GetPlayer();
	if (player == nullptr)
		return;
	player->jettison_cargo(item->get_id(), inventory.jettisonCount, clientID);
	inventory.jettisonTimer = 1.0f;
	Messaging_Say(VoiceLine("cargo_jettisoned"), false);
}

// The information another window shows forgotten: the dealer's (for the
// inventory) and the partner's (for the dealer).
static void ForgetOtherInfo(NN_Inventory& inventory)
{
	if (inventory.dealer != nullptr)
	{
		inventory.dealer->shownArch = 0;
		inventory.dealer->shownIds = 0;
	}
	if (inventory.isDealer)
	{
		NN_Inventory* partner = static_cast<NN_Dealer&>(inventory).partner;
		partner->shownArch = 0;
		partner->shownIds = 0;
	}
}

// An infocard's text in the information panes' style.
static RenderDisplayList InfocardText(unsigned int ids)
{
	RenderDisplayList list;
	list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
	RichText_ReadInfocard(ids, list);
	return list;
}

static void ClearRichText(RichTextWin* window)
{
	window->set_scroll(0, 0);
	window->clear();
}

// An equipment's statistics appended to a display list, one line each: their
// names (labels) and their values (values; else empty lines).
static void AppendEquipmentStats(RenderDisplayList& list, unsigned int archID, bool labels, bool values);

int NN_Inventory::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_HANDLES_TOOLTIP:
	{
		// The cargo bar's tip (the hold's free and whole volume), and a row
		// button's tip with whether the row's item is mounted.
		WinControl* control = reinterpret_cast<WinControl*>(arg1);
		if (control == fullCargoBar)
		{
			float capacity, used;
			items.get_cargo(capacity, used);
			LoadResourceString(resourceModule, 0x49B, format, 255);
			swprintf(buffer, std::size(buffer), format, static_cast<int>(capacity - used), static_cast<int>(capacity));
			ToolTipInfo tip;
			tip.text.assign(buffer);
			tip.id = 0x43B;
			tip.ids = 0x43B;
			tip.pos = DALib::Engine->get_transform(fullCargoBar->object.instance).get_position();
			tip.offset = fullCargoBar->size;
			tip.hasPos = true;
			ToolTip_Request(tip);
			return 1;
		}
		for (int i = 0; i < ROWS; i++)
		{
			if (control != rowButtons[i])
				continue;
			if (rowMountToggles[i] == nullptr || !rowMountToggles[i]->visible || control->toolTip == 0)
				return 0;

			int state = 0;
			rowMountToggles[i]->handle_message(TOGGLE_GET_STATE, AsArg(&state), 0);
			LoadResourceString(resourceModule, control->toolTip, NeuroNet_Text(), neuroNetBufferSize);
			LoadResourceString(resourceModule, state != 0 ? 0x52A : 0x52B, NeuroNet_Buffer(), neuroNetBufferSize);
			wcscat(NeuroNet_Text(), NeuroNet_Buffer());
			ToolTipInfo tip;
			tip.text.assign(NeuroNet_Text());
			tip.ids = static_cast<unsigned int>(reinterpret_cast<uintptr_t>(control));
			tip.id = 0;
			tip.pos = static_cast<WireButtonControl*>(control)->center.get_position();
			tip.offset = rowButtons[i]->size;
			tip.hasPos = true;
			ToolTip_Request(tip);
			return 1;
		}
		return 0;
	}

	case WIN_MOUSE_LEAVE:
	case WIN_MOUSE_ENTER:
	{
		// The row under the mouse: its button and view blink together.
		WinControl* control = reinterpret_cast<WinControl*>(arg1);
		for (int i = 0; i < ROWS; i++)
		{
			if (control == rowButtons[i] || control == rowViews[i] || control == rowDeals[i] ||
				control == rowDamage[i] || control == rowMountToggles[i])
			{
				if (message == WIN_MOUSE_ENTER)
					hoverRow = first + i;
				else if (hoverRow == static_cast<int>(first) + i)
					hoverRow = -1;
				if (control != rowButtons[i])
					rowButtons[i]->handle_message(message, 0, 0);
				if (control != rowViews[i])
					rowViews[i]->handle_message(message, 0, 0);
				break;
			}
		}
		break;
	}

	case INVENTORY_HARDPOINT_CHOSEN:
		select_hardpoint(items.view->find_hardpoint(static_cast<INSTANCE_INDEX>(arg1)));
		if (dealer != nullptr)
			dealer->deselect();
		break;

	case INVENTORY_HARDPOINT_DROPPED:
	{
		// At a base: the dealer's chosen item installed on the hardpoint, else
		// this window's chosen item mounted there.
		if (!Player_InBase())
			break;
		const CacheString hardpoint(reinterpret_cast<const char*>(arg1));
		if (dealer != nullptr && dealer->get_selected_item() != nullptr)
		{
			EquipDesc* item = dealer->get_selected_item();
			if (!ItemFitsHardpoint(items.view, hardpoint, item))
				break;
			if (items.install(item, hardpoint, 0, true))
				dealer->items.remove(item, 0);
			deselect();
			dealer->deselect();
			break;
		}
		EquipDesc* item = get_selected_item();
		if (item == nullptr || !ItemFitsHardpoint(items.view, hardpoint, item))
			break;
		items.mount(item, hardpoint);
		if (dealer == nullptr || dealer->mode != DEALER_SHIPS)
			SendEquipment(items.equipment);
		deselect();
		break;
	}

	case INVENTORY_SHOW_PACKAGE:
		if (dealer != nullptr)
			dealer->show_package(static_cast<unsigned int>(arg1));
		break;

	case INVENTORY_SET_DEALER_MODE:
		if (dealer != nullptr)
		{
			dealer->mode = static_cast<int>(arg1);
			dealer->unknown980 = 1;
		}
		break;

	case INVENTORY_OPEN:
	{
		// Opened (with the dealer shown): the tab of the dealer's mode, the
		// player's equipment as it is now, the dealer's transfer row.
		const int mode = dealer != nullptr ? dealer->mode : DEALER_NONE;
		if (dealer != nullptr)
		{
			unknown4E4 = true;
			dealer->handle_command(WIN_COMMAND_SHOW, 0, 0);
		}
		nothingTraded = true;
		onCloseData = arg1;
		onClose = reinterpret_cast<InventoryCloseCallback>(arg2);
		switch (mode)
		{
		case DEALER_COMMODITIES:
			select_category(INVENTORY_COMMODITIES, true);
			break;
		case DEALER_SHIPS:
		case DEALER_EQUIPMENT:
			select_category(INVENTORY_WEAPONS, true);
			break;
		}
		openingEquipment = *Player_GetEquipment();
		items.archID = Player_GetShipArch();
		items.set_ship(Player_GetEquipment(), true);
		if (dealer != nullptr)
		{
			for (int i = 0; i < 7; i++)
				transfer[i] = dealer->transfer[i];
		}
		fill_list(&items.equipment, true);
		if (parent != nullptr)
			KeyMap_SendEvent(USER_INVENTORY, false);
		break;
	}

	case EDIT_CHANGED:
	{
		// The count to jettison typed: kept within 1 and the count there is.
		const wchar_t* text = reinterpret_cast<const wchar_t*>(arg1);
		if (text == nullptr)
		{
			jettisonDialog[1]->handle_message(SCROLL_SET_POS, 1, 0);
			break;
		}
		int number = 0;
		swscanf(text, L"%d", &number);
		if (number >= 1 && number <= jettisonMax)
			jettisonCount = number;
		else if (number < 1)
			jettisonCount = 1;
		else
			jettisonCount = jettisonMax;
		swprintf(buffer, std::size(buffer), L"%d", jettisonCount);
		if (_wcsicmp(text, buffer) != 0)
			jettisonDialog[3]->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
		jettisonDialog[1]->handle_message(SCROLL_SET_POS, jettisonCount, 0);
		break;
	}

	case SCROLL_CHANGED:
		if (arg1 == AsArg(scrollBar))
		{
			first = static_cast<unsigned int>(arg2);
			break;
		}
		if (arg1 != AsArg(jettisonDialog[1]))
			break;
		jettisonCount = static_cast<int>(arg2);
		if (jettisonCount < 0)
			jettisonCount = 0;
		swprintf(buffer, std::size(buffer), L"%d", jettisonCount);
		jettisonDialog[3]->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
		break;

	case STATIC_CLICKED:
	case WIN_CLICKED:
	{
		WinControl* control = reinterpret_cast<WinControl*>(arg1);
		if (control == closeButton)
		{
			NeuroNet_CloseWindow();
			return 1;
		}
		if (control == tradeRouteButton)
		{
			// The bases that trade the chosen commodity.
			if (tab == INVENTORY_COMMODITIES && selected != -1)
			{
				EquipDesc* item = get_selected_item();
				if (item != nullptr)
				{
					const unsigned int archID = item->get_arch_id();
					NeuroNet_CloseWindow();
					Win3D_CreateWindow("NN_CommodityByBase", "NN_CommodityByBase", nullptr, archID);
				}
			}
			return 1;
		}
		if (control == jettisonDialog[4])
		{
			show_jettison_dialog(false);
			return 1;
		}
		if (control == jettisonDialog[6])
		{
			show_jettison_dialog(false);
			JettisonChosen(*this);
			return 1;
		}

		for (int i = 0; i < ROWS; i++)
		{
			if (control == rowButtons[i] || control == rowViews[i] || control == rowDeals[i])
			{
				select_row(i);
				showShip = false;
				if (dealer != nullptr)
					dealer->deselect();
				break;
			}
			if (control == rowMountToggles[i])
			{
				select_row(i);
				int state = 0;
				rowMountToggles[i]->handle_message(TOGGLE_GET_STATE, AsArg(&state), 0);
				EquipDesc* item = get_selected_item();
				if (item != nullptr)
					mount_item(item, state);
				break;
			}
		}
		if (control == tabs[1])
			select_category(INVENTORY_INTERNAL, true);
		else if (control == tabs[0])
			select_category(INVENTORY_WEAPONS, true);
		else if (control == tabs[2])
			select_category(INVENTORY_EQUIPMENT, true);
		else if (control == tabs[3])
			select_category(INVENTORY_COMMODITIES, true);
		else if (control == tabs[4])
			select_category(INVENTORY_AMMO, true);
		else if (control == jettisonButton)
			jettison();
		else if (control == items.info)
		{
			select_row(-1);
			showShip = true;
		}
		break;
	}
	}

	// At the ship dealer the item chosen here is shown on the dealer's ship.
	if (dealer != nullptr && dealer->mode == DEALER_SHIPS && dealer->items.view != nullptr &&
		get_selected_item() != nullptr)
	{
		EquipDesc* item = get_selected_item();
		dealer->deselect();
		dealer->items.view->set_type(item, true);
		dealer->items.view->select(items.view->selected, false, item->get_arch_id());
	}
	return 0;
}

void NN_Inventory::close()
{
	if (dealer != nullptr && dealer->visible)
	{
		dealer->hide();
		dealer->mode = DEALER_NONE;
	}
	items.set_ship(Player_GetEquipment(), true);
	unknown4E3 = false;
	if (onClose != nullptr)
	{
		onClose(nothingTraded, onCloseData);
		onClose = nullptr;
	}
	Win3D_SetParent(this, nullptr);
	Win3D_Destroy(this);
}

bool NN_Inventory::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	if (command == WIN_COMMAND_HIDE)
	{
		close();
		return true;
	}
	if (command == WIN_COMMAND_SHOW)
	{
		WinControl::handle_command(command, arg1, arg2);
		if (dealer != nullptr)
			dealer->show();
		update();
		if (dealer != nullptr)
		{
			dealer->update();
			if (dealer->mode == DEALER_SHIPS)
			{
				dealer->reset_trade_in();
				update();
				dealer->update();
			}
		}
		return true;
	}
	return WinControl::handle_command(command, arg1, arg2);
}

namespace
{
	// An item of the old ship and its price here (transfer_equipment).
	struct PricedItem
	{
		unsigned short id;			// 0: not moved
		float price;
	};
}

void NN_Inventory::transfer_equipment()
{
	if (dealer == nullptr)
		return;
	Archetype::Ship* ship = Archetype::GetShip(items.archID);
	if (ship == nullptr)
		return;

	// The old ship's equipment on the dealer's side, each with its price here
	// (1e8 without a market or a price: moved first). Engines, scanners,
	// tractors, power plants and what is no good stay.
	dealer->items.set_ship(Player_GetEquipment(), false);
	EquipDescList& old = dealer->items.equipment;
	LocationMarket* market = nullptr;
	if (locationController.base > 0)
		market = locationController.get_market(locationController.base);
	std::vector<PricedItem> priced;
	priced.reserve(old.equip.size());
	for (const EquipDesc& item : old.equip)
	{
		PricedItem entry = { item.id, 1e8f };
		if (market != nullptr)
		{
			const unsigned int good = Arch2Good(item.get_arch_id());
			const Archetype::AClassType type = Archetype::GetEquipment(item.get_arch_id())->get_class_type();
			if (good == 0 || type == Archetype::ENGINE || type == Archetype::SCANNER || type == Archetype::TRACTOR ||
				type == Archetype::POWER)
			{
				entry.id = 0;
				entry.price = 0.0f;
			}
			else
			{
				entry.price = market->get_price(good);
				if (entry.price == 0.0f)
					entry.price = 1e8f;
			}
		}
		priced.push_back(entry);
	}
	std::stable_sort(priced.begin(), priced.end(),
		[](const PricedItem& a, const PricedItem& b) { return a.price > b.price; });

	// Dearest first: to a free hardpoint for it, else into the hold -
	// nanobots and batteries up to the new ship's limits, the others as many
	// as the hold takes.
	for (const PricedItem& entry : priced)
	{
		if (entry.id == 0)
			continue;
		EquipDesc* item = old.find_equipment_item(entry.id);
		if (item == nullptr)
			continue;

		CacheString hardpoint(items.view->find_free_hardpoint(item, false));
		if (*hardpoint.value == 0)
			hardpoint = EquipDesc::CARGO_BAY_HP_NAME;
		int number = item->count;
		if (item->get_arch_id() == nanobotsID)
		{
			if (number > ship->nanobotLimit && ship->nanobotLimit >= 0)
				number = ship->nanobotLimit;
		}
		else if (item->get_arch_id() == batteriesID)
		{
			if (number > ship->shieldBatteryLimit && ship->shieldBatteryLimit >= 0)
				number = ship->shieldBatteryLimit;
		}
		if (items.install(item, hardpoint, number, false))
			dealer->items.remove(item, number);
		else if (item->count > 1)
		{
			float capacity, used;
			items.get_cargo(capacity, used);
			const float volume = item->get_arch_id() != 0 ? GetArchVolume(item->get_arch_id()) : 0.0f;
			if (volume > 0.0f)
			{
				int fit = static_cast<int>((capacity - used) / volume);
				if (fit > number)
					fit = number;
				if (fit > 0 && items.install(item, hardpoint, fit, false))
					dealer->items.remove(item, fit);
			}
		}
	}
	dealer->selectedItem = nullptr;
	deselect();
	dealer->deselect();
}

void NN_Inventory::update()
{
	WinControl::update();
	if (refresh)
	{
		find_controls();
		openMainButton->destroy_background();
	}
	fill_list(&items.equipment, true);
	if (Player_GetShipArch() == 0 && scrollBar != nullptr)
		scrollBar->handle_message(SCROLL_SET_RANGE, 0, 0);
	if (jettisonTimer > 0.0f)
	{
		jettisonTimer -= static_cast<float>(Timing_GetDelta());
		if (jettisonTimer < 0.0f)
			jettisonTimer = 0.0f;
	}
}

bool NN_Inventory::setup(Win3D* parent, MsgArg param)
{
	Win3D_SetParent(this, parent);
	Win3D_Open(this);
	closed = false;
	active = false;
	visible = false;
	refresh = true;
	return true;
}

void NN_Inventory::find_controls()
{
	refresh = false;
	create_controls();
	scrollBar = find_child("Inventory_Scroll");
	cash = find_child("PlayerCash");

	char name[32];
	for (int i = 0; i < ROWS; i++)
	{
		const int row = i + 1;
		sprintf(name, "ItemName0%d", row);
		rowNames[i] = find_child(name);
		sprintf(name, "ItemView0%d", row);
		rowViews[i] = find_child(name);
		sprintf(name, "ItemPrice0%d", row);
		rowPrices[i] = find_child(name);
		sprintf(name, "ItemQuantity0%d", row);
		rowCounts[i] = find_child(name);
		sprintf(name, "ItemButton%d", row);
		rowButtons[i] = find_child(name);
		sprintf(name, "ItemMesh%d", row);
		rowMeshes[i] = find_child(name);
		sprintf(name, "ItemGoodDeal0%d", row);
		rowDeals[i] = find_child(name);
		sprintf(name, "ItemDamage%d", row);
		rowDamage[i] = find_child(name);
		sprintf(name, "EquipToggle%d", row);
		rowMountToggles[i] = find_child(name);
	}
	for (int i = 0; i < ROWS; i++)
	{
		if (rowDeals[i] != nullptr)
			rowDeals[i]->pickOrder = 100;
		if (rowMissionTexts[i] != nullptr)
			rowMissionTexts[i]->pickOrder = 100;
		if (rowDamage[i] != nullptr)
			rowDamage[i]->handle_message(WIN_SET_RENDER_FLAGS, 0x10000, 0);
		if (rowMountToggles[i] != nullptr)
		{
			rowMountToggles[i]->pickOrder = 100;
			rowMountToggles[i]->handle_message(WIN_SET_DRAW_DISABLED, 1, 0);
		}
		if (rowButtons[i] != nullptr)
			rowButtons[i]->handle_message(BUTTON_SET_DRAW_WIRE, 1, 0);
	}

	infoBackground = find_child("InfoCard_Background");
	infoName = find_child("InfoCard_Name");
	info = static_cast<RichTextWin*>(find_child("InfoCard_Info"));
	infoCard[0] = find_child("InfoCard_Close");
	infoCard[1] = find_child("InfoCard_View");
	infoCard[2] = find_child("InfoCard_Scroll");
	if (infoCard[0] != nullptr)
		infoCard[0]->pickOrder = 100;
	if (infoCard[1] != nullptr)
		static_cast<ShipViewControl*>(infoCard[1])->unknown518_7 = false;

	tabs[0] = find_child("Filter_Weapons");
	tabs[1] = find_child("Filter_CargoBay");
	tabs[2] = find_child("Filter_Equipment");
	tabs[3] = find_child("Filter_Commodity");
	tabs[4] = find_child("Filter_Ammo");

	items.info = find_child("ShipView_Info");
	items.toggle = find_child("ShipView_Toggle");
	items.hull = find_child("ShipView_DamageBar");
	items.name = static_cast<TextControl*>(find_child("ShipView_Name"));
	items.frame = find_child("Shipview_Frame");
	items.view = static_cast<ShipViewControl*>(find_child("ShipView_Control"));
	select_category(inventoryTab, true);
	jettisonButton = find_child("JettisonButton");

	items.archID = Player_GetShipArch();
	items.set_ship(Player_GetEquipment(), true);
	if (!isDealer)
		items.view->list_hardpoints();
	fill_list(&items.equipment, true);
	title = static_cast<TextControl*>(find_child("PlayerTitle"));
	if (!isDealer && dealer == nullptr)
		showShip = true;
}

// The information of an item (or of the ship while showShip is set), once
// per archetype: beside a dealer the weapons, shields, thrusters and the
// ammunition and repair items on the three panes - their infocards and their
// statistics' names and values -, the others on the information text; a
// commodity at a dealer with the bases that trade it. Without an archetype
// the infocard of ids alone (an empty hardpoint, the ship dealer's help).
void NN_Inventory::show_info(unsigned int archID, int ids)
{
	if (jettisonDialog[0] != nullptr && jettisonDialog[0]->visible)
		return;
	if (info == nullptr && dealer != nullptr)
		info = dealer->info;

	if (archID == 0)
	{
		shownArch = 0;
		unknown4E1 = false;
		if (ids == 0)
		{
			shownIds = 0;
			ForgetOtherInfo(*this);
			return;
		}
		ForgetOtherInfo(*this);
		if (shownIds == ids)
			return;
		shownIds = ids;
		const RenderDisplayList list = InfocardText(shownIds);
		if (facts != nullptr)
		{
			facts->hide();
			stats->hide();
			values->hide();
			info->show();
		}
		else if (infoTitle != nullptr)
			infoTitle->handle_message(TEXT_SET_IDS, 0x388, 0);
		SetRichText(info, list);
		return;
	}

	if (shownArch == archID)
		return;
	shownArch = archID;
	shownIds = 0;
	ForgetOtherInfo(*this);

	unsigned int titleIds = 0;
	unsigned int textIds = 0;
	unsigned int moreIds = 0;
	bool cargo = false;
	if (showShip)
	{
		Archetype::Ship* ship = Archetype::GetShip(archID);
		if (ship != nullptr)
		{
			titleIds = ship->idsName;
			textIds = ship->idsInfo1;
			moreIds = ship->idsInfo;
			if ((isDealer || dealer != nullptr) && facts != nullptr)
			{
				facts->show();
				stats->show();
				values->show();
				info->hide();
				SetRichText(facts, InfocardText(ship->idsInfo1));
				SetRichText(stats, InfocardText(ship->idsInfo2));
				SetRichText(values, InfocardText(ship->idsInfo3));
				return;
			}
		}
	}
	else
	{
		Archetype::Equipment* arch = Archetype::GetEquipment(archID);
		const GoodInfo* good = GoodList::find_by_archetype(archID);
		if (good != nullptr)
		{
			Archetype::Gun* gun = nullptr;
			Archetype::ShieldGenerator* shield = nullptr;
			cargo = GetEquipmentHardpointType(archID, gun, shield) == HP_CARGO;
			titleIds = good->idsName;
			textIds = good->idsInfo;
		}
		else if (arch != nullptr)
		{
			titleIds = arch->idsName;
			textIds = arch->idsInfo;
		}
	}
	if (infoName != nullptr)
		infoName->handle_message(TEXT_SET_IDS, titleIds, 0);
	if (info == nullptr)
		return;

	RenderDisplayList list;
	list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
	if (textIds != 0)
		RichText_ReadInfocard(textIds, list);
	if (moreIds != 0)
		RichText_ReadInfocard(moreIds, list);

	bool panes = false;
	if (!showShip && facts != nullptr)
	{
		Archetype::Equipment* arch = Archetype::GetEquipment(archID);
		if (arch != nullptr)
		{
			switch (arch->get_class_type())
			{
			case Archetype::SHIELD_GENERATOR:
			case Archetype::THRUSTER:
			case Archetype::GUN:
			case Archetype::MINE_DROPPER:
			case Archetype::COUNTER_MEASURE_DROPPER:
			case Archetype::REPAIR_KIT:
			case Archetype::SHIELD_BATTERY:
			case Archetype::MUNITION:
			case Archetype::MINE:
			case Archetype::COUNTER_MEASURE:
				panes = true;
				break;
			default:
				break;
			}
		}
	}

	if (panes)
	{
		facts->show();
		stats->show();
		values->show();
		info->hide();
		SetRichText(facts, list);

		RenderDisplayList names;
		names.nodes.push_back(StyleNode(RICHTEXT_HEADING_STYLE));
		RichText_ReadInfocard(0x6E1, names);
		RichText_Read(L"\n", 1, names, false);
		names.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
		AppendEquipmentStats(names, archID, true, false);
		SetRichText(stats, names);

		RenderDisplayList numbers;
		numbers.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
		RichText_Read(L"\n", 1, numbers, false);
		AppendEquipmentStats(numbers, archID, false, true);
		SetRichText(values, numbers);
	}
	else
	{
		// (As shipped: without the panes the title is not tested - the
		// information window has one only while the player has a ship.)
		if (facts != nullptr)
		{
			facts->hide();
			stats->hide();
			values->hide();
			info->show();
		}
		else if (showShip)
			infoTitle->handle_message(TEXT_SET_IDS, 0x387, 0);
		else
			infoTitle->handle_message(TEXT_SET_IDS, 0x388, 0);
		if (cargo && (isDealer || dealer != nullptr))
			NN_CommodityByBase_AppendBases(list, archID);
		else if (!showShip)
			AppendEquipmentStats(list, archID, true, true);
		SetRichText(info, list);
	}
}

bool NN_Inventory::add_row(unsigned int* rows, unsigned int archID, int category, int itemCount, int price, int health,
	bool mountable, bool mounted, bool noPrice, unsigned char highlighted, int ids, int unused, bool showCount)
{
	if (archID == 0 && ids == 0)
		return false;

	// The dealer's transfer row mirrors the chosen row.
	bool panel = (isDealer || dealer != nullptr) && transfer[2] != nullptr && transfer[3] != nullptr &&
		transfer[4] != nullptr && transfer[5] != nullptr && transfer[6] != nullptr;
	bool chosen = false;
	if (category != tab && category != -1)
		return chosen;

	chosen = *rows == static_cast<unsigned int>(selected);
	if (!chosen)
		panel = false;
	if (archID == 0)
	{
		panel = false;
		if (chosen)
		{
			if (dealer == nullptr)
				chosenArch = 0;
			else
				dealer->chosenArch = 0;
		}
	}
	else if (panel)
	{
		NN_Inventory* keeper = dealer != nullptr ? dealer : this;
		keeper->chosenCount = itemCount;
		keeper->chosenArch = archID;
		keeper->chosenPrice = price;
	}

	const GoodInfo* good = nullptr;
	if (archID != 0)
		good = GoodList::find_by_archetype(archID);
	if (good == nullptr && ids == 0)
		return false;

	const unsigned int row = *rows - first;
	if (row < static_cast<unsigned int>(ROWS))
	{
		// The name: a gun's, turret's or shield's with its class number.
		if (rowNames[row] != nullptr)
		{
			if (archID == 0)
			{
				if (ids != 0)
					rowNames[row]->handle_message(TEXT_SET_IDS, 0x38A, 0);
			}
			else
			{
				Archetype::Equipment* arch = Archetype::GetEquipment(archID);
				if (arch != nullptr)
				{
					int number = 0;
					if (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT)
						number = GetHardpointClass(GetBestHardpointType(arch));
					if (number == 0)
					{
						rowNames[row]->handle_message(TEXT_SET_IDS, arch->idsName, 0);
						if (panel)
							transfer[3]->handle_message(TEXT_SET_IDS, arch->idsName, 0);
					}
					else
					{
						LoadResourceString(resourceModule, arch->idsName, NeuroNet_Text(), neuroNetBufferSize);
						LoadResourceString(resourceModule, 0x3DF, NeuroNet_Buffer(), neuroNetBufferSize);
						wcscat(NeuroNet_Text(), NeuroNet_Buffer());
						swprintf(NeuroNet_Buffer(), neuroNetBufferSize, L"%d", number);
						wcscat(NeuroNet_Text(), NeuroNet_Buffer());
						LoadResourceString(resourceModule, 0x3E0, NeuroNet_Buffer(), neuroNetBufferSize);
						wcscat(NeuroNet_Text(), NeuroNet_Buffer());
						rowNames[row]->handle_message(TEXT_SET_TEXT, AsArg(NeuroNet_Text()), 0);
						if (panel)
							transfer[3]->handle_message(TEXT_SET_TEXT, AsArg(NeuroNet_Text()), 0);
					}
				}
				else
					rowNames[row]->handle_message(TEXT_SET_IDS, 0, 0);
			}
			rowNames[row]->handle_message(WIN_SET_SELECTED, chosen, 0);
		}

		// The count (the dealer's: at the ship dealer only, for goods that
		// combine).
		if (rowCounts[row] != nullptr)
		{
			if (isDealer)
			{
				if (static_cast<NN_Dealer*>(this)->mode != DEALER_SHIPS)
					itemCount = 0;
				else if (good != nullptr && !good->multiCount)
					itemCount = 0;
			}
			if (itemCount > 0 || showCount)
			{
				swprintf(buffer, std::size(buffer), L"%d", itemCount);
				rowCounts[row]->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
				rowCounts[row]->handle_message(WIN_SET_SELECTED, chosen, 0);
				rowCounts[row]->handle_message(WIN_HIDE, 0, 0);
			}
			else
				rowCounts[row]->handle_message(TEXT_SET_TEXT, AsArg(L""), 0);
			if (tab == INVENTORY_INTERNAL)
			{
				const bool hideCount = !(archID == nanobotsID || archID == batteriesID || isDealer);
				rowCounts[row]->handle_message(WIN_HIDE, hideCount, 0);
			}
			if (ids != 0)
			{
				rowCounts[row]->handle_message(TEXT_SET_IDS, ids, 0);
				rowCounts[row]->handle_message(WIN_HIDE, 0, 0);
				rowCounts[row]->handle_message(WIN_SET_SELECTED, chosen, 0);
			}
			else if (!isDealer && (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT))
				rowCounts[row]->handle_message(WIN_HIDE, 1, 0);
		}

		// The price (none for mission cargo).
		if (rowPrices[row] != nullptr)
		{
			if (price > 0 && !noPrice)
			{
				FormatNumber(buffer, price, -1);
				rowPrices[row]->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
				rowPrices[row]->handle_message(WIN_SET_SELECTED, chosen, 0);
				if (panel)
				{
					transfer[5]->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
					// The good deal shows at the commodity dealer only.
					bool otherDealer;
					if (isDealer)
						otherDealer = static_cast<NN_Dealer*>(this)->mode != DEALER_COMMODITIES;
					else
						otherDealer = dealer != nullptr && dealer->mode != DEALER_COMMODITIES;
					if (otherDealer)
						transfer[6]->hide();
					else
						transfer[6]->show();
				}
				if (rowDeals[row] != nullptr)
					rowDeals[row]->handle_message(WIN_DISABLE, 0, 0);
			}
			else
			{
				rowPrices[row]->handle_message(TEXT_SET_TEXT, AsArg(L""), 0);
				if (rowDeals[row] != nullptr)
					rowDeals[row]->handle_message(WIN_DISABLE, 1, 0);
				if (panel)
				{
					transfer[5]->handle_message(TEXT_SET_TEXT, AsArg(L""), 0);
					transfer[6]->handle_message(WIN_DISABLE, 1, 0);
				}
			}
		}
		if (rowMissionTexts[row] != nullptr)
		{
			if (noPrice)
				rowMissionTexts[row]->handle_message(TEXT_SET_IDS, 0x576, 0);
			else
				rowMissionTexts[row]->handle_message(TEXT_SET_TEXT, AsArg(L""), 0);
		}

		// The health: green from 70 percent, yellow from 30, red below.
		if (rowDamage[row] != nullptr)
		{
			rowDamage[row]->handle_message(CARGOBAR_SET_AMOUNT, 100, health);
			RGBA color;
			if (health >= 70)
				color.set_rgba(0x4B, 0xC2, 0x30, 0xFF);
			else if (health >= 30)
				color.set_rgba(0xF5, 0xEA, 0x26, 0xFF);
			else
				color.set_rgba(0xFF, 0x26, 0x26, 0xFF);
			rowDamage[row]->handle_message(CARGOBAR_SET_COLOR, std::bit_cast<unsigned int>(color), 0);
			if (panel)
			{
				transfer[4]->handle_message(CARGOBAR_SET_AMOUNT, 100, health);
				transfer[4]->handle_message(CARGOBAR_SET_COLOR, std::bit_cast<unsigned int>(color), 0);
			}
		}

		// The mount button: not for nanobots and batteries, nor for an
		// unmounted weapon or shield without a free hardpoint.
		if (rowMountToggles[row] != nullptr)
		{
			if (archID == nanobotsID || archID == batteriesID)
				mountable = false;
			else if (!mounted && (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT))
			{
				if (good == nullptr || items.view->find_free_hardpoint(good->goodID, false) == nullptr)
					mountable = false;
			}
			rowMountToggles[row]->handle_message(WIN_HIDE, !mountable, 0);
			if (mountable)
				rowMountToggles[row]->handle_message(TOGGLE_SET_STATE, mounted ? 0 : 1, 0);
		}

		// The good deal: the market's price against the good's good and bad
		// prices - the dealer's goods as sold to the player, the player's as
		// bought from them.
		if (rowDeals[row] != nullptr && good != nullptr)
		{
			int deal = 0;
			int tip = 0;
			if (locationController.base > 0)
			{
				LocationMarket* market = locationController.get_market(locationController.base);
				if (dealer != nullptr)
				{
					const float value = market->get_price(good->goodID);
					if (value >= good->goodSellPrice)
					{
						tip = 0x41A;
						deal = 0;
					}
					else if (value > good->badSellPrice)
					{
						tip = 0x41C;
						deal = 2;
					}
					else
					{
						tip = 0x41B;
						deal = 1;
					}
				}
				else
				{
					const float value = market->get_price(Arch2Good(archID));
					if (value <= good->goodBuyPrice)
					{
						tip = 0x417;
						deal = 3;
					}
					else if (value < good->badBuyPrice)
					{
						tip = 0x419;
						deal = 5;
					}
					else
					{
						tip = 0x418;
						deal = 4;
					}
				}
			}
			rowDeals[row]->handle_message(WIN_SET_MODEL, AsArg(dealIcons[deal]), 0);
			rowDeals[row]->handle_message(WIN_SET_TOOLTIP, tip, 0);
			if (panel)
			{
				transfer[6]->handle_message(WIN_SET_TOOLTIP, tip, 0);
				transfer[6]->handle_message(WIN_SET_MODEL, AsArg(dealIcons[deal]), 0);
			}
		}
		if (rowViews[row] != nullptr)
			rowViews[row]->handle_message(WIN_SET_SELECTED, chosen, 0);

		// The item's model and its tool tip.
		WinControl* mesh = rowMeshes[row];
		if (mesh != nullptr && rowButtons[row] != nullptr)
		{
			int tip = 0;
			if (good != nullptr)
			{
				mesh->userData1 = row;
				const char* icon = good->itemIcon.value;
				if (icon != nullptr)
				{
					mesh->handle_message(WIN_SET_MODEL, AsArg(icon), 0);
					if (panel)
						transfer[2]->handle_message(WIN_SET_MODEL, AsArg(icon), 0);
				}
				tip = good->idsName;
			}
			else
				mesh->handle_message(STATIC_SET_INSTANCE, static_cast<MsgArg>(INVALID_INSTANCE_INDEX), 0);
			mesh->handle_message(WIN_SET_RENDER_FLAGS, 0x10000, 0x10000);
			if (infoCard[1] != nullptr)
				infoCard[1]->handle_message(WIN_SET_RENDER_FLAGS, 0, 0);
			mesh->handle_message(WIN_SET_SELECTED, chosen, 0);
			rowButtons[row]->handle_message(WIN_SET_SELECTED, chosen, 0);
			rowButtons[row]->handle_message(WIN_SET_TOOLTIP, tip, 0);
		}

		// Grey unless chosen or highlighted; the name grey without an
		// archetype, the count with a string.
		if (rowButtons[row] != nullptr && rowViews[row] != nullptr && rowNames[row] != nullptr &&
			rowPrices[row] != nullptr && rowCounts[row] != nullptr)
		{
			bool grey = highlighted == 0 && !chosen;
			RGBA gray(0x80, 0x80, 0x80, 0xFF);
			rowButtons[row]->handle_message(WIN_SET_COLOR, AsArg(&gray), grey);
			rowViews[row]->handle_message(WIN_SET_COLOR, AsArg(&gray), grey);
			RGBA light(0xC0, 0xC0, 0xC0, 0xFF);
			rowPrices[row]->handle_message(WIN_SET_COLOR, AsArg(&light), grey);
			if (archID == 0)
				grey = true;
			rowNames[row]->handle_message(WIN_SET_COLOR, AsArg(&light), grey);
			if (ids != 0)
				grey = true;
			rowCounts[row]->handle_message(WIN_SET_COLOR, AsArg(&light), grey);
		}
	}
	++*rows;
	return chosen;
}

// The rows: on the inventory first the ship's hardpoints (each with what is
// mounted on it: weapons and shields are not listed again), then the list's
// items at the base's prices, then a row for each ammunition a launcher of
// the list fires and the hold has none of. With ownShip the view takes the
// player's equipment and ship again when they changed. The row under the
// mouse gives the volume shown on the cargo bar; the first listed item of the
// row chosen gives the information shown. A changed count of rows scrolls the
// list to the item to choose (chooseID) and fills it again.
void NN_Inventory::fill_list(const EquipDescList* list, bool ownShip)
{
	const int mode = dealer != nullptr ? dealer->mode : DEALER_NONE;
	if (ownShip && Player_GetShipArch() != 0)
	{
		if (equipmentVersion != Player_GetEquipmentVersion())
		{
			traded = false;
			equipmentVersion = Player_GetEquipmentVersion();
			if (items.view != nullptr)
				items.view->set_equipment(Player_GetEquipment());
			items.sort(Player_GetEquipment());
			selectedItem = nullptr;
			if (dealer != nullptr && dealer->mode == DEALER_EQUIPMENT && dealer->partner != nullptr)
				dealer->update_free_hardpoint();
			if (boughtMountable)
			{
				boughtMountable = false;
				if (items.view->find_free_hardpoint(lastBought, false) == nullptr && dealer != nullptr)
					dealer->deselect();
			}
			if (boughtCargo)
			{
				boughtCargo = false;
				boughtCargoListed = true;
			}
		}
		if (collisionGroupsVersion != Player_GetCollisionGroupsVersion())
		{
			collisionGroupsVersion = Player_GetCollisionGroupsVersion();
			Archetype::Ship* ship = Archetype::GetShip(items.archID);
			if (ship != nullptr && items.view != nullptr)
			{
				items.view->set_equipment(nullptr);
				items.view->set_instance(-1, true);
				items.view->set_ship(ship->archID.get_id(), true, true);
			}
			if (items.view != nullptr)
				items.view->set_equipment(Player_GetEquipment());
			items.sort(Player_GetEquipment());
			if (mode == DEALER_EQUIPMENT)
			{
				ShipObject* object = ShipObject_GetPlayer();
				if (object != nullptr)
				{
					object->set_equipment(&items.equipment);
					object->load();
				}
			}
		}
	}
	if (cash != nullptr)
	{
		FormatNumber(buffer, Player_GetCash(), IDS_CREDITS_PREFIX);
		cash->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
	}

	unsigned int rows = 0;
	const EquipDesc* chosen = nullptr;
	const GoodInfo* chosenGood = nullptr;
	const EquipDesc* shown = nullptr;
	LocationMarket* market = nullptr;
	if (locationController.base > 0)
		market = locationController.get_market(locationController.base);
	const bool shipMode = isDealer && static_cast<NN_Dealer*>(this)->mode == DEALER_SHIPS;
	int chosenRow = -1;
	int emptyGroup = -1;

	if (!isDealer)
	{
		const int hardpoints = items.view->get_hardpoint_count();
		for (int i = 0; i < hardpoints; i++)
		{
			ShipViewHardpoint* hardpoint = items.view->get_hardpoint(i);
			if (hardpoint == nullptr)
				continue;

			unsigned int archID = 0;
			int price = 0;
			int health = 0;
			bool mountable = false;
			bool mounted = false;
			bool temporary = false;
			const int category = hardpoint->kind == HARDPOINT_KIND_EQUIPMENT ? INVENTORY_EQUIPMENT : INVENTORY_WEAPONS;
			const EquipDesc* item = list->find_equipment_item(CacheString(hardpoint->name.c_str()));
			const GoodInfo* good = nullptr;
			if (item != nullptr)
			{
				archID = item->get_arch_id();
				temporary = item->get_temporary();
				mountable = true;
				mounted = true;
				health = static_cast<int>(item->status * 100.0f);
				good = GoodList::find_by_archetype(archID);
				if ((category == tab || shipMode) && rows == static_cast<unsigned int>(hoverRow) && shown == nullptr)
					shown = item;
				if (good != nullptr && market != nullptr)
				{
					// The base buys it: its price by the item's health (an
					// item that does not combine and the player had when the
					// window opened at the used price).
					const int type = market->get_transaction_type(good->goodID);
					if (type == 0 || type == 1)
					{
						price = static_cast<int>(market->get_price(good->goodID) * item->get_status());
						if (type == 0 && !good->multiCount && openingEquipment.find_equipment_item(item->get_id()) != nullptr)
							price = UsedPrice(price);
					}
				}
				if (chooseID != SUBOBJ_ID_NONE && item->get_id() == chooseID)
					chosenRow = rows;
			}
			const bool added = add_row(&rows, archID, category, 1, price, health, mountable, mounted, temporary, true,
				hardpoint->ids, hardpoint->group, false);
			if (chosen == nullptr && added)
			{
				chosen = item;
				chosenGood = good;
				if (archID == 0)
					emptyGroup = hardpoint->group;
			}
		}
	}

	for (const EquipDesc& item : list->equip)
	{
		const GoodInfo* good = GoodList::find_by_archetype(item.get_arch_id());
		int category = NN_Inventory_GetCategory(item.get_arch_id());
		int price = 0;
		if (good != nullptr && market != nullptr)
		{
			const int type = market->get_transaction_type(good->goodID);
			if (type == 0 || type == 1)
			{
				if (category == INVENTORY_COMMODITIES)
					price = static_cast<int>(market->get_price(good->goodID));
				else
					price = static_cast<int>(market->get_price(good->goodID) * item.get_status());
				if (type == 0 && category != INVENTORY_COMMODITIES && !good->multiCount &&
					openingEquipment.find_equipment_item(item.get_id()) != nullptr)
					price = UsedPrice(price);
				else if (shipMode && category != INVENTORY_COMMODITIES && !good->multiCount)
				{
					// The ship dealer's side: the old ship's items.
					NN_Inventory* partner = static_cast<NN_Dealer*>(this)->partner;
					if (partner != nullptr && partner->openingEquipment.find_equipment_item(item.get_id()) != nullptr)
						price = UsedPrice(price);
				}
			}
		}
		const int health = static_cast<int>(item.status * 100.0f);
		bool mountable = false;
		bool mounted = false;
		if (good != nullptr && category != INVENTORY_AMMO && category != INVENTORY_COMMODITIES)
		{
			mountable = true;
			mounted = item.is_equipped();
		}
		if (shipMode)
			category = -1;

		bool added = false;
		if ((category != INVENTORY_WEAPONS && category != INVENTORY_EQUIPMENT) || !mounted)
		{
			if (chooseID != SUBOBJ_ID_NONE && item.get_id() == chooseID)
				chosenRow = rows;
			// Not highlighted: a weapon or shield without a free hardpoint,
			// ammunition without a launcher for it.
			bool unusable = false;
			if (!mounted && !isDealer && good != nullptr && (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT))
			{
				if (items.view->find_free_hardpoint(good->goodID, true) == nullptr)
					unusable = true;
			}
			else if (tab == INVENTORY_AMMO)
				unusable = !NN_Inventory_HasLauncherFor(*list, item.get_arch_id());
			if ((category == tab || shipMode) && rows == static_cast<unsigned int>(hoverRow) && shown == nullptr)
				shown = &item;
			added = add_row(&rows, item.get_arch_id(), category, item.get_count(), price, health, mountable, mounted,
				item.get_temporary(), !unusable, 0, 0, false);
		}
		if (chosen == nullptr && added)
		{
			chosen = &item;
			chosenGood = good;
		}
	}

	std::vector<unsigned int> ammunition;
	for (const EquipDesc& item : list->equip)
	{
		const unsigned int ammo = GetLauncherAmmo(item.get_arch_id());
		if (ammo == 0 || list->find_matching_cargo(ammo, 0, 1.0f) != nullptr)
			continue;
		if (std::find(ammunition.begin(), ammunition.end(), ammo) != ammunition.end())
			continue;
		if ((tab == INVENTORY_AMMO || shipMode) && rows == static_cast<unsigned int>(hoverRow) && shown == nullptr)
			shown = &item;
		const bool added = add_row(&rows, ammo, INVENTORY_AMMO, 0, 0, 100, false, false, false, 0, 0, 0, true);
		ammunition.push_back(ammo);
		if (chosen == nullptr && added)
		{
			ammoItem.set_arch_id(ammo);
			chosen = &ammoItem;
			chosenGood = GoodList::find_by_archetype(ammo);
		}
	}

	chosenTradable = false;
	if (chosen != nullptr && !chosen->is_equipped() && market != nullptr)
	{
		const int type = market->get_transaction_type(chosenGood->goodID);
		if (type == 0 || type == 1)
			chosenTradable = true;
	}
	pendingVolume = 0;
	if (shown != nullptr)
	{
		pendingVolume = static_cast<int>(shown->get_cargo_space_occupied());
		if ((tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT) && (isDealer || shown->is_equipped()))
			pendingVolume = 0;
	}
	update_rows(rows);

	if (jettisonButton != nullptr)
	{
		bool mounted = false;
		bool temporary = false;
		bool lootable = false;
		if (chosen != nullptr)
		{
			mounted = chosen->is_equipped();
			temporary = chosen->get_temporary();
			Archetype::Equipment* arch = Archetype::GetEquipment(chosen->get_arch_id());
			if (arch != nullptr)
				lootable = arch->lootable;
		}
		jettisonButton->handle_message(WIN_DISABLE, selected == -1 || mounted || jettisonTimer > 0.0f || temporary ||
			!lootable || chosen == &ammoItem, 0);
	}
	if (items.hull != nullptr)
		items.hull->handle_message(CARGOBAR_SET_AMOUNT, 100, static_cast<int>(Player_GetHullStatus() * 100.0f));

	if (rows != count)
	{
		selected = chosenRow;
		if (scrollBar != nullptr)
			scrollBar->handle_message(SCROLL_SET_RANGE, 0, rows - 1);
		if (chosenRow != -1)
		{
			const unsigned int row = chosenRow;
			if (row > first + ROWS - 1)
				first = row - (ROWS - 1);
			if (first > row)
				first = row;
			if (scrollBar != nullptr)
				scrollBar->handle_message(SCROLL_SET_POS, first, 0);
		}
		if (first != 0 && first + ROWS > rows)
		{
			first = rows > static_cast<unsigned int>(ROWS) ? rows - ROWS : 0;
			if (scrollBar != nullptr)
				scrollBar->handle_message(SCROLL_SET_POS, first, 0);
		}
		count = rows;
		fill_list(list, ownShip);
	}

	if (selected != -1 || (dealer != nullptr && dealer->selected != -1))
	{
		showShip = false;
		if (dealer != nullptr)
			dealer->showShip = false;
		if (isDealer)
			static_cast<NN_Dealer*>(this)->partner->showShip = false;
	}
	if (!isDealer && dealer == nullptr && selected == -1)
		showShip = true;
	if (showShip)
		show_info(items.archID, 0);
	else if (!shipMode && selected != -1)
	{
		if (emptyGroup != -1)
			show_info(0, emptyHardpointIds[emptyGroup]);
		else
			show_info(chosen != nullptr ? chosen->get_arch_id() : 0, 0);
	}
	else if (selected == -1 && dealer != nullptr && dealer->selected == -1)
	{
		if (dealer->mode == DEALER_SHIPS)
			show_info(0, 0x487);
		else
			clear_info();
	}
	chooseID = SUBOBJ_ID_NONE;
}

void NN_Inventory::select_row(int row)
{
	show_jettison_dialog(false);
	if (row == -1)
	{
		first = 0;
		if (scrollBar != nullptr)
			scrollBar->handle_message(SCROLL_SET_POS, 0, 0);
	}
	const bool bought = dealer == nullptr || dealer->mode == DEALER_SHIPS || dealer->mode == DEALER_EQUIPMENT;
	selectedItem = nullptr;
	selected = static_cast<int>(first) + row;
	if (dealer != nullptr)
	{
		// The dealer's count: all of the item.
		int number = 1;
		EquipDesc* item = get_selected_item();
		if (item != nullptr)
			number = item->count;
		if (number > 1)
			dealer->quantitySlider->handle_message(SCROLL_SET_RANGE, 1, number);
		dealer->quantity = number;
		dealer->quantitySlider->handle_message(SCROLL_SET_POS, number, 0);
		swprintf(dealer->buffer, std::size(dealer->buffer), L"%d", dealer->quantity);
		dealer->quantityEdit->handle_message(TEXT_SET_TEXT, AsArg(dealer->buffer), 0);
	}
	EquipDesc* item = get_selected_item();
	items.show(item, bought, item != nullptr ? NN_Inventory_GetCategory(item->get_arch_id()) : INVENTORY_NOT_TRADED);
	if (dealer != nullptr)
	{
		dealer->deselect();
		dealer->shownArch = 0;
		dealer->shownIds = 0;
	}
}

// Not at the commodity dealer: the hardpoint's item shown when it is the one
// chosen; else the tab of the hardpoint's types and, page by page from the
// list's top, its row chosen. Without one the list stays as it was.
void NN_Inventory::select_hardpoint(const char* name)
{
	if (name == nullptr)
		return;
	if (dealer != nullptr && dealer->mode == DEALER_COMMODITIES)
		return;

	selected = 0;
	selectedItem = nullptr;
	show_jettison_dialog(false);
	EquipDesc* item = get_selected_item();
	if (item != nullptr && _stricmp(item->hardpoint, name) == 0)
	{
		const bool bought = dealer == nullptr || dealer->mode == DEALER_SHIPS || dealer->mode == DEALER_EQUIPMENT;
		items.show(item, bought, NN_Inventory_GetCategory(item->get_arch_id()));
		return;
	}

	const unsigned int oldFirst = first;
	EquipDesc* oldItem = item;
	const int oldSelected = selected;
	const int oldTab = tab;
	items.view->get_types(name);
	if (items.view->has_kind(HARDPOINT_KIND_WEAPON))
		select_category(INVENTORY_WEAPONS, true);
	else if (items.view->has_kind(HARDPOINT_KIND_EQUIPMENT))
		select_category(INVENTORY_EQUIPMENT, true);
	else if (items.view->has_type(HP_CARGO))
		select_category(INVENTORY_INTERNAL, true);
	select_row(-1);
	first = 0;
	do
	{
		for (int i = 0; i < ROWS; i++)
		{
			select_row(i);
			item = get_selected_item();
			if (item != nullptr && _stricmp(item->hardpoint, name) == 0)
			{
				if (scrollBar != nullptr)
					scrollBar->handle_message(SCROLL_SET_POS, first, 0);
				return;
			}
		}
		first++;
	}
	while (item != nullptr);
	first = oldFirst;
	selected = oldSelected;
	selectedItem = oldItem;
	tab = oldTab;
}

int NN_Inventory::get_category(const EquipDesc* item)
{
	if (item == nullptr)
		return INVENTORY_NOT_TRADED;
	return NN_Inventory_GetCategory(item->get_arch_id());
}

void NN_Inventory::update_tabs()
{
	if (tabs[1] != nullptr)
		tabs[1]->handle_message(WIN_SET_SELECTED, tab == INVENTORY_INTERNAL, 0);
	if (tabs[0] != nullptr)
		tabs[0]->handle_message(WIN_SET_SELECTED, tab == INVENTORY_WEAPONS, 0);
	if (tabs[2] != nullptr)
		tabs[2]->handle_message(WIN_SET_SELECTED, tab == INVENTORY_EQUIPMENT, 0);
	if (tabs[3] != nullptr)
		tabs[3]->handle_message(WIN_SET_SELECTED, tab == INVENTORY_COMMODITIES, 0);
	if (tabs[4] != nullptr)
		tabs[4]->handle_message(WIN_SET_SELECTED, tab == INVENTORY_AMMO, 0);
}

void NN_Inventory::jettison()
{
	if (selected == -1 || unknown4E3)
		return;
	// As shipped: a chosen row without an item is not tested.
	EquipDesc* item = get_selected_item();
	if (item->is_equipped())
		return;

	jettisonCount = 1;
	jettisonMax = item->count;
	if (jettisonMax == 1)
	{
		show_jettison_dialog(false);
		JettisonChosen(*this);
	}
	else
	{
		show_jettison_dialog(true);
		jettisonDialog[1]->handle_message(SCROLL_SET_RANGE, 1, jettisonMax);
		jettisonDialog[1]->handle_message(SCROLL_SET_POS, jettisonCount, 0);
		swprintf(buffer, std::size(buffer), L"%d", jettisonCount);
		jettisonDialog[3]->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
	}
}

// The item of the row chosen, counted as fill_list lists them: on the
// inventory the hardpoints of the tab first, then the items of the tab (the
// mounted weapons and shields are their hardpoints' rows); on the ship
// dealer's side every item.
EquipDesc* NN_Inventory::get_selected_item()
{
	if (selected == -1)
	{
		selectedItem = nullptr;
		return nullptr;
	}
	// The item kept, while it is still in the list: the ship's equipment can
	// change while the window is open (an item destroyed, dropped or
	// jettisoned), and the pointer then names an item that is gone. (Only
	// the pointer's value is compared; it is not followed.)
	if (selectedItem != nullptr)
	{
		for (EquipDesc& item : items.equipment.equip)
		{
			if (&item == selectedItem)
				return selectedItem;
		}
		selectedItem = nullptr;
	}

	const bool all = isDealer && static_cast<NN_Dealer*>(this)->mode == DEALER_SHIPS;
	int row = 0;
	if (!isDealer)
	{
		const int hardpoints = items.view->get_hardpoint_count();
		for (int i = 0; i < hardpoints; i++)
		{
			ShipViewHardpoint* hardpoint = items.view->get_hardpoint(i);
			if (hardpoint == nullptr)
				continue;
			const int category = hardpoint->kind == HARDPOINT_KIND_EQUIPMENT ? INVENTORY_EQUIPMENT : INVENTORY_WEAPONS;
			if (all || category == tab)
			{
				EquipDesc* item = items.equipment.find_equipment_item(CacheString(hardpoint->name.c_str()));
				if (row == selected)
					return selectedItem = item;
				row++;
			}
		}
	}
	for (EquipDesc& item : items.equipment.equip)
	{
		const int category = get_category(&item);
		if (category == INVENTORY_NOT_TRADED || (!all && category != tab))
			continue;
		if (!item.is_equipped() || (tab != INVENTORY_WEAPONS && tab != INVENTORY_EQUIPMENT))
		{
			if (row == selected)
				return selectedItem = &item;
			row++;
		}
	}
	return selectedItem;
}

void NN_Inventory::take_dealer_item()
{
	if (dealer == nullptr)
		return;
	EquipDesc* item = dealer->get_selected_item();
	if (item == nullptr)
		return;
	const int number = dealer->quantity;
	if (number == 0)
		return;

	item->make_internal();
	item->set_equipped(false);
	const char* hardpoint = items.view->find_free_hardpoint(item, false);
	if (hardpoint == nullptr)
		hardpoint = EquipDesc::CARGO_BAY_HP_NAME.value;
	if (items.install(item, CacheString(hardpoint), number, true))
		dealer->items.remove(item, number);
	selectedItem = nullptr;
	dealer->selectedItem = nullptr;
}

void NN_Inventory::clear_info()
{
	if (info != nullptr && isDealer)
		ClearRichText(info);
	if (dealer != nullptr && dealer->info != nullptr)
		ClearRichText(dealer->info);
	if (facts != nullptr)
	{
		ClearRichText(facts);
		ClearRichText(stats);
		ClearRichText(values);
	}
	shownArch = 0;
	if (dealer != nullptr)
		dealer->shownArch = 0;
}

// The dealer's chosen good bought (at most the base's stock): the equipment
// dealer's good mounted on the free hardpoint found for it (a gun that needs
// no ammunition into the weapon groups), or an internal item mounted when
// none of its class is, else carried. The price with the free ammunition
// paid, and the free ammunition carried as far as the hold and the player's
// ammunition limit take it.
void NN_Inventory::buy(unsigned int amount)
{
	if (amount == 0 || dealer == nullptr)
		return;
	const unsigned int good = dealer->get_chosen_good();
	const GoodInfo* goodInfo = GoodList::find_by_id(good);
	if (goodInfo == nullptr)
		return;

	LocationMarket* market = locationController.get_market(locationController.base);
	LocationMarketGood* stock = market->find_good(good);
	if (stock != nullptr && stock->count > 0)
	{
		if (static_cast<unsigned int>(stock->count) < amount)
			amount = stock->count;
		stock->count -= amount;
		market->buy(locationController.base, good, amount);
		if (stock->count == 0 && facts != nullptr)
			clear_info();

		const unsigned int arch = goodInfo->archID;
		bool carried = true;
		if (dealer->mode == DEALER_EQUIPMENT)
		{
			if (*freeHardpoint.value != 0)
			{
				Player_ReqMountItem(arch, freeHardpoint, 1.0f);
				carried = false;
				if (FiresWithoutAmmo(arch))
					weaponGroups.add_weapon(0, freeHardpoint.value);
				Messaging_Say(VoiceLine("mounted"), false);
				items.play_sound(arch);
			}
			else if (NN_Inventory_GetCategory(arch) != INVENTORY_INTERNAL || amount != 1 || arch == nanobotsID ||
				arch == batteriesID || is_class_mounted(arch))
			{
				Player_ReqAddCargo(arch, amount, 1.0f);
				Messaging_Say(VoiceLine("loaded_into_cargo_hold"), false);
			}
			else
			{
				Player_ReqAddInternalItem(arch, 1.0f);
				Messaging_Say(VoiceLine("mounted"), false);
			}
		}
		else
			Player_ReqAddCargo(arch, amount, 1.0f);
		Player_ReqRemoveCash(get_price_with_ammo(stock->info.goodID) * amount);
		nothingTraded = false;
		traded = true;

		if (goodInfo->freeAmmoArchetype != 0 && goodInfo->freeAmmoCount > 0)
		{
			const float volume = carried ? GetArchVolume(arch) : 0.0f;
			float ammoVolume = 0.0f;
			Archetype::Equipment* ammoArch = Archetype::GetEquipment(goodInfo->freeAmmoArchetype);
			int ammo = goodInfo->freeAmmoCount;
			const unsigned int ammoGood = Arch2Good(goodInfo->freeAmmoArchetype);
			LocationMarketGood* ammoStock = nullptr;
			if (ammoArch != nullptr)
			{
				ammoVolume = ammoArch->volume;
				ammoStock = market->find_good(ammoGood);
				if (ammoStock == nullptr || ammoStock->count <= 0)
					ammo = 0;
				else if (ammoStock->count < ammo)
					ammo = ammoStock->count;
			}
			const float space = Player_GetCargoCapacity() - Player_GetCargoSpaceOccupied() - amount * volume;
			int fit = ammo;
			if (ammoVolume != 0.0f)
			{
				fit = static_cast<int>(space / ammoVolume);
				if (fit > ammo)
					fit = ammo;
			}
			int room = MAX_PLAYER_AMMO;
			const EquipDesc* held = items.equipment.find_matching_cargo(goodInfo->freeAmmoArchetype, 0, 1.0f);
			if (held != nullptr)
				room -= held->count;
			if (fit > room)
				fit = room;
			if (fit > 0)
			{
				// The base sells only the rounds the player gets.
				if (ammoStock != nullptr)
				{
					ammoStock->count -= fit;
					market->buy(locationController.base, ammoGood, fit);
				}
				Player_ReqAddCargo(goodInfo->freeAmmoArchetype, fit, 1.0f);
			}
		}
	}
	if (dealer->mode != DEALER_SHIPS)
	{
		lastBought = good;
		if (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT)
			boughtMountable = true;
		else
			boughtCargo = true;
	}
}

// The chosen item sold (at most the count held): an item that does not
// combine and the player had when the window opened at the used price by its
// health, else at the price. The repair entry of the nav bar is enabled again
// (also when the base does not trade the item).
void NN_Inventory::sell(unsigned int amount)
{
	if (amount == 0)
		return;
	EquipDesc* item = get_selected_item();
	if (item == nullptr)
		return;

	if (tab == INVENTORY_WEAPONS)
		weaponGroups.remove_weapon(item->hardpoint.value);
	LocationMarket* market = locationController.get_market(locationController.base);
	const unsigned int good = Arch2Good(item->get_arch_id());
	LocationMarketGood* marketGood = market->find_good(good);
	if (marketGood != nullptr)
	{
		const unsigned int held = item->count;
		if (held < amount)
			amount = held;
		marketGood->count += amount;
		int paid;
		if (NN_Inventory_GetCategory(item->get_arch_id()) != INVENTORY_COMMODITIES &&
			!arch_is_combinable(item->get_arch_id()) && openingEquipment.find_equipment_item(item->get_id()) != nullptr)
		{
			// The used price per item, as the list shows it.
			paid = UsedPrice(static_cast<int>(market->get_price(marketGood->info.goodID) * item->get_status())) * amount;
		}
		else
			paid = static_cast<int>(market->get_price(marketGood->info.goodID) * amount);
		Player_ReqAddCash(paid);
		traded = true;
		market->sell(locationController.base, good, amount);
		Player_ReqRemoveItem(item->get_id(), amount);
		items.set_ship(Player_GetEquipment(), true);
		nothingTraded = false;
		if (amount == held && facts != nullptr)
			clear_info();
	}
	NavBar_SetRepairDisabled(false);
}

// The price at the base with the free ammunition: as many rounds as the base
// has, the hold takes (the dealer's: its partner's hold) after the good and
// the player may still carry, each at the base's price.
int NN_Inventory::get_price_with_ammo(unsigned int good)
{
	LocationMarket* market = locationController.get_market(locationController.base);
	if (market == nullptr)
		return 0;

	int price = static_cast<int>(market->get_price(good));
	const GoodInfo* goodInfo = GoodList::find_by_id(good);
	if (goodInfo != nullptr && goodInfo->freeAmmoArchetype != 0 && goodInfo->freeAmmoCount > 0)
	{
		const unsigned int ammo = Arch2Good(goodInfo->freeAmmoArchetype);
		const int ammoPrice = static_cast<int>(market->get_price(ammo));
		int number = goodInfo->freeAmmoCount;
		LocationMarketGood* stock = market->find_good(ammo);
		if (stock == nullptr || stock->count <= 0)
			number = 0;
		else if (stock->count < number)
			number = stock->count;

		InventoryItems& ship = isDealer ? static_cast<NN_Dealer*>(this)->partner->items : items;
		const float volume = GetGoodVolume(good);
		const float ammoVolume = GetGoodVolume(ammo);
		if (volume > 0.0f && ammoVolume > 0.0f)
		{
			float capacity, used;
			ship.get_cargo(capacity, used);
			int fit = static_cast<int>((capacity - used - volume) / ammoVolume);
			if (fit < 0)
				fit = 0;
			if (number > fit)
				number = fit;
		}
		int room = MAX_PLAYER_AMMO;
		const EquipDesc* held = ship.equipment.find_matching_cargo(goodInfo->freeAmmoArchetype, 0, 1.0f);
		if (held != nullptr)
			room -= held->count;
		if (number > room)
			number = room;
		price += number * ammoPrice;
	}
	return price;
}

void NN_Inventory::select_category(int category, bool dealerToo)
{
	tab = category;
	if (dealer == nullptr && !isDealer)
		inventoryTab = category;
	first = 0;
	selected = -1;
	update_tabs();
	show_jettison_dialog(false);
	deselect();
	if (scrollBar != nullptr)
		scrollBar->handle_message(SCROLL_SET_POS, 0, 0);
	if (dealer != nullptr && dealerToo && dealer->mode != DEALER_COMMODITIES)
	{
		dealer->select_category(tab, true);
		dealer->deselect();
	}
	if (items.view != nullptr)
	{
		// The view shows the hardpoints of the tab's kind.
		switch (category)
		{
		case INVENTORY_WEAPONS:
			items.view->handle_message(SHIPVIEW_SET_HARDPOINT_KIND, HARDPOINT_KIND_WEAPON, 0);
			break;
		case INVENTORY_EQUIPMENT:
			items.view->handle_message(SHIPVIEW_SET_HARDPOINT_KIND, HARDPOINT_KIND_EQUIPMENT, 0);
			break;
		case INVENTORY_AMMO:
		case INVENTORY_INTERNAL:
		case INVENTORY_COMMODITIES:
		case INVENTORY_NOT_TRADED:
			items.view->handle_message(SHIPVIEW_SET_HARDPOINT_KIND, HARDPOINT_KIND_OTHER, 0);
			break;
		}
	}
}

// The rows past the list hidden (all of them while the ship dealer's trade-in
// is pending); the prices and good deals only where something is traded:
// beside the equipment dealer but in the commodity tab, beside the commodity
// dealer in the commodity tab, beside the ship dealer, on the dealer's side.
// The mount buttons off outside a base (on the dealer's side: but at the ship
// dealer). The commodity's bases button for a commodity chosen.
void NN_Inventory::update_rows(unsigned int rows)
{
	const bool tradeIn = isDealer && static_cast<NN_Dealer*>(this)->tradeInPending;
	for (int i = 0; i < ROWS; i++)
	{
		const bool empty = first + i >= rows || tradeIn;
		const bool noDealer = empty || (dealer != nullptr && !dealer->visible);
		bool noTrade = true;
		if (dealer != nullptr)
		{
			if (dealer->mode == DEALER_EQUIPMENT)
			{
				if (tab != INVENTORY_COMMODITIES)
					noTrade = false;
			}
			else if (dealer->mode == DEALER_COMMODITIES && tab == INVENTORY_COMMODITIES)
				noTrade = false;
			if (dealer->mode == DEALER_SHIPS)
				noTrade = false;
		}
		if (isDealer)
			noTrade = false;

		if (rowNames[i] != nullptr)
			rowNames[i]->handle_message(WIN_HIDE, empty, 0);
		if (rowPrices[i] != nullptr)
			rowPrices[i]->handle_message(WIN_HIDE, noDealer || noTrade, 0);
		if (rowCounts[i] != nullptr && empty)
			rowCounts[i]->handle_message(WIN_HIDE, 1, 0);
		if (rowDeals[i] != nullptr)
			rowDeals[i]->handle_message(WIN_HIDE, noDealer || noTrade, 0);
		if (rowDamage[i] != nullptr)
			rowDamage[i]->handle_message(WIN_HIDE, empty, 0);
		if (rowMissionTexts[i] != nullptr)
			rowMissionTexts[i]->handle_message(WIN_HIDE, empty, 0);
		if (rowMountToggles[i] != nullptr)
		{
			if (empty || tab == INVENTORY_COMMODITIES || tab == INVENTORY_AMMO)
				rowMountToggles[i]->handle_message(WIN_HIDE, 1, 0);
			if (isDealer)
			{
				if (static_cast<NN_Dealer*>(this)->mode != DEALER_SHIPS)
					rowMountToggles[i]->handle_message(WIN_DISABLE, 1, 0);
			}
			else if (!Player_InBase())
				rowMountToggles[i]->handle_message(WIN_DISABLE, 1, 0);
		}
		if (rowViews[i] != nullptr && rowButtons[i] != nullptr && rowMeshes[i] != nullptr)
		{
			rowButtons[i]->handle_message(WIN_HIDE, 0, 0);
			rowMeshes[i]->handle_message(WIN_HIDE, empty, 0);
			rowViews[i]->handle_message(WIN_HIDE, 0, 0);
			rowViews[i]->handle_message(WIN_DISABLE, empty, 0);
			rowButtons[i]->handle_message(WIN_DISABLE, empty, 0);
			if (empty)
			{
				rowViews[i]->handle_message(WIN_SET_TOOLTIP, 0, 0);
				rowButtons[i]->handle_message(WIN_SET_TOOLTIP, 0, 0);
			}
		}
	}

	if (tradeRouteButton != nullptr && tradeRouteText != nullptr)
	{
		EquipDesc* item = get_selected_item();
		const bool temporary = item != nullptr && item->get_temporary();
		if (tab == INVENTORY_COMMODITIES && selected != -1 && !temporary && !is_scanner() &&
			(jettisonDialog[0] == nullptr || !jettisonDialog[0]->visible))
		{
			tradeRouteButton->show();
			tradeRouteText->show();
			return;
		}
		tradeRouteButton->hide();
		tradeRouteText->hide();
	}
}

// Weapons and shields: unmounted into the hold when it has room (the item
// chosen again when the list is filled), or mounted on a free hardpoint;
// the view updated or the ship's equipment sent. Other items: mounting one
// unmounts the others of its class - at the equipment dealer through the
// server, else on the list.
void NN_Inventory::mount_item(EquipDesc* item, int unmount)
{
	const int category = get_category(item);
	if (category != INVENTORY_WEAPONS && category != INVENTORY_EQUIPMENT)
	{
		const bool request = dealer != nullptr && dealer->mode == DEALER_EQUIPMENT;
		if (!unmount)
		{
			Archetype::Equipment* arch = Archetype::GetEquipment(item->get_arch_id());
			if (arch != nullptr)
			{
				const Archetype::AClassType type = arch->get_class_type();
				for (EquipDesc& other : items.equipment.equip)
				{
					if (&other == item)
						continue;
					Archetype::Equipment* otherArch = Archetype::GetEquipment(other.get_arch_id());
					if (otherArch == nullptr || otherArch->get_class_type() != type)
						continue;
					if (request)
						Player_ReqModifyItem(other.id, other.hardpoint, other.count, other.get_status(), false);
					else
						other.set_equipped(false);
				}
			}
			if (request)
				Player_ReqModifyItem(item->id, item->hardpoint, item->count, item->get_status(), true);
			else
				item->set_equipped(true);
		}
		else if (request)
			Player_ReqModifyItem(item->id, item->hardpoint, item->count, item->get_status(), false);
		else
			item->set_equipped(false);
		return;
	}

	chooseID = item->id;
	if (unmount)
	{
		const float volume = item->get_arch_id() != 0 ? GetArchVolume(item->get_arch_id()) : 0.0f;
		int number = item->count;
		if (number < 1)
			number = 1;
		float capacity, used;
		items.get_cargo(capacity, used);
		// What takes no room fits even in an overfull hold.
		const int need = static_cast<int>(number * volume);
		if (need > 0 && need > static_cast<int>(capacity - used))
		{
			Messaging_Say(VoiceLine("insufficient_cargo_space"), false);
			return;
		}
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_DETACH);
		if (category == INVENTORY_WEAPONS)
			weaponGroups.remove_weapon(item->hardpoint.value);
		item->make_internal();
		item->set_equipped(false);
	}
	else
	{
		const char* hardpoint = items.view->find_free_hardpoint(item, false);
		if (hardpoint == nullptr)
		{
			Messaging_Say(VoiceLine("no_place_to_mount"), false);
			return;
		}
		item->set_hardpoint(CacheString(hardpoint));
		item->set_equipped(true);
		Messaging_Say(VoiceLine("mounted"), false);
		items.play_sound(Arch2Good(item->get_arch_id()));
		if (FiresWithoutAmmo(item->get_arch_id()))
			weaponGroups.add_weapon(0, hardpoint);
	}

	const bool bought = dealer == nullptr || dealer->mode == DEALER_SHIPS || dealer->mode == DEALER_EQUIPMENT;
	items.show(item, bought, NN_Inventory_GetCategory(item->get_arch_id()));
	if (dealer != nullptr)
	{
		if (dealer->mode != DEALER_EQUIPMENT)
			items.update_view();
		else
			SendEquipment(items.equipment);
	}
	else if (unmount && isDealer)
	{
		if (static_cast<NN_Dealer*>(this)->mode == DEALER_SHIPS)
			items.update_view();
	}
	else
		SendEquipment(items.equipment);
}

bool NN_Inventory::is_class_mounted(unsigned int archID)
{
	Archetype::Equipment* arch = Archetype::GetEquipment(archID);
	if (arch == nullptr)
		return false;

	const Archetype::AClassType type = arch->get_class_type();
	for (const EquipDesc& item : items.equipment.equip)
	{
		Archetype::Equipment* other = Archetype::GetEquipment(item.get_arch_id());
		if (other != nullptr && other->get_class_type() == type && item.is_equipped())
			return true;
	}
	return false;
}

void NN_Inventory::move_to(const Vector& position)
{
	WinControl::move_to(position);
	if (dealer != nullptr)
		dealer->move_to(position);
}

// ---- NN_Dealer --------------------------------------------------------------

NN_Dealer::NN_Dealer() : partner(nullptr), mode(DEALER_COMMODITIES), package(0), unknown980(1), unknown984(false),
	quantity(1), tradeInPending(false), welcomeText(nullptr), welcomeLine(nullptr), welcomeHelp(nullptr),
	buyText(nullptr), buyArrow(nullptr), sellText(nullptr), sellArrow(nullptr), tradeButton(nullptr),
	quantityPrompt(nullptr), quantitySlider(nullptr), quantityText(nullptr), quantityPrice(nullptr),
	quantityTotal(nullptr), quantityTotalText(nullptr), quantityEdit(nullptr), transferQuantity(nullptr),
	messageText(nullptr), plusMinus(nullptr), continueButton(nullptr), continueText(nullptr), shipBuyProblem(nullptr),
	backButton(nullptr), shipPrice(nullptr), noneChosen(true), hullPrice(0), tradeInValue(0)
{
	// (The shipped constructor leaves the controls and the trade-in value
	// uninitialised until create_controls / reset_trade_in.)
	isDealer = true;
	reputation = NN_Inventory_GetBaseFeeling();
	if (SinglePlayer())
		Player_ReqRankLevel();
	else
		g_pServer->RequestPlayerStats(clientID);
}

void NN_Dealer::show_message(unsigned int ids, int value)
{
	messageText->handle_message(WIN_HIDE, 0, 0);
	buyText->handle_message(WIN_HIDE, 1, 0);
	buyArrow->handle_message(WIN_HIDE, 1, 0);
	sellText->handle_message(WIN_HIDE, 1, 0);
	sellArrow->handle_message(WIN_HIDE, 1, 0);
	tradeButton->handle_message(WIN_HIDE, 1, 0);
	quantityPrompt->handle_message(WIN_HIDE, 1, 0);
	quantitySlider->handle_message(WIN_HIDE, 1, 0);
	quantityText->handle_message(WIN_HIDE, 1, 0);
	quantityPrice->handle_message(WIN_HIDE, 1, 0);
	quantityTotal->handle_message(WIN_HIDE, 1, 0);
	transferPrice->handle_message(WIN_HIDE, 1, 0);
	quantityTotalText->handle_message(WIN_HIDE, 1, 0);
	quantityEdit->handle_message(WIN_HIDE, 1, 0);
	plusMinus->handle_message(WIN_HIDE, 1, 0);
	if (value == 0)
		messageText->handle_message(TEXT_SET_IDS, ids, 0);
	else
	{
		LoadResourceString(resourceModule, ids, NeuroNet_Buffer(), neuroNetBufferSize);
		swprintf(NeuroNet_Text(), neuroNetBufferSize, NeuroNet_Buffer(), value);
		messageText->handle_message(TEXT_SET_TEXT, AsArg(NeuroNet_Text()), 0);
	}
}

// A count of nanobots or shield batteries limited by the ship's limit less
// what the list holds of them (a limit below 0: none).
static int LimitToShip(int count, int limit, const EquipDescList& equipment, unsigned int archID)
{
	const EquipDesc* held = equipment.find_matching_cargo(archID, 0, 1.0f);
	const int have = held != nullptr ? held->count : 0;
	if (count > limit - have && limit >= 0)
		count = limit - have;
	return count;
}

// Shown with the partner; the partner borrows the information panes. While
// active: the list of the mode; the panel - the buy / sell texts by the side
// something is chosen on, the transfer row and the count's controls while
// anything is; the count's limits: buying, how many the player can buy (the
// money, the hold, the stock, the level and reputation the good needs, a free
// hardpoint, the ship's nanobot and battery limits) with the reason shown
// when none; selling, the count there is. At the ship dealer the package's
// cost against the player's cash.
void NN_Dealer::update()
{
	if (partner != nullptr)
	{
		visible = partner->visible;
		if (partner->facts == nullptr)
		{
			partner->facts = facts;
			partner->stats = stats;
			partner->values = values;
		}
	}
	WinControl::update();
	if (!active)
		return;

	switch (mode)
	{
	case DEALER_COMMODITIES:
	case DEALER_EQUIPMENT:
		list_goods();
		break;
	case DEALER_SHIPS:
	{
		fill_list(&items.equipment, false);
		EquipDesc* item = get_selected_item();
		if (item != nullptr)
			show_info(item->get_arch_id(), 0);
		break;
	}
	}
	unknown4E2 = false;
	messageText->handle_message(WIN_HIDE, 1, 0);

	// What is chosen: here the dealer's good (buying), on the partner the
	// player's item (selling).
	const bool chosen = selected != -1;
	bool partnerChosen = partner->get_selected_item() != nullptr;
	bool any = chosen || partnerChosen;
	if (tradeInPending)
	{
		any = false;
		partnerChosen = false;
	}
	welcomeText->handle_message(WIN_HIDE, any, 0);
	welcomeLine->handle_message(WIN_HIDE, any, 0);
	welcomeHelp->handle_message(WIN_HIDE, any, 0);
	buyText->handle_message(WIN_HIDE, !chosen, 0);
	buyArrow->handle_message(WIN_HIDE, !chosen, 0);
	sellText->handle_message(WIN_HIDE, !partnerChosen, 0);
	sellArrow->handle_message(WIN_HIDE, !partnerChosen, 0);
	tradeButton->handle_message(WIN_HIDE, !any, 0);
	transfer[0]->handle_message(WIN_HIDE, !any, 0);
	transfer[1]->handle_message(WIN_HIDE, !any, 0);
	transfer[2]->handle_message(WIN_HIDE, !any, 0);
	transfer[3]->handle_message(WIN_HIDE, !any, 0);
	transferQuantity->handle_message(WIN_HIDE, !any, 0);
	transfer[4]->handle_message(WIN_HIDE, !partnerChosen, 0);
	transfer[5]->handle_message(WIN_HIDE, !any, 0);
	if (mode != DEALER_COMMODITIES)
		transfer[6]->hide();
	else
	{
		transfer[6]->handle_message(WIN_HIDE, !any, 0);
		static_cast<WireButtonControl*>(tradeButton)->sound =
			chosen ? INTERFACE_SOUND_BUY_COMMODITY : INTERFACE_SOUND_SELECT_ITEM;
	}
	quantityPrompt->handle_message(WIN_HIDE, !any, 0);
	quantitySlider->handle_message(WIN_HIDE, !any, 0);
	quantityText->handle_message(WIN_HIDE, !any, 0);
	quantityPrice->handle_message(WIN_HIDE, !any, 0);
	quantityTotal->handle_message(WIN_HIDE, !any, 0);
	transferPrice->handle_message(WIN_HIDE, !any, 0);
	quantityTotalText->handle_message(WIN_HIDE, !any, 0);
	quantityEdit->handle_message(WIN_HIDE, !any, 0);
	plusMinus->handle_message(WIN_HIDE, !any, 0);
	if (mode == DEALER_SHIPS)
		tradeButton->handle_message(WIN_SET_TOOLTIP, 0x32D, 0);
	else if (chosen)
		tradeButton->handle_message(WIN_SET_TOOLTIP, 0x32E, 0);
	else
		tradeButton->handle_message(WIN_SET_TOOLTIP, 0x32F, 0);
	plusMinus->handle_message(TEXT_SET_IDS, chosen ? 0x482 : 0x481, 0);

	// A new choice: the count back to 1 (selling: all of the item).
	if (noneChosen != !any)
	{
		noneChosen = !any;
		quantity = 1;
		EquipDesc* item = partner->get_selected_item();
		if (item != nullptr)
			quantity = item->count;
		quantitySlider->handle_message(SCROLL_SET_POS, quantity, 0);
		swprintf(buffer, std::size(buffer), L"%d", quantity);
		quantityEdit->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
	}

	int number = 0;
	if (any)
	{
		FormatNumber(buffer, chosenPrice, -1);
		transferPrice->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
		if (quantity == 0)
		{
			quantity = 1;
			swprintf(buffer, std::size(buffer), L"%d", 1);
			quantityEdit->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
		}
		if (selected != -1)
		{
			float requiredLevel = 0.0f;
			number = chosenCount;
			// (The shipped code leaves the reason uninitialised at the ship
			// dealer unless a limit sets it.)
			int reason = BUY_OK;
			if (mode != DEALER_SHIPS)
			{
				const unsigned int good = get_chosen_good();
				number = get_buy_count(good, &reason);
				if ((reason == BUY_OK || reason == BUY_NO_MONEY) && locationController.base > 0)
				{
					LocationMarket* market = locationController.get_market(locationController.base);
					if (market != nullptr)
					{
						requiredLevel = market->get_rep(good);
						const int level = Player_GetRankLevel();
						const float requiredReputation = market->get_rank(good);
						if (SinglePlayer() && level >= 0 && level < 999 && level < requiredLevel)
						{
							reason = BUY_LOW_RANK;
							number = 0;
						}
						else if (reputation < requiredReputation)
						{
							reason = BUY_LOW_REPUTATION;
							number = 0;
						}
						if (partner->tab == INVENTORY_WEAPONS || partner->tab == INVENTORY_EQUIPMENT)
						{
							if (partner->items.view->find_free_hardpoint(good, true) == nullptr)
							{
								reason = BUY_NO_HARDPOINT;
								number = 0;
							}
							else if (number > 0 && partner->items.view->find_free_hardpoint(good, false) == nullptr)
							{
								reason = BUY_NO_FREE_HARDPOINT;
								number = 0;
							}
						}
					}
				}
			}
			else
			{
				// The ship dealer: as much of the item as the hold and the
				// ship's limits take.
				EquipDesc* item = get_selected_item();
				if (item != nullptr && partner != nullptr)
				{
					if (item->get_arch_id() != 0)
					{
						const float volume = GetArchVolume(item->get_arch_id());
						if (volume > 0.0f)
						{
							float capacity, used;
							partner->items.get_cargo(capacity, used);
							const int room = static_cast<int>((capacity - used) / volume);
							if (number >= room)
								number = room;
							if (number == 0)
								reason = BUY_HOLD_FULL;
						}
					}
					const unsigned int archID = item->get_arch_id();
					if (archID == nanobotsID || archID == batteriesID)
					{
						Archetype::Ship* ship = Archetype::GetShip(partner->items.archID);
						if (ship != nullptr)
						{
							if (archID == nanobotsID)
							{
								number = LimitToShip(number, ship->nanobotLimit, partner->items.equipment, nanobotsID);
								if (number <= 0)
								{
									number = 0;
									reason = BUY_NANOBOT_LIMIT;
								}
							}
							else
							{
								number = LimitToShip(number, ship->shieldBatteryLimit, partner->items.equipment,
									batteriesID);
								if (number <= 0)
								{
									number = 0;
									reason = BUY_BATTERY_LIMIT;
								}
							}
						}
					}
				}
			}

			if (number == 0)
			{
				switch (reason)
				{
				case BUY_HOLD_FULL:
					show_message(0x490, 0);
					break;
				case BUY_NO_ROOM:
					show_message(0x47E, 0);
					break;
				case BUY_NO_MONEY:
					show_message(0x47F, 0);
					break;
				case BUY_NO_SHIP:
					show_message(0x480, 0);
					break;
				case BUY_LOW_REPUTATION:
					show_message(0x61C, 0);
					break;
				case BUY_LOW_RANK:
					show_message(0x61B, static_cast<int>(requiredLevel));
					break;
				case BUY_NO_HARDPOINT:
					show_message(0x637, 0);
					break;
				case BUY_NO_FREE_HARDPOINT:
					show_message(0x63F, 0);
					break;
				case BUY_NANOBOT_LIMIT:
					show_message(0x3A4, 0);
					break;
				case BUY_BATTERY_LIMIT:
					show_message(0x3A5, 0);
					break;
				case BUY_AMMO_LIMIT:
					show_message(0x3CF, 0);
					break;
				}
			}
			else
			{
				quantitySlider->handle_message(SCROLL_SET_RANGE, 1, number);
				if (quantity > number)
				{
					quantity = number;
					quantitySlider->handle_message(SCROLL_SET_POS, number, 0);
					swprintf(buffer, std::size(buffer), L"%d", quantity);
					quantityEdit->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
				}
			}
			swprintf(buffer, std::size(buffer), L"%d", number);
			transferQuantity->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
			if (number > 1)
			{
				quantityEdit->handle_message(EDIT_SET_ACTIVE, 1, 8);
				quantityPrompt->handle_message(WIN_HIDE, 0, 0);
			}
			else
			{
				quantityEdit->handle_message(EDIT_SET_ACTIVE, 0, 0);
				quantityPrompt->handle_message(WIN_HIDE, 1, 0);
			}
			Archetype::Equipment* arch = Archetype::GetEquipment(chosenArch);
			if (arch != nullptr && arch->get_class_type() == Archetype::ENGINE && mode == DEALER_SHIPS)
				show_message(0x52D, 0);
		}
		else
		{
			// Selling: mission cargo and engines cannot be sold.
			quantitySlider->handle_message(SCROLL_SET_RANGE, 1, chosenCount);
			if ((mode == DEALER_COMMODITIES || mode == DEALER_EQUIPMENT) && partner != nullptr)
			{
				EquipDesc* item = partner->get_selected_item();
				if (item != nullptr && item->get_temporary())
					show_message(0x575, 0);
			}
			Archetype::Equipment* arch = Archetype::GetEquipment(chosenArch);
			if (arch != nullptr && arch->get_class_type() == Archetype::ENGINE)
				show_message(mode != DEALER_SHIPS ? 0x52C : 0x52D, 0);
			swprintf(buffer, std::size(buffer), L"%d", chosenCount);
			transferQuantity->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
			if (chosenCount > 1)
				quantityEdit->handle_message(EDIT_SET_ACTIVE, 1, 8);
			else
				quantityEdit->handle_message(EDIT_SET_ACTIVE, 0, 0);
		}
		FormatNumber(buffer, quantity * chosenPrice, -1);
		quantityTotalText->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
	}

	if (mode == DEALER_SHIPS)
	{
		if (selected == -1 && partner->selected == -1)
			welcomeHelp->show();
		else
			welcomeHelp->hide();
		const int mine = Inventory_GetItemsValue(items.equipment, static_cast<int>(reinterpret_cast<intptr_t>(&items)),
			&partner->openingEquipment);
		const int theirs = Inventory_GetItemsValue(partner->items.equipment,
			static_cast<int>(reinterpret_cast<intptr_t>(&partner->items)), &partner->openingEquipment);
		int cost = hullPrice - mine + theirs;
		if (cost < 0)
			cost = 0;
		FormatNumber(buffer, cost, 0x3C9);
		// (The shipped code does not test the price's text: the dealer makes
		// it only for a player who has a ship.)
		if (shipPrice != nullptr)
			shipPrice->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
		int price = hullPrice - tradeInValue - mine + theirs;
		if (shipBuyProblem != nullptr && price > Player_GetCash())
		{
			continueButton->handle_message(WIN_HIDE, 1, 0);
			continueText->handle_message(WIN_HIDE, 1, 0);
			price -= Player_GetCash();
			FormatNumber(buffer, price, -1);
			LoadResourceString(resourceModule, 0x630, NeuroNet_Buffer(), neuroNetBufferSize);
			swprintf(NeuroNet_Text(), neuroNetBufferSize, NeuroNet_Buffer(), buffer);
			shipBuyProblem->handle_message(TEXT_SET_TEXT, AsArg(NeuroNet_Text()), 0);
		}
		else
		{
			continueButton->handle_message(WIN_HIDE, 0, 0);
			continueText->handle_message(WIN_HIDE, 0, 0);
			shipBuyProblem->handle_message(TEXT_SET_IDS, 0, 0);
		}
	}

	// The partner's trades: the buttons off until the equipment comes back
	// from the server; the message cleared after a purchase; the choice
	// dropped when the good bought last cannot be bought again.
	if (partner->traded)
	{
		tradeButton->handle_message(WIN_HIDE, 1, 0);
		buyText->handle_message(WIN_HIDE, 1, 0);
		buyArrow->handle_message(WIN_HIDE, 1, 0);
		sellText->handle_message(WIN_HIDE, 1, 0);
		sellArrow->handle_message(WIN_HIDE, 1, 0);
	}
	if (partner->boughtCargo || partner->boughtMountable)
		messageText->handle_message(TEXT_SET_IDS, 0, 0);
	if (partner->boughtCargoListed)
	{
		partner->boughtCargoListed = false;
		if (selected != -1 && mode != DEALER_SHIPS)
		{
			const unsigned int good = get_chosen_good();
			if (number == 0 && good == partner->lastBought)
			{
				deselect();
				messageText->handle_message(TEXT_SET_IDS, 0, 0);
			}
		}
	}
}

// The dealer's controls: the title, the five rows (beside the inventory's;
// the good deals at the commodity dealer), the three information panes and
// the information text, the scroll bar, the close button, the welcome text
// (the base's name and the dealer's kind) and help, the buy / sell texts,
// arrows and button, the transfer row, the count's prompt, slider, texts and
// edit, the message; at the ship dealer the continue button and, for a
// player with a ship, the back button, the package's price and why it cannot
// be bought.
void NN_Dealer::create_controls()
{
	char name[256];
	wchar_t help[64];
	float price = 0.025f;
	const float originX = 0.836f;
	const float transferX = 0.435f;
	const float transferY = -0.04f;
	if (mode == DEALER_COMMODITIES)
		price = 0.0f;

	create_text("PlayerTitle", "PageHeader", Vector(originX + 0.219f, -0.039f, 0.0f), nullptr, 0.394f, 0.03f, 1.65f,
		0x2143, 1, 0, false);
	for (int i = 0; i < ROWS; i++)
	{
		const int row = i + 1;
		const float y = i * -0.068f;
		sprintf(name, "ItemButton%d", row);
		create_button(name, "ui_item_select", Vector(originX + 0.067f, y - 0.131f, 0.0f), Vector(0.035f, 0.0335f, 0.0f),
			false, false, 0, 0, 0);
		sprintf(name, "ItemView0%d", row);
		create_button(name, "ui_item_select", Vector(originX + 0.248f, y - 0.131f, 0.0f), Vector(0.138f, 0.034f, 0.0f),
			false, false, 0, 0, 0);
		sprintf(name, "ItemMesh%d", row);
		create_static(name, "equipment\\models\\weapons\\li_rad_launcher.cmp", Vector(originX + 0.067f, y - 0.131f, 0.0f),
			nullptr, Vector(0.036f, 0.041f, 0.0f), false, false, false, true, true, true, true, 0x50, 0, false,
			Vector(0.0f, 0.0f, 0.0f));
		sprintf(name, "ItemName0%d", row);
		create_text(name, "ItemName", Vector(originX + 0.256f, y - 0.118f, 0.0f), nullptr, 0.27f, 0.04f, 1.5f, 0, 0, 0,
			false);
		sprintf(name, "ItemQuantity0%d", row);
		create_text(name, "ItemName", Vector(originX + 0.174f, y - 0.148f, 0.0f), nullptr, 0.1f, 0.04f, 1.5f, 0, 0, 0xBCF,
			false);
		sprintf(name, "ItemPrice0%d", row);
		create_text(name, "ItemName", Vector(price + (originX + 0.293f), y - 0.152f, 0.0f), nullptr, 0.12f, 0.04f, 1.5f,
			0xBD4, 2, 0xBD4, false);
		if (mode == DEALER_COMMODITIES)
		{
			sprintf(name, "ItemGoodDeal0%d", row);
			create_static(name, "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
				Vector(originX + 0.365f, y - 0.148f, 0.0001f), nullptr, Vector(0.012f, 0.012f, 0.0f), false, false, false,
				true, false, false, true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));
		}
	}

	create_rich_text("InfoCard_Info", 1.09f, 0.255f, Vector(0.09f, -0.537f, 0.0f), true);
	facts = create_rich_text("InfoCard_Facts", 0.5f, 0.265f, Vector(0.09f, -0.537f, 0.0f), true);
	facts->hide();
	stats = create_rich_text("InfoCard_Stats", 0.29f, 0.265f, Vector(0.69f, -0.537f, 0.0f), true);
	stats->hide();
	values = create_rich_text("InfoCard_Values", 0.17f, 0.265f, Vector(0.99f, -0.537f, 0.0f), true);
	values->hide();
	create_scroll("Inventory_Scroll", Vector(originX + 0.3989f, -0.099f, 0.0f), 0.019f, 0.335f, 0, ROWS, ROWS, false);
	closeButton = create_button_control("Inventory_Close", "Interface\\NeuroNet\\Inventory\\x.3db", nullptr,
		"ui_select_item", nullptr, Vector(1.251f, -0.04f, 0.0f), nullptr, Vector(0.02f, 0.02f, 0.0f), false, true, false,
		false, IDS_CLOSE, 0, 0);

	TextControl* welcome = create_text("WelcomeText", "SubHeader", Vector(0.645f, -0.05f, 0.0f), nullptr, 0.37f, 0.06f,
		1.8f, 0, 1, 0, false);
	welcomeText = welcome;
	welcome->block->set_wrap(true);
	float lineY = -0.143f;
	float helpY = -0.2f;
	if (mode == DEALER_SHIPS)
	{
		helpY = -0.131f;
		lineY = -0.072f;
	}
	welcomeLine = create_static("WelcomeLine", "Interface\\NeuroNet\\Inventory\\partitionline.3db",
		Vector(0.643f, lineY, 0.0f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0,
		0, false, Vector(0.0f, 0.0f, 0.0f));

	// The dealer's kind and its help.
	int helpIds = 0;
	help[0] = 0;
	switch (mode)
	{
	case DEALER_COMMODITIES:
		if (LoadResourceString(resourceModule, 0x48B, help, 64) == 0)
			help[0] = 0;
		helpIds = 0x478;
		break;
	case DEALER_SHIPS:
		if (LoadResourceString(resourceModule, 0x486, help, 64) == 0)
			help[0] = 0;
		helpIds = Player_GetShipArch() != 0 ? 0x489 : 0x499;
		break;
	case DEALER_EQUIPMENT:
		if (LoadResourceString(resourceModule, 0x48C, help, 64) == 0)
			help[0] = 0;
		helpIds = 0x47D;
		break;
	}
	TextControl* helpText = create_text("WelcomeHelp", "Normal", Vector(0.657f, helpY, 0.0f), nullptr, 0.35f, 0.06f,
		1.4f, helpIds, 0, 0, false);
	welcomeHelp = helpText;
	helpText->block->set_wrap(true);
	const unsigned int baseName = locationController.get_base_name();
	if (baseName != 0)
	{
		if (mode != DEALER_SHIPS)
		{
			// "<BASE> <KIND>" (string 0x477), upper case.
			wchar_t base[64];
			wchar_t pattern[64];
			wchar_t text[256];
			if (LoadResourceString(resourceModule, baseName, base, 64) == 0)
				base[0] = 0;
			LoadResourceString(resourceModule, 0x477, pattern, 63);
			swprintf(text, std::size(text), pattern, base, help);
			CharUpperW(text);
			welcomeText->handle_message(TEXT_SET_TEXT, AsArg(text), 0);
		}
		else
			welcomeText->handle_message(TEXT_SET_TEXT, AsArg(help), 0);
	}

	buyText = create_text("BuyText", "ButtonText", Vector(0.683f, -0.081f, 0.0f), nullptr, 0.164f, 0.06f, 2.0f, 0xBC8, 1,
		0, false);
	buyArrow = create_static("BuyArrow", "Interface\\NeuroNet\\Inventory\\INV_buyarrow.3db", Vector(0.563f, -0.074f, 0.0f),
		nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
		Vector(0.0f, 0.0f, 0.0f));
	sellText = create_text("SellText", "ButtonText", Vector(0.601f, -0.081f, 0.0f), nullptr, 0.164f, 0.06f, 2.0f, 0xBC9,
		1, 0, false);
	sellArrow = create_static("SellArrow", "Interface\\NeuroNet\\Inventory\\INV_sellarrow.3db",
		Vector(0.726f, -0.073f, 0.0f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0,
		0, false, Vector(0.0f, 0.0f, 0.0f));
	tradeButton = create_button("BuySellTradeButton", "ui_item_select", Vector(0.645f, -0.073f, 0.0f),
		Vector(0.134f, 0.026f, 0.0f), false, false, 0xBC8, 0, 0);

	// The transfer row: the chosen good or item.
	transfer[0] = create_wire_static("TransferItemButton", Vector(transferX + 0.067f, transferY - 0.131f, 0.0f),
		Vector(0.035f, 0.0335f, 0.0f), false, false, 0, 0);
	transfer[1] = create_wire_static("TransferItemView", Vector(0.683f, transferY - 0.131f, 0.0f),
		Vector(0.138f, 0.034f, 0.0f), false, false, 0, 0);
	transfer[2] = create_static("TransferItemMesh", "equipment\\models\\weapons\\li_rad_launcher.cmp",
		Vector(transferX + 0.067f, transferY - 0.131f, 0.0f), nullptr, Vector(0.036f, 0.041f, 0.0f), false, false, false,
		true, true, true, true, 0x50, 0, false, Vector(0.0f, 0.0f, 0.0f));
	transfer[3] = create_text("TransferItemName", "ItemName", Vector(transferX + 0.256f, transferY - 0.118f, 0.0f),
		nullptr, 0.27f, 0.04f, 1.5f, 0, 0, 0, false);
	transferQuantity = create_text("TransferItemQuantity", "ItemName",
		Vector(transferX + 0.174f, transferY - 0.148f, 0.0f), nullptr, 0.1f, 0.04f, 1.5f, 0, 0, 0xBCF, false);
	transfer[4] = create_cargobar("TransferItemDamage", "", Vector(transferX + 0.067f, transferY - 0.158f, 0.001f),
		nullptr, Vector(0.03f, 0.003f, 0.0f), true, 0x43C, colorGreen, colorGreen);
	transfer[4]->handle_message(WIN_SET_RENDER_FLAGS, 0x10000, 0);
	transfer[5] = create_text("TransferItemPrice", "ItemName",
		Vector(price + (transferX + 0.293f), transferY - 0.152f, 0.0f), nullptr, 0.12f, 0.04f, 1.5f, 0xBD4, 2, 0xBD4,
		false);
	transfer[6] = create_static("TransferItemGoodDeal", "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
		Vector(transferX + 0.365f, transferY - 0.148f, 0.001f), nullptr, Vector(0.012f, 0.012f, 0.0f), false, false, false,
		true, false, false, true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));
	transfer[6]->pickOrder = 100;

	// The count (higher up at the ship dealer).
	float promptY = -0.26f;
	float totalY = -0.461f;
	float textY = -0.359f;
	float sliderY = -0.28f;
	float priceY = -0.41f;
	if (mode == DEALER_SHIPS)
	{
		totalY = -0.424f;
		promptY = -0.247f;
		textY = -0.337f;
		sliderY = -0.263f;
		priceY = -0.382f;
	}
	quantityPrompt = create_text("QuantityPrompt", "Normal", Vector(0.648f, promptY, 0.0f), nullptr, 0.384f, 0.06f,
		1.8f, 0x479, 1, 0, false);
	UIScroll* slider = create_scroll("QuantitySlider", Vector(0.494f, sliderY, 0.0f), 0.314f, 0.019f, 0, ROWS, 1, true);
	quantitySlider = slider;
	slider->discrete = true;
	slider->page = 1.0f;
	quantityText = create_text("QuantityText", "Normal", Vector(0.706f, textY, 0.0f), nullptr, 0.384f, 0.06f, 1.6f,
		0x47A, 0, 0, false);
	quantityPrice = create_text("QuantityPrice", "Normal", Vector(0.706f, priceY, 0.0f), nullptr, 0.384f, 0.06f, 1.6f,
		0x47B, 0, 0, false);
	quantityTotal = create_text("QuantityTotal", "Normal", Vector(0.706f, totalY, 0.0f), nullptr, 0.384f, 0.06f, 1.6f,
		0x47C, 0, 0, false);
	transferPrice = create_text("TransferPriceText", "Normal", Vector(0.864f, priceY, 0.0f), nullptr, 0.384f, 0.06f,
		1.6f, 0, 0, 0, false);
	quantityTotalText = create_text("QuantityTotalText", "Normal", Vector(0.864f, totalY, 0.0f), nullptr, 0.384f, 0.06f,
		1.6f, 0, 0, 0, false);
	TextControl* error = create_text("ErrorHelp", "Normal", Vector(0.645f, -0.072f, 0.0f), nullptr, 0.352f, 0.06f, 1.4f,
		0, 0, 0, false);
	messageText = error;
	error->block->set_wrap(true);
	RGBA white(0xFF, 0xFF, 0xFF, 0xFF);
	messageText->handle_message(WIN_SET_COLOR, AsArg(&white), 1);
	plusMinus = create_text("PlusMinus", "Normal", Vector(0.677f, totalY, 0.0f), nullptr, 0.05f, 0.06f, 1.8f, 0x481, 0,
		0, false);
	quantityEdit = create_edit("QuantityEdit", "Normal", Vector(0.864f, textY, 0.0f), nullptr, 0.384f, 0.06f, 1.6f, 0, 0,
		0);
	quantityEdit->handle_message(EDIT_SET_ACTIVE, 1, 8);
	quantityEdit->handle_message(EDIT_SET_DIGITS, 1, 0);

	continueButton = nullptr;
	continueText = nullptr;
	shipBuyProblem = nullptr;
	backButton = nullptr;
	if (mode == DEALER_SHIPS)
	{
		tradeInPending = true;
		continueButton = create_button("ContinueButton", "ui_item_select", Vector(0.645f, -0.473f, 0.0f),
			Vector(0.134f, 0.026f, 0.0f), false, false, 0x32C, 0, 0);
		continueText = create_text("ContinueText", "ButtonText", Vector(0.643f, -0.4816f, 0.0f), nullptr, 0.265f, 0.06f,
			1.8f, 0x48E, 1, 0, false);
		if (Player_GetShipArch() != 0)
		{
			backButton = create_button_control("BackToShipDealer", "Interface\\neuronet\\inventory\\INV_goback.3db",
				nullptr, "ui_select_item", nullptr, Vector(1.21f, -0.04f, 0.0f), nullptr, Vector(0.02f, 0.02f, 0.0f),
				false, true, false, false, 0x39F, 0, 0);
			shipPrice = create_text("ShipDealerShipPrice", "SubHeader", Vector(1.051f, -0.072f, 0.0f), nullptr, 0.403f,
				0.03f, 1.4f, 0x3C9, 1, 0, false);
			TextControl* problem = create_text("ShipBuyProblem", "SubHeader", Vector(0.474f, -0.431f, 0.0f), nullptr,
				0.36f, 0.06f, 1.6f, 0, 0, 0, true);
			shipBuyProblem = problem;
			problem->block->set_wrap(true);
			shipBuyProblem->handle_message(WIN_SET_COLOR, AsArg(&white), 1);
		}
	}
}

void NN_Dealer::reset_trade_in()
{
	tradeInPending = false;
	if (partner == nullptr)
		return;

	continueText->handle_message(TEXT_SET_IDS, 0x461, 0);
	continueButton->handle_message(WIN_SET_TOOLTIP, 0x330, 0);
	buyText->handle_message(TEXT_SET_IDS, 0x48A, 0);
	sellText->handle_message(TEXT_SET_IDS, 0x48A, 0);
	tradeInValue = Inventory_GetShipValue(partner->items.archID, true);
	partner->items.archID = items.archID;
	partner->items.set_ship(&items.equipment, true);
	partner->items.view->list_hardpoints();
	partner->transfer_equipment();
}

void NN_Dealer::update_free_hardpoint()
{
	partner->freeHardpoint.clear();
	const unsigned int good = get_chosen_good();
	if (good != 0 && (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT))
	{
		const char* hardpoint = partner->items.view->find_free_hardpoint(good, false);
		if (hardpoint != nullptr)
			partner->freeHardpoint = CacheString(hardpoint);
	}
}

void NN_Dealer::choose_row(int row)
{
	select_row(row);
	quantity = 1;
	quantitySlider->handle_message(SCROLL_SET_POS, 1, 0);
	swprintf(buffer, std::size(buffer), L"%d", quantity);
	quantityEdit->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
	const bool bought = mode == DEALER_SHIPS || mode == DEALER_EQUIPMENT;
	EquipDesc* item = get_selected_item();
	items.show(item, bought, item != nullptr ? NN_Inventory_GetCategory(item->get_arch_id()) : INVENTORY_NOT_TRADED);
	if (partner != nullptr && mode == DEALER_COMMODITIES && partner->tab != INVENTORY_COMMODITIES)
		partner->select_category(INVENTORY_COMMODITIES, false);
	if (partner != nullptr)
	{
		update_free_hardpoint();
		partner->deselect();
	}
}

int NN_Dealer::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_MOUSE_ENTER:
	case WIN_MOUSE_LEAVE:
		return NN_Inventory::handle_message(message, arg1, arg2);

	case INVENTORY_HARDPOINT_CHOSEN:
		select_hardpoint(items.view->find_hardpoint(static_cast<INSTANCE_INDEX>(arg1)));
		return 0;

	case INVENTORY_HARDPOINT_DROPPED:
	{
		// The partner's chosen item installed on the hardpoint, else this
		// side's chosen item mounted there.
		const CacheString hardpoint(reinterpret_cast<const char*>(arg1));
		if (partner != nullptr && partner->get_selected_item() != nullptr)
		{
			EquipDesc* item = partner->get_selected_item();
			if (!ItemFitsHardpoint(items.view, hardpoint, item))
				return 0;
			if (items.install(item, hardpoint, 0, true))
				partner->items.remove(item, 0);
			deselect();
			partner->deselect();
			return 0;
		}
		EquipDesc* item = get_selected_item();
		if (item == nullptr || !ItemFitsHardpoint(items.view, hardpoint, item))
			return 0;
		items.mount(item, hardpoint);
		deselect();
		if (partner != nullptr)
			partner->deselect();
		return 0;
	}

	case SCROLL_CHANGED:
		if (arg1 == AsArg(scrollBar))
		{
			first = static_cast<unsigned int>(arg2);
			return 0;
		}
		if (arg1 != AsArg(quantitySlider))
			return 0;
		quantity = static_cast<int>(arg2);
		if (quantity < 0)
			quantity = 0;
		swprintf(buffer, std::size(buffer), L"%d", quantity);
		quantityEdit->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
		return 0;

	case EDIT_CHANGED:
	{
		// The count typed: kept within 1 and the chosen row's count.
		const wchar_t* text = reinterpret_cast<const wchar_t*>(arg1);
		if (text == nullptr)
		{
			quantitySlider->handle_message(SCROLL_SET_POS, 1, 0);
			return 0;
		}
		int number = 1;
		swscanf(text, L"%d", &number);
		if (number >= 1 && number <= chosenCount)
			quantity = number;
		else if (number < 1)
			quantity = 1;
		else
			quantity = chosenCount;
		swprintf(buffer, std::size(buffer), L"%d", quantity);
		if (_wcsicmp(text, buffer) != 0)
			quantityEdit->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
		quantitySlider->handle_message(SCROLL_SET_POS, quantity, 0);
		return 0;
	}

	case STATIC_CLICKED:
	case WIN_CLICKED:
	{
		WinControl* control = reinterpret_cast<WinControl*>(arg1);
		if (control == closeButton)
		{
			NeuroNet_CloseWindow();
			return 1;
		}
		if (control == backButton)
		{
			NeuroNet_CloseWindow();
			NavBar_SelectEntry(HOTSPOT_START_SHIP_DEALER);
			return 1;
		}
		if (control == continueButton && partner != nullptr)
		{
			// Without a ship the window only closes.
			if (Player_GetShipArch() == 0)
			{
				NeuroNet_CloseWindow();
				return 1;
			}
			if (!tradeInPending)
				buy_ship();
			return 1;
		}
		if (control == tradeButton)
		{
			if (mode == DEALER_SHIPS)
			{
				// The ship dealer moves items between the two ships.
				if (selected != -1)
					partner->take_dealer_item();
				else
				{
					EquipDesc* item = partner->get_selected_item();
					if (item != nullptr && partner->dealer != nullptr && partner->dealer->quantity != 0)
					{
						NN_Dealer* side = partner->dealer;
						const int number = side->quantity;
						item->set_equipped(false);
						if (side->items.add(item, number, true))
							partner->items.remove(item, number);
						partner->deselect();
						partner->selectedItem = nullptr;
						side->selectedItem = nullptr;
					}
				}
			}
			else if (selected != -1)
			{
				partner->buy(quantity);
				partner->freeHardpoint.clear();
			}
			else
				partner->sell(quantity);
			quantity = 1;
			quantitySlider->handle_message(SCROLL_SET_POS, 1, 0);
			swprintf(buffer, std::size(buffer), L"%d", quantity);
			quantityEdit->handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
			return 1;
		}

		for (int i = 0; i < ROWS; i++)
		{
			if (control == rowButtons[i] || control == rowViews[i] || control == rowDeals[i])
			{
				if (control == rowButtons[i])
					unknown984 = false;
				choose_row(i);
				showShip = false;
				if (partner != nullptr)
					partner->deselect();
			}
		}
		int category = -1;
		if (control == tabs[1])
			category = INVENTORY_INTERNAL;
		else if (control == tabs[0])
			category = INVENTORY_WEAPONS;
		else if (control == tabs[2])
			category = INVENTORY_EQUIPMENT;
		else if (control == tabs[3])
			category = INVENTORY_COMMODITIES;
		else if (control == tabs[4])
			category = INVENTORY_AMMO;
		else if (control == items.info)
		{
			choose_row(-1);
			showShip = true;
		}
		if (category != -1)
		{
			select_category(category, true);
			if (partner != nullptr)
				partner->select_category(tab, true);
		}
		return 0;
	}
	}
	return 0;
}

// The base's goods of the mode in stock: the commodities (all in the
// commodity tab) or the equipment by its inventory category; those the player
// can buy highlighted. The first one listed of the row chosen gives the
// information shown; a changed count of rows fills the list again. At the
// equipment dealer the partner's view shows where the chosen good goes.
void NN_Dealer::list_goods()
{
	LocationMarket* market = locationController.get_market(locationController.base);
	// (Only the commodity and equipment dealers list goods; the shipped code
	// leaves the category unset for the others.)
	int category = GoodInfo::COMMODITY;
	if (mode == DEALER_COMMODITIES)
		tab = INVENTORY_COMMODITIES;
	else if (mode == DEALER_EQUIPMENT)
		category = GoodInfo::EQUIPMENT;

	unsigned int rows = 0;
	const LocationMarketGood* chosen = nullptr;
	std::list<const LocationMarketGood*> goods;
	market->find_goods(goods, category);
	if (mode == DEALER_EQUIPMENT)
		sort_equipment(goods);
	else
		sort_commodities(goods);
	for (const LocationMarketGood* good : goods)
	{
		if (good->count <= 0)
			continue;
		int kind = INVENTORY_COMMODITIES;
		const unsigned int archID = Good2Arch(good->info.goodID);
		if (mode == DEALER_EQUIPMENT)
			kind = NN_Inventory_GetCategory(archID);
		else if (locationController.base != 0)
		{
			LocationMarket* here = locationController.get_market(locationController.base);
			if (here != nullptr && here->get_price(Arch2Good(archID)) == 0.0f)
				kind = INVENTORY_NOT_TRADED;
		}
		const bool added = add_row(&rows, archID, kind, good->count, get_price_with_ammo(good->info.goodID), 0, false,
			false, false, good->buyable, 0, 0, false);
		if (chosen == nullptr && added)
			chosen = good;
	}
	if (chosen != nullptr)
		show_info(Good2Arch(chosen->info.goodID), 0);
	unknown4E2 = false;
	update_rows(rows);
	if (rows != count)
	{
		if (scrollBar != nullptr)
			scrollBar->handle_message(SCROLL_SET_RANGE, 0, rows - 1);
		if (first != 0 && first + ROWS > rows)
		{
			first = rows > static_cast<unsigned int>(ROWS) ? rows - ROWS : 0;
			if (scrollBar != nullptr)
				scrollBar->handle_message(SCROLL_SET_POS, first, 0);
		}
		count = rows;
		list_goods();
	}
	if (static_cast<unsigned int>(selected) >= rows)
		selected = -1;
	if (mode == DEALER_EQUIPMENT)
	{
		const unsigned int good = get_chosen_good();
		if (good != 0 && partner != nullptr)
			partner->items.view->set_type(good, true);
	}
}

// At the equipment dealer: the base's market prices the good, the player has
// the reputation and (single player) the level it needs, the ship a free
// hardpoint for a weapon or shield and a launcher for ammunition.
bool NN_Dealer::can_buy(unsigned int good)
{
	if (mode != DEALER_EQUIPMENT)
		return true;

	LocationMarket* market = nullptr;
	if (locationController.base > 0)
		market = locationController.get_market(locationController.base);
	if (market == nullptr)
		return false;
	const float requiredLevel = market->get_rep(good);
	const int level = Player_GetRankLevel();
	if (market->get_rank(good) > reputation)
		return false;
	if (level >= 0 && level < 999 && level < requiredLevel && SinglePlayer())
		return false;
	if (partner->tab == INVENTORY_WEAPONS || partner->tab == INVENTORY_EQUIPMENT)
	{
		if (partner->items.view->find_free_hardpoint(good, true) == nullptr)
			return false;
	}
	if (partner->tab == INVENTORY_AMMO)
		return NN_Inventory_HasLauncherFor(partner->items.equipment, Good2Arch(good));
	return true;
}

// (The goods of the list are the market's entries: the sorts mark them.)
void NN_Dealer::sort_commodities(std::list<const LocationMarketGood*>& goods)
{
	const int count = goods.size();
	std::vector<SortedGood> sorted(count);
	std::vector<GoodName> names(count);
	int i = 0;
	for (const LocationMarketGood* good : goods)
	{
		const_cast<LocationMarketGood*>(good)->buyable = can_buy(good->info.goodID);
		sorted[i].good = good;
		sorted[i].index = i;
		Archetype::Equipment* arch = Archetype::GetEquipment(Good2Arch(good->info.goodID));
		if (arch == nullptr)
			names[i].text[0] = 0;
		else
			LoadResourceString(resourceModule, arch->idsName, names[i].text, 64);
		i++;
	}
	std::stable_sort(sorted.begin(), sorted.end(), [&names](const SortedGood& a, const SortedGood& b)
	{
		if (a.good->buyable != b.good->buyable)
			return a.good->buyable;
		return _wcsicmp(names[a.index].text, names[b.index].text) < 0;
	});
	goods.clear();
	for (const SortedGood& entry : sorted)
		goods.push_back(entry.good);
}

namespace
{
	// An equipment good sorted (NN_Dealer::sort_equipment).
	struct SortedEquipment
	{
		const LocationMarketGood* good;
		int type;					// the archetype's class (0: none)
		bool late;					// an auto turret, a gun firing seeking munitions, a torpedo
		float price;				// with the free ammunition
	};
}

void NN_Dealer::sort_equipment(std::list<const LocationMarketGood*>& goods)
{
	std::vector<SortedEquipment> sorted;
	sorted.reserve(goods.size());
	for (const LocationMarketGood* good : goods)
	{
		SortedEquipment entry = { good, 0, false, static_cast<float>(get_price_with_ammo(good->info.goodID)) };
		const_cast<LocationMarketGood*>(good)->buyable = can_buy(good->info.goodID);
		Archetype::Equipment* arch = Archetype::GetEquipment(Good2Arch(good->info.goodID));
		if (arch != nullptr)
		{
			entry.type = arch->get_class_type();
			if (entry.type == Archetype::GUN)
			{
				const Archetype::Gun* gun = static_cast<const Archetype::Gun*>(arch);
				if (gun->autoTurret)
					entry.late = true;
				else if (!gun->projectileArchID.IsEmpty())
				{
					Archetype::Equipment* ammo = Archetype::GetEquipmentByName(gun->projectileArchID);
					if (ammo != nullptr && ammo->get_class_type() == Archetype::MUNITION &&
						static_cast<Archetype::Munition*>(ammo)->seeker != Archetype::Munition::SeekerType::None)
						entry.late = true;
				}
			}
			else if (entry.type == Archetype::MUNITION)
			{
				const HpAttachmentType hp = static_cast<Archetype::Munition*>(arch)->hpType;
				if (hp == HP_TORPEDO || hp == HP_TORPEDO_SPECIAL_2)
					entry.late = true;
			}
		}
		sorted.push_back(entry);
	}
	std::stable_sort(sorted.begin(), sorted.end(), [](const SortedEquipment& a, const SortedEquipment& b)
	{
		if (a.good->buyable != b.good->buyable)
			return a.good->buyable;
		if (a.type != b.type)
			return a.type < b.type;
		if (a.late != b.late)
			return !a.late;
		return a.price < b.price;
	});
	goods.clear();
	for (const SortedEquipment& entry : sorted)
		goods.push_back(entry.good);
}

// The good of the row chosen, counted as list_goods lists them (equipment by
// the tab's category).
unsigned int NN_Dealer::get_chosen_good()
{
	if (selected == -1 || (mode != DEALER_COMMODITIES && mode != DEALER_EQUIPMENT) || locationController.room == 0)
		return 0;

	LocationMarket* market = locationController.get_market(locationController.base);
	std::list<const LocationMarketGood*> goods;
	market->find_goods(goods, mode == DEALER_EQUIPMENT ? GoodInfo::EQUIPMENT : GoodInfo::COMMODITY);
	if (mode == DEALER_EQUIPMENT)
		sort_equipment(goods);
	else
		sort_commodities(goods);
	int row = 0;
	for (const LocationMarketGood* good : goods)
	{
		if (good->count <= 0)
			continue;
		const unsigned int archID = Good2Arch(good->info.goodID);
		if (mode == DEALER_EQUIPMENT && tab != NN_Inventory_GetCategory(archID))
			continue;
		// (Not listed: a commodity the base does not trade.)
		if (mode == DEALER_COMMODITIES && locationController.base != 0 && market->get_price(Arch2Good(archID)) == 0.0f)
			continue;
		if (row == selected)
			return good->info.goodID;
		row++;
	}
	return 0;
}

// The count the money buys (with the free ammunition's price), one when a
// free hardpoint was found for it, else as many as the hold takes and the
// base has: one weapon, shield or internal item (nanobots and batteries up
// to the ship's limits), ammunition up to the player's limit.
int NN_Dealer::get_buy_count(unsigned int good, int* reason)
{
	*reason = BUY_OK;
	if (Player_GetShipArch() == 0)
	{
		*reason = BUY_NO_SHIP;
		return 0;
	}
	if (good == 0)
		return 0;

	LocationMarket* market = locationController.get_market(locationController.base);
	LocationMarketGood* stock = market->find_good(good);
	if (stock == nullptr || stock->count <= 0)
		return 0;
	// A good priced 0: as many as the base has.
	const unsigned int price = static_cast<unsigned int>(get_price_with_ammo(stock->info.goodID));
	int number = price != 0 ? static_cast<unsigned int>(Player_GetCash()) / price : stock->count;
	if (number <= 0)
	{
		*reason = BUY_NO_MONEY;
		return 0;
	}
	if (partner != nullptr)
	{
		if (*partner->freeHardpoint.value == 0)
			update_free_hardpoint();
		if (*partner->freeHardpoint.value != 0)
		{
			// One, mounted there.
			const int limit = stock->count > 1 ? 1 : stock->count;
			return number < limit ? number : limit;
		}
	}

	const unsigned int archID = Good2Arch(stock->info.goodID);
	const float volume = archID != 0 ? GetArchVolume(archID) : 0.0f;
	float fit;
	if (volume != 0.0f)
		fit = (Player_GetCargoCapacity() - Player_GetCargoSpaceOccupied()) / volume;
	else
		fit = static_cast<float>(stock->count);
	const int room = static_cast<int>(fit);
	if (number >= room)
		number = room;
	if (number >= stock->count)
		number = stock->count;
	if (number < 0)
		number = 0;

	const bool limited = archID == nanobotsID || archID == batteriesID;
	if (partner->tab == INVENTORY_WEAPONS || partner->tab == INVENTORY_EQUIPMENT || partner->tab == INVENTORY_INTERNAL)
	{
		if (partner->tab != INVENTORY_INTERNAL || !limited)
		{
			if (number > 1)
				number = 1;
		}
		else
		{
			Archetype::Ship* ship = Archetype::GetShip(Player_GetShipArch());
			if (ship != nullptr)
			{
				if (archID == nanobotsID)
				{
					number = LimitToShip(number, ship->nanobotLimit, partner->items.equipment, nanobotsID);
					if (number <= 0)
					{
						*reason = BUY_NANOBOT_LIMIT;
						number = 0;
					}
				}
				else
				{
					number = LimitToShip(number, ship->shieldBatteryLimit, partner->items.equipment, batteriesID);
					if (number <= 0)
					{
						*reason = BUY_BATTERY_LIMIT;
						number = 0;
					}
				}
			}
		}
	}
	if (partner->tab == INVENTORY_AMMO && *reason == BUY_OK)
	{
		int ammo = MAX_PLAYER_AMMO;
		const EquipDesc* held = partner->items.equipment.find_matching_cargo(archID, 0, 1.0f);
		if (held != nullptr)
			ammo -= held->count;
		if (number > ammo)
			number = ammo;
		if (number <= 0)
		{
			*reason = BUY_AMMO_LIMIT;
			return 0;
		}
	}
	if (*reason == BUY_OK && room <= 0)
	{
		*reason = BUY_NO_ROOM;
		return 0;
	}
	return number;
}

// The package bought: its price less the player's ship (the trade-in) and
// the items left on the dealer's side, plus those taken over. The player's
// collision groups repaired, the cash, the equipment, the new ship and a full
// hull asked for; the weapon groups emptied.
void NN_Dealer::buy_ship()
{
	const int mine = Inventory_GetItemsValue(items.equipment, static_cast<int>(reinterpret_cast<intptr_t>(&items)),
		&partner->openingEquipment);
	const int theirs = Inventory_GetItemsValue(partner->items.equipment,
		static_cast<int>(reinterpret_cast<intptr_t>(&partner->items)), &partner->openingEquipment);
	const int cost = hullPrice - tradeInValue - mine + theirs;
	if (Player_GetCash() < cost)
	{
		Messaging_Say(VoiceLine("not_enough_money"), false);
		return;
	}

	const unsigned int base = locationController.base;
	LocationMarket* market = locationController.get_market(base);
	market->buy(base, package, 1);
	const EquipDescList equipment = partner->items.equipment;
	const unsigned int ship = items.archID;
	CollisionGroupList groups = *Player_GetCollisionGroups();
	for (CollisionGroupDesc& group : groups)
		group.health = 1.0f;
	Player_ReqCollisionGroups(groups);
	items.reset();
	partner->items.reset();
	Player_ReqSetCash(Player_GetCash() - cost);
	Player_ReqEquipment(equipment);
	Player_ReqShipArch(ship);
	Player_ReqHullStatus(1.0f);
	NavBar_SetRepairDisabled(true);
	weaponGroups.clear();
	KeyMap_SendEvent(USER_INVENTORY_CLOSE, false);
	Messaging_Say(VoiceLine("ship_purchase_complete"), false);
}

// At the ship dealer: the package's ship with its equipment, the hull's price
// here.
void NN_Dealer::show_package(unsigned int good)
{
	if (mode != DEALER_SHIPS)
		return;

	items.archID = 0;
	tab = partner->tab;
	const GoodInfo* info = GoodList::find_by_id(good);
	if (info == nullptr)
		return;
	package = info->goodID;
	const GoodInfo* hull = GoodList::find_by_id(info->hullGoodID);
	items.archID = hull->shipGoodID;
	items.set_ship(&info->loadout, false);
	LocationMarket* market = locationController.get_market(locationController.base);
	if (market != nullptr)
		hullPrice = static_cast<int>(market->get_price(hull->goodID));
}

// ---- The equipment's statistics ---------------------------------------------

// A line of the statistics: the label's string (labels) and the value (or an
// empty line).
static void AppendStat(RenderDisplayList& list, bool labels, unsigned int label, const wchar_t* value)
{
	wchar_t* line = NeuroNet_Text();
	line[0] = 0;
	if (labels)
		LoadResourceString(resourceModule, label, line, 255);
	wcscat(line, value != nullptr ? value : L"\n");
	RichText_Read(line, wcslen(line), list, false);
}

// A whole number as a value line.
static const wchar_t* IntValue(wchar_t* text, int value)
{
	swprintf(text, 256, L"%d\n", value);
	return text;
}

// A number with two decimals as a value line.
static const wchar_t* FloatValue(wchar_t* text, float value)
{
	swprintf(text, 256, L"%0.2f\n", value);
	return text;
}

// A whole number with its unit's string (0x6DF metres, 0x6E0 metres a
// second) as a value line.
static const wchar_t* UnitValue(wchar_t* text, int value, unsigned int unit)
{
	swprintf(text, 256, L"%d", value);
	LoadResourceString(resourceModule, unit, NeuroNet_Buffer(), 255);
	wcscat(text, NeuroNet_Buffer());
	wcscat(text, L"\n");
	return text;
}

// The class line of a gun or shield (by its best special hardpoint type).
static void AppendClass(RenderDisplayList& list, HpAttachmentType type, bool labels, bool values, wchar_t* text)
{
	const unsigned int label = GetHardpointClassName(type);
	if (label != 0)
		AppendStat(list, labels, label, values ? IntValue(text, GetHardpointClass(type)) : nullptr);
}

// The lines by the class: a mine dropper's mine (hull and shield damage,
// speed); a gun's class and its munition (hull and shield damage, range -
// a missile's seeker range -, speed with the motor, refire rate, turn rate
// of a seeker or else power usage); a munition's or mine's explosion
// (damage, radius); the repair kits' and batteries' hit points; a thruster's
// power and force; a shield's class, capacity, regeneration and rebuild
// power; a countermeasure's (or its dropper's) range and diversion; the
// others an empty line.
static void AppendEquipmentStats(RenderDisplayList& list, unsigned int archID, bool labels, bool values)
{
	wchar_t text[256];
	Archetype::Equipment* arch = Archetype::GetEquipment(archID);
	if (arch == nullptr)
		return;

	NeuroNet_Text()[0] = 0;
	switch (arch->get_class_type())
	{
	case Archetype::MINE_DROPPER:
	{
		const Archetype::MineDropper* dropper = static_cast<const Archetype::MineDropper*>(arch);
		if (dropper->projectileArchID.IsEmpty())
			return;
		Archetype::Mine* mine = static_cast<Archetype::Mine*>(Archetype::GetEquipmentByName(dropper->projectileArchID));
		if (mine == nullptr || mine->get_class_type() != Archetype::MINE)
			return;
		float hull = 0.0f;
		float energy = 0.0f;
		if (!mine->explosionArch.IsEmpty())
		{
			Archetype::Explosion* explosion = Archetype::GetExplosion(mine->explosionArch);
			if (explosion != nullptr)
			{
				hull = explosion->hullDamage;
				energy = explosion->energyDamage;
			}
		}
		AppendStat(list, labels, 0x6CF, values ? IntValue(text, static_cast<int>(hull)) : nullptr);
		AppendStat(list, labels, 0x6D0, values ?
			IntValue(text, static_cast<int>(hull * ShieldEquipConsts::HULL_DAMAGE_FACTOR + energy)) : nullptr);
		AppendStat(list, labels, 0x3B1, values ? UnitValue(text, static_cast<int>(mine->topSpeed), 0x6E0) : nullptr);
		return;
	}

	case Archetype::GUN:
	{
		const Archetype::Gun* gun = static_cast<const Archetype::Gun*>(arch);
		AppendClass(list, GetBestHardpointType(arch), labels, values, text);
		if (gun->projectileArchID.IsEmpty())
			return;
		Archetype::Munition* munition =
			static_cast<Archetype::Munition*>(Archetype::GetEquipmentByName(gun->projectileArchID));
		if (munition == nullptr || munition->get_class_type() != Archetype::MUNITION)
			return;
		float hull = 0.0f;
		float energy = 0.0f;
		if (!munition->explosionArch.IsEmpty())
		{
			Archetype::Explosion* explosion = Archetype::GetExplosion(munition->explosionArch);
			if (explosion != nullptr)
			{
				hull = explosion->hullDamage;
				energy = explosion->energyDamage;
			}
		}
		const float damage = hull + munition->hullDamage;
		AppendStat(list, labels, 0x6CF, values ? IntValue(text, static_cast<int>(damage)) : nullptr);
		AppendStat(list, labels, 0x6D0, values ? IntValue(text,
			static_cast<int>((energy + munition->energyDamage) + damage * ShieldEquipConsts::HULL_DAMAGE_FACTOR)) : nullptr);

		// The range: the munition's life at the muzzle velocity; a missile
		// with a motor its seeker's range, and its speed with the motor's.
		float range = munition->lifeTime * gun->muzzleVelocity;
		float speed = gun->muzzleVelocity;
		if (!munition->motorID.IsEmpty())
		{
			const Archetype::MotorData* motor = Archetype::GetMotor(munition->motorID.get_id());
			if (motor != nullptr && motor->lifetime > 0.0f)
			{
				range = munition->seekerRange;
				speed += (motor->lifetime - motor->delay) * motor->accel;
			}
		}
		AppendStat(list, labels, 0x6D1, values ? UnitValue(text, static_cast<int>(range), 0x6DF) : nullptr);
		AppendStat(list, labels, 0x6D2, values ? UnitValue(text, static_cast<int>(speed), 0x6E0) : nullptr);
		const float rate = gun->refireDelay > 0.0f ? 1.0f / gun->refireDelay : 0.0f;
		AppendStat(list, labels, 0x6D3, values ? FloatValue(text, rate) : nullptr);
		if (munition->seeker != Archetype::Munition::SeekerType::None)
			AppendStat(list, labels, 0x3D1, values ? FloatValue(text, munition->maxAngularVelocity) : nullptr);
		else
			AppendStat(list, labels, 0x6D4, values ? IntValue(text, static_cast<int>(gun->powerUsage)) : nullptr);
		break;
	}

	case Archetype::MUNITION:
	case Archetype::MINE:
	{
		if (arch->explosionArch.IsEmpty())
			return;
		Archetype::Explosion* explosion = Archetype::GetExplosion(arch->explosionArch);
		if (explosion == nullptr)
			return;
		const float hull = explosion->hullDamage;
		AppendStat(list, labels, 0x6CF, values ? IntValue(text, static_cast<int>(hull)) : nullptr);
		AppendStat(list, labels, 0x6D0, values ? IntValue(text,
			static_cast<int>(hull * ShieldEquipConsts::HULL_DAMAGE_FACTOR + explosion->energyDamage)) : nullptr);
		AppendStat(list, labels, 0x6D5, values ? UnitValue(text, static_cast<int>(explosion->radius), 0x6DF) : nullptr);
		break;
	}

	case Archetype::REPAIR_KIT:
		AppendStat(list, labels, 0x6DD, values ? IntValue(text, static_cast<int>(arch->hitPoints)) : nullptr);
		break;

	case Archetype::SHIELD_BATTERY:
		AppendStat(list, labels, 0x6DE, values ? IntValue(text, static_cast<int>(arch->hitPoints)) : nullptr);
		break;

	case Archetype::THRUSTER:
	{
		const Archetype::Thruster* thruster = static_cast<const Archetype::Thruster*>(arch);
		AppendStat(list, labels, 0x3C6, values ? IntValue(text, static_cast<int>(thruster->powerUsage)) : nullptr);
		AppendStat(list, labels, 0x6DC, values ?
			FloatValue(text, (thruster->maxForce + 48000.0f) * (1.0f / 600.0f)) : nullptr);
		break;
	}

	case Archetype::SHIELD_GENERATOR:
	{
		const Archetype::ShieldGenerator* shield = static_cast<const Archetype::ShieldGenerator*>(arch);
		AppendClass(list, arch->get_hp_type(), labels, values, text);
		AppendStat(list, labels, 0x6D8, values ? IntValue(text, static_cast<int>(shield->maxCapacity)) : nullptr);
		AppendStat(list, labels, 0x6D9, values ? IntValue(text, static_cast<int>(shield->regenerationRate)) : nullptr);
		AppendStat(list, labels, 0x6DA, values ? IntValue(text, static_cast<int>(shield->rebuildPowerDraw)) : nullptr);
		break;
	}

	case Archetype::COUNTER_MEASURE:
	case Archetype::COUNTER_MEASURE_DROPPER:
	{
		const Archetype::CounterMeasure* measure = static_cast<const Archetype::CounterMeasure*>(arch);
		if (arch->get_class_type() == Archetype::COUNTER_MEASURE_DROPPER)
		{
			measure = static_cast<const Archetype::CounterMeasure*>(Archetype::GetEquipmentByName(
				static_cast<const Archetype::CounterMeasureDropper*>(arch)->projectileArchID));
			if (measure == nullptr || measure->get_class_type() != Archetype::COUNTER_MEASURE)
				return;
		}
		AppendStat(list, labels, 0x6D6, values ? UnitValue(text, static_cast<int>(measure->range), 0x6DF) : nullptr);
		if (values)
			swprintf(text, std::size(text), L"%d%%\n", measure->diversionPctg);
		AppendStat(list, labels, 0x6D7, values ? text : nullptr);
		break;
	}

	default:
		AppendStat(list, false, 0, nullptr);
		break;
	}
}
