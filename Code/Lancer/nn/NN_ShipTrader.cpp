#include <stdio.h>
#include <wchar.h>

#include <algorithm>
#include <list>

#include <windows.h>

#include <Common/Archetype.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Common/GoodInfo.h>
#include <Common/GoodInfoList.h>
#include <Common/GoodList.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>

#include "cmn/Mouse.h"
#include "cmn/ResourceString.h"
#include "gf/LocationController.h"
#include "gf/LocationMarket.h"
#include "gf/NavBar.h"
#include "Interface/ButtonControl.h"
#include "Interface/Event.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextWin.h"
#include "Interface/ShipViewControl.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "nn/InventoryItems.h"
#include "nn/NN_Inventory.h"
#include "nn/Player.h"

/*
 * nn/NN_ShipTrader.cpp
 *
 * The ship dealer's window of the neural net: the base's ship packages (at
 * most three, each with its ship's icon, name, class and price; the ones the
 * player may not buy greyed and listed last), the player's own ship, and the
 * ship chosen - its model turning in a view, its name and class, its infocard
 * in three parts and the buy button, or why it cannot be bought. Buying
 * closes the window and hands the package to the navigation bar, which shows
 * it in the inventory (NavBar_ShowInventoryItem). The window's type is
 * "NN_ShipTrader" (gf/NavBar opens and closes it).
 */

namespace
{
	// The packages shown at most.
	const int PACKAGE_COUNT = 3;

	// The ship classes' names (string resources; a ship's class 0 - 3).
	const unsigned int SHIP_CLASS_NAMES[4] = { 923, 924, 925, 926 };

	// The string resources of the window.
	const unsigned int IDS_BUY_TIP = 0x325;
	const unsigned int IDS_BUY = 0x39A;
	const unsigned int IDS_TITLE = 0x460;
	const unsigned int IDS_CURRENT_SHIP = 0x62E;
	const unsigned int IDS_WELCOME_HELP = 0x485;
	const unsigned int IDS_WELCOME = 0x477;				// the welcome: "%s %s" with the base's and the dealer's name
	const unsigned int IDS_SHIP_DEALER = 0x48D;			// the dealer's name
	const unsigned int IDS_NOT_ENOUGH_MONEY = 0x49A;
	const unsigned int IDS_LEVEL_NEEDED = 0x61B;		// "%d": the level the package needs
	const unsigned int IDS_RANK_TOO_LOW = 0x61C;		// the base's faction does not like the player enough

	// The view's turn when a ship is chosen.
	const Vector VIEW_YPR(162.581f, -71.6442f, 0.0f);

	// The player's own ship as the chosen package.
	const int CHOSEN_OWN_SHIP = -2;

	// Whether the player may buy a package.
	enum PackageState
	{
		PACKAGE_FOR_SALE = 0,
		PACKAGE_LEVEL_TOO_LOW = 1,		// (single player) the player's level is below the package's
		PACKAGE_RANK_TOO_LOW = 2		// the package's rank is above what the base's faction allows
	};

	// A package of the market: what moves when the packages are sorted (the
	// controls showing them stay in their places).
	struct Package
	{
		unsigned int good = 0;			// the package's good
		const GoodInfo* info = nullptr;
		int price = 0;					// the hull's and its equipment's
		int shipClass = 0;				// the ship's class (SHIP_CLASS_NAMES)
		int state = PACKAGE_FOR_SALE;
		int level = 0;					// the level the package needs
		const char* model = nullptr;	// the ship's icon model
		int name = 0;					// the ship's name (string resource)
		int index = 0;					// its place in the market's list (what is bought)
	};

	class NN_ShipTrader : public WinControl, public Event::Handler
	{
	public:
		// The market's packages (none: false), the player's own ship, the
		// view of the chosen ship and its texts (hidden until one is chosen),
		// the welcome, what the player can spend and the packages sorted.
		bool setup(Win3D* parent, MsgArg param) override;
		// Every frame: the packages again when the player's level changed.
		void update() override;
		// The chosen and the lit package's controls marked, the window drawn,
		// the ship turned while a mouse button is down over it.
		void draw() override;
		// Esc closes the window.
		bool on_key(int key, const WinKey& state) override;
		// A package's button and text lit together; a click on the close
		// button closes the window, on the buy button buys the chosen
		// package, on a package chooses it; a double click on a package the
		// player can buy buys it at once.
		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

		// USER_STACKABLE_CANCEL closes the window.
		bool handle(int event) override;

	private:
		// A package chosen (CHOSEN_OWN_SHIP: the player's ship): marked, the
		// ship in the view with its name, class and infocard; why it cannot
		// be bought, or the buy button.
		void choose(int index);
		// The packages' states for the player's level, sorted by them (the ones
		// for sale first) and shown, greyed when they are not for sale.
		void update_packages();

		// Closed: the navigation bar's entries back, the window destroyed.
		void close()
		{
			NavBar_ResumePendingEntry(false);
			NavBar_RestoreEntries();
			Win3D_Destroy(this);
		}

		// The window destroyed and the package shown in the inventory.
		void buy(int package)
		{
			Win3D_Destroy(this);
			NavBar_ShowInventoryItem(package);
		}

		// The package whose button or text the control is (-1: none).
		int find_package(MsgArg control) const
		{
			for (int i = 0; i < count; i++)
			{
				if (control == reinterpret_cast<MsgArg>(buttons[i])
					|| control == reinterpret_cast<MsgArg>(texts[i]))
					return i;
			}
			return -1;
		}

		ButtonControl* closeButton = nullptr;
		WireButtonControl* buttons[PACKAGE_COUNT] = {};		// the packages' name frames
		WireButtonControl* texts[PACKAGE_COUNT] = {};		// their icon frames
		StaticControl* models[PACKAGE_COUNT] = {};			// the packages' ship icons
		TextControl* names[PACKAGE_COUNT] = {};
		TextControl* priceTexts[PACKAGE_COUNT] = {};
		TextControl* classTexts[PACKAGE_COUNT] = {};
		ShipViewControl* view = nullptr;					// the chosen ship's model
		RichTextWin* facts = nullptr;						// its infocard's three parts
		RichTextWin* stats = nullptr;
		RichTextWin* values = nullptr;
		WireButtonControl* buyButton = nullptr;
		TextControl* viewName = nullptr;					// the chosen ship's name and class
		TextControl* viewClass = nullptr;
		TextControl* buyText = nullptr;
		TextControl* cash = nullptr;						// the player's money
		TextControl* welcome = nullptr;
		StaticControl* welcomeLine = nullptr;
		TextControl* welcomeHelp = nullptr;
		TextControl* errorHelp = nullptr;					// why the chosen package cannot be bought
		int money = 0;										// the money, the ship and its equipment's value
		Package packages[PACKAGE_COUNT];
		int count = 0;										// the packages shown
		int chosen = -1;									// (-1: none)
		int lit = -1;										// the package under the mouse (-1: none)
		WireButtonControl* ownShipButton = nullptr;			// the player's own ship's frames (nullptr: no ship)
		WireButtonControl* ownShipFrame = nullptr;
		StaticControl* ownShipModel = nullptr;
		bool dragStart = true;								// the next drag of the ship starts
		int ownShipClass = 0;
		float rankAllowed = 0.0f;							// the base's faction's feeling for the player
		unsigned int shownLevel = 0;						// the player's level the states are for
	};

	WINFACTORY<NN_ShipTrader> factory("NN_ShipTrader");

	bool NN_ShipTrader::setup(Win3D* parent, MsgArg param)
	{
		char name[256];
		wchar_t buffer[256];
		const Vector zero(0.0f, 0.0f, 0.0f);

		LocationMarket* market = locationController.get_market(locationController.base);
		std::list<const LocationMarketGood*> list;
		count = market->find_goods(list, GoodInfo::SHIP);
		if (count == 0)
			return false;
		lit = -1;
		chosen = -1;
		dragStart = true;
		set_model("Interface\\NeuroNet\\Inventory\\INV_biginforcard.cmp", nullptr);
		size = WinSize(0.66f, 0.64f, 0.0f);
		mouseAreaOffset = Vector(0.64f, -0.27f, 0.0f);
		closeButton = create_button_control("ShipTraderCancelButton", "Interface\\NeuroNet\\Inventory\\X.3db",
			nullptr, "ui_select_item", nullptr, Vector(1.25f, -0.04f, 0.0f), nullptr, Vector(0.02f, 0.02f, 0.0f), false,
			false, false, false, IDS_CANCEL, 0, 0);

		// The packages: the price is the hull's at the market and each part's
		// by its condition and count.
		if (count > PACKAGE_COUNT)
			count = PACKAGE_COUNT;
		std::list<const LocationMarketGood*>::const_iterator it = list.begin();
		for (int i = 0; i < count; i++, ++it)
		{
			Package& package = packages[i];
			int ids = 0;
			int price = 0;
			package.index = i;
			package.good = (*it)->info.goodID;
			package.info = GoodList::find_by_id(package.good);
			package.shipClass = 0;
			const GoodInfo* hull = package.info != nullptr ? GoodList::find_by_id(package.info->hullGoodID) : nullptr;
			if (hull != nullptr)
			{
				const Archetype::Ship* ship = Archetype::GetShip(hull->shipGoodID);
				package.shipClass = ship->shipClass;
				if (package.shipClass < 0 || package.shipClass >= 4)
					package.shipClass = 0;
				ids = ship->idsName;
				price = static_cast<int>(market->get_price(hull->goodID));
				for (const EquipDesc& part : package.info->loadout.equip)
				{
					const unsigned int good = Arch2Good(part.get_arch_id());
					if (!IsNullID(good))
					{
						const int value = static_cast<int>(market->get_price(good) * part.get_status());
						price += value * part.get_count();
					}
				}

				GoodInfoList* goodList = GoodList_get();
				if (goodList != nullptr)
				{
					const GoodInfo* shipGood = goodList->find_by_ship_arch(hull->shipGoodID);
					if (shipGood != nullptr)
					{
						sprintf(name, "ShipTraderShipMesh%d", i);
						models[i] = create_static(name, shipGood->itemIcon, Vector(0.277f, 0.13f - i * 0.068f, -1.288f),
							nullptr, Vector(0.036f, 0.041f, 0.0f), false, false, false, true, true, true, true, 80, 0,
							false, zero);
						models[i]->pickable = false;
						package.model = shipGood->itemIcon;
					}
				}
			}

			const float dy = i * 0.068f;
			sprintf(name, "ShipTraderShipNameIconFrame%d", i);
			texts[i] = create_button(name, "ui_select_item", Vector(0.916f, -0.2f - dy, 0.0f),
				Vector(0.035f, 0.0335f, 0.0f), false, false, 0, 0, 0);
			sprintf(name, "ShipTraderShipNameFrame%d", i);
			buttons[i] = create_button(name, "ui_select_item", Vector(1.098f, -0.2f - dy, 0.0f),
				Vector(0.138f, 0.034f, 0.0f), false, false, 0, 0, 0);
			sprintf(name, "ShipTraderShipName%d", i);
			names[i] = create_text(name, "ItemName", Vector(0.97f, -0.167f - dy, 0.0f), nullptr, 0.264f, 0.03f, 1.6f,
				ids, 0, 0, true);
			package.name = ids;
			sprintf(name, "ShipTraderShipClass%d", i);
			classTexts[i] = create_text(name, "ItemName", Vector(0.97f, -0.195f - dy, 0.0f), nullptr, 0.15f, 0.03f,
				1.6f, SHIP_CLASS_NAMES[package.shipClass], 0, 0, true);
			// (The name's string resource for the price too: the number
			// replaces it.)
			sprintf(name, "ShipTraderShipPrice%d", i);
			priceTexts[i] = create_text(name, "ItemName", Vector(1.078f, -0.195f - dy, 0.0f), nullptr, 0.153f, 0.03f,
				1.6f, ids, 2, 0, true);
			FormatNumber(buffer, price, -1);
			priceTexts[i]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);
			package.price = price;
		}

		// The chosen ship.
		view = create_ship_view("ShipTrader3DShip", zero, Vector(0.005f, 0.078f, -1.288f), zero,
			Vector(0.18f, -0.162f, 0.0f), nullptr, false, false, RGBA(12, 220, 255, 255), RGBA(255, 255, 255, 255));
		viewName = create_text("ShipTraderViewName", "PageHeader", Vector(0.647f, -0.031f, 0.0f), nullptr, 0.367f,
			0.03f, 1.6f, 0, 1, 0, false);
		viewClass = create_text("ShipTraderViewClass", "SubHeader", Vector(0.647f, -0.07f, 0.0f), nullptr, 0.367f,
			0.03f, 1.6f, 0, 1, 0, false);
		buyButton = create_button("ShipTraderBuyButton", "ui_select_item", Vector(0.642f, -0.472f, 0.0f),
			Vector(0.15f, 0.026f, 0.0f), false, false, IDS_BUY_TIP, 0, 0);
		buyText = create_text("ShipTraderBuytext", "ButtonText", Vector(0.64f, -0.465f, 0.0f), nullptr, 0.198f, 0.03f,
			1.6f, IDS_BUY, 1, 0, false);
		facts = create_rich_text("ShipInfoCard_Facts", 0.4f, 0.2f, Vector(-0.42f, -0.164f, -1.0f), true);
		stats = create_rich_text("ShipInfoCard_Stats", 0.24f, 0.2f, Vector(0.01f, -0.164f, -1.0f), true);
		values = create_rich_text("ShipInfoCard_Values", 0.14f, 0.2f, Vector(0.27f, -0.164f, -1.0f), true);
		cash = create_text("PlayerCash", "Normal", Vector(0.23f, -0.137f, 0.0f), nullptr, 0.413f, 0.03f, 1.6f, 0, 1,
			0, false);
		FormatNumber(buffer, Player_GetCash(), IDS_CREDITS_PREFIX);
		cash->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);
		create_text("ShipTraderTitle", "PageHeader", Vector(1.07f, -0.085f, 0.0f), nullptr, 0.422f, 0.03f, 1.6f,
			IDS_TITLE, 1, 0, false);

		// The player's own ship.
		ownShipButton = nullptr;
		ownShipFrame = nullptr;
		const unsigned int arch = Player_GetShipArch();
		if (arch != 0)
		{
			create_text("ShipTraderCurrentShipText", "PageHeader", Vector(0.235f, -0.085f, 0.0f), nullptr, 0.41f,
				0.03f, 1.6f, IDS_CURRENT_SHIP, 1, 0, false);
			const Archetype::Ship* ship = Archetype::GetShip(arch);
			if (ship != nullptr)
			{
				GoodInfoList* goodList = GoodList_get();
				if (goodList != nullptr)
				{
					const GoodInfo* shipGood = goodList->find_by_ship_arch(arch);
					if (shipGood != nullptr)
					{
						ownShipModel = create_static("ShipTraderCurrentShipMesh", shipGood->itemIcon,
							Vector(-0.557f, 0.13f, -1.288f), nullptr, Vector(0.035f, 0.041f, 0.0f), false, false,
							false, true, true, true, true, 80, 0, false, zero);
						ownShipModel->pickable = false;
					}
				}
				ownShipButton = create_button("ShipTraderCurrentShip", "ui_item_select", Vector(0.082f, -0.2f, 0.0f),
					Vector(0.035f, 0.0335f, 0.0f), false, false, 0, 0, 0);
				ownShipFrame = create_button("ShipTraderCurrentShipFrame", "ui_item_select",
					Vector(0.264f, -0.2f, 0.0f), Vector(0.138f, 0.034f, 0.0f), false, false, 0, 0, 0);
				create_text("ShipTraderCurrentShipName", "ItemName", Vector(0.135f, -0.167f, 0.0f), nullptr, 0.26f,
					0.03f, 1.6f, ship->idsName, 0, 0, true);
				ownShipClass = ship->shipClass;
				if (ownShipClass < 0 || ownShipClass >= 4)
					ownShipClass = 0;
				create_text("ShipTraderCurrentShipClass", "ItemName", Vector(0.135f, -0.198f, 0.0f), nullptr, 0.146f,
					0.03f, 1.6f, SHIP_CLASS_NAMES[ownShipClass], 0, 0, true);
				const int value = Inventory_GetShipValue(arch, true);
				TextControl* text = create_text("ShipTraderCurrentShipPrice", "ItemName", Vector(0.258f, -0.198f, 0.0f),
					nullptr, 0.14f, 0.03f, 1.6f, 1, 2, 0, true);
				FormatNumber(buffer, value, -1);
				text->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);
			}
		}
		view->handle_message(WIN_HIDE, 1, 0);
		buyButton->handle_message(WIN_HIDE, 1, 0);
		buyText->handle_message(WIN_HIDE, 1, 0);
		viewName->handle_message(WIN_HIDE, 1, 0);
		viewClass->handle_message(WIN_HIDE, 1, 0);

		// The welcome until a ship is chosen.
		welcome = create_text("WelcomeText", "SubHeader", Vector(0.645f, -0.061f, 0.0f), nullptr, 0.37f, 0.06f, 1.6f,
			0, 1, 0, false);
		welcome->block->set_wrap(true);
		welcomeLine = create_static("WelcomeLine", "Interface\\NeuroNet\\Inventory\\partitionline.3db",
			Vector(0.0f, 0.159f, -1.288f), nullptr, zero, false, false, false, true, false, false, true, 0, 0, false,
			zero);
		welcomeHelp = create_text("WelcomeHelp", "Normal", Vector(0.657f, -0.217f, 0.0f), nullptr, 0.35f, 0.06f, 1.4f,
			IDS_WELCOME_HELP, 0, 0, false);
		welcomeHelp->block->set_wrap(true);
		const unsigned int baseName = locationController.get_base_name();
		if (baseName != 0)
		{
			wchar_t dealer[64];
			wchar_t base[64];
			wchar_t format[64];
			if (!LoadResourceString(resourceModule, IDS_SHIP_DEALER, dealer, 64))
				dealer[0] = 0;
			if (!LoadResourceString(resourceModule, baseName, base, 64))
				base[0] = 0;
			LoadResourceString(resourceModule, IDS_WELCOME, format, 63);
			swprintf(buffer, 256, format, base, dealer);
			CharUpperW(buffer);
			welcome->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);
		}
		errorHelp = create_text("ErrorHelp", "Normal", Vector(0.657f, -0.438f, 0.0f), nullptr, 0.37f, 0.06f, 1.4f,
			IDS_NOT_ENOUGH_MONEY, 0, 0, false);
		errorHelp->handle_message(WIN_HIDE, 1, 0);
		errorHelp->block->set_wrap(true);
		const RGBA white(255, 255, 255, 255);
		errorHelp->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&white), 1);

		// What the player can spend: the money, the equipment and the ship.
		money = Player_GetCash();
		money += Inventory_GetItemsValue(*Player_GetEquipment(), 0, nullptr);
		money += Inventory_GetShipValue(Player_GetShipArch(), true);
		zOrder = 100;
		set_offset(Vector(-0.64f, 0.33f, -1.288f));
		move_to(transform.translation);
		rankAllowed = NN_Inventory_GetBaseFeeling();
		if (SinglePlayer())
			Player_ReqRankLevel();
		update_packages();
		add_cancel(0);
		return WinControl::setup(parent, param);
	}

	int NN_ShipTrader::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
	{
		switch (message)
		{
		case WIN_MOUSE_ENTER:
		case WIN_MOUSE_LEAVE:
		{
			// The other control of the pair lights up (or goes out) too.
			if (arg1 == reinterpret_cast<MsgArg>(ownShipButton))
			{
				ownShipFrame->handle_message(message, 0, 0);
				return 0;
			}
			if (arg1 == reinterpret_cast<MsgArg>(ownShipFrame))
			{
				ownShipButton->handle_message(message, 0, 0);
				return 0;
			}
			const int i = find_package(arg1);
			if (i >= 0)
			{
				if (arg1 != reinterpret_cast<MsgArg>(buttons[i]))
					buttons[i]->handle_message(message, 0, 0);
				if (arg1 != reinterpret_cast<MsgArg>(texts[i]))
					texts[i]->handle_message(message, 0, 0);
				lit = message == WIN_MOUSE_ENTER ? i : -1;
			}
			return 0;
		}

		case WIN_DOUBLE_CLICKED:
		{
			const int i = find_package(arg1);
			if (i < 0 || packages[i].price > money || packages[i].state != PACKAGE_FOR_SALE)
				return 0;
			const int package = packages[i].index;
			NavBar_ResumePendingEntry(false);
			NavBar_RestoreEntries();
			buy(package);
			return 1;
		}

		case WIN_VENDOR_CLOSE:
			close();
			return 0;

		case WIN_CLICKED:
		{
			if (arg1 == reinterpret_cast<MsgArg>(closeButton))
			{
				close();
				return 1;
			}
			if (arg1 == reinterpret_cast<MsgArg>(buyButton))
			{
				buy(packages[chosen].index);
				return 1;
			}
			const int i = find_package(arg1);
			if (i >= 0)
			{
				choose(i);
				return 1;
			}
			if (arg1 == reinterpret_cast<MsgArg>(ownShipButton)
				|| arg1 == reinterpret_cast<MsgArg>(ownShipFrame))
			{
				choose(CHOSEN_OWN_SHIP);
				return 1;
			}
			return 0;
		}
		}
		return 0;
	}

	bool NN_ShipTrader::on_key(int key, const WinKey& state)
	{
		if (state.down && key == VK_ESCAPE)
			close();
		return false;
	}

	void NN_ShipTrader::choose(int index)
	{
		chosen = index;
		for (int i = 0; i < count; i++)
		{
			const unsigned int selected = i == index ? 1 : 0;
			buttons[i]->handle_message(WIN_SET_SELECTED, selected, 0);
			texts[i]->handle_message(WIN_SET_SELECTED, selected, 0);
		}
		if (chosen == CHOSEN_OWN_SHIP)
		{
			ownShipButton->handle_message(WIN_SET_SELECTED, 1, 0);
			ownShipFrame->handle_message(WIN_SET_SELECTED, 1, 0);
		}
		else if (ownShipButton != nullptr)
		{
			ownShipButton->handle_message(WIN_SET_SELECTED, 0, 0);
			ownShipFrame->handle_message(WIN_SET_SELECTED, 0, 0);
		}
		view->handle_message(WIN_HIDE, 0, 0);
		buyButton->handle_message(WIN_HIDE, 0, 0);
		buyText->handle_message(WIN_HIDE, 0, 0);
		viewName->handle_message(WIN_HIDE, 0, 0);
		viewClass->handle_message(WIN_HIDE, 0, 0);
		welcome->handle_message(WIN_HIDE, 1, 0);
		welcomeLine->handle_message(WIN_HIDE, 1, 0);
		welcomeHelp->handle_message(WIN_HIDE, 1, 0);

		// The ship in the view, its name and class.
		unsigned int infocards[3] = { 0, 0, 0 };
		const Archetype::Ship* ship = nullptr;
		if (chosen != CHOSEN_OWN_SHIP)
		{
			const GoodInfo* info = packages[index].info;
			const GoodInfo* hull = info != nullptr ? GoodList::find_by_id(info->hullGoodID) : nullptr;
			if (hull != nullptr)
			{
				ship = Archetype::GetShip(hull->shipGoodID);
				view->set_ship(ship->archID.id, true, false);
				view->set_equipment(&info->loadout);
				viewName->handle_message(TEXT_SET_IDS, ship->idsName, 0);
				viewClass->handle_message(TEXT_SET_IDS, SHIP_CLASS_NAMES[packages[index].shipClass], 0);
			}
		}
		else
		{
			ship = Archetype::GetShip(Player_GetShipArch());
			view->set_ship(ship->archID.id, true, false);
			view->set_equipment(Player_GetEquipment());
			viewName->handle_message(TEXT_SET_IDS, ship->idsName, 0);
			viewClass->handle_message(TEXT_SET_IDS, SHIP_CLASS_NAMES[ownShipClass], 0);
		}
		if (ship != nullptr)
		{
			infocards[0] = ship->idsInfo1;
			infocards[1] = ship->idsInfo2;
			infocards[2] = ship->idsInfo3;
		}

		// Its infocard's three parts (the second and third without a scroll
		// bar).
		RichTextWin* const parts[3] = { facts, stats, values };
		for (int i = 0; i < 3; i++)
		{
			RenderDisplayList list;
			list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
			RichText_ReadInfocard(infocards[i], list);
			parts[i]->set_scroll(0, 0);
			parts[i]->clear();
			parts[i]->append(list);
			if (i > 0)
				parts[i]->set_auto_scroll_bar(false);
		}
		view->set_ypr(VIEW_YPR);
		view->set_drag_ypr(VIEW_YPR);

		// Why the package cannot be bought, or the buy button; none of them
		// for the player's own ship. (As shipped the package's state, level and
		// price were read for the own ship too, at index -2 - BUGS.md; what
		// they set is hidden at once.)
		if (chosen == CHOSEN_OWN_SHIP)
		{
			buyButton->handle_message(WIN_HIDE, 1, 0);
			buyText->handle_message(WIN_HIDE, 1, 0);
			errorHelp->handle_message(WIN_HIDE, 1, 0);
			return;
		}
		const Package& package = packages[chosen];
		if (package.state == PACKAGE_LEVEL_TOO_LOW)
		{
			wchar_t format[4096];
			wchar_t text[4096];
			LoadResourceString(resourceModule, IDS_LEVEL_NEEDED, format, 4096);
			swprintf(text, 4096, format, package.level);
			errorHelp->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
		}
		else if (package.state == PACKAGE_RANK_TOO_LOW)
		{
			errorHelp->handle_message(TEXT_SET_IDS, IDS_RANK_TOO_LOW, 0);
		}
		else if (package.price > money)
		{
			errorHelp->handle_message(TEXT_SET_IDS, IDS_NOT_ENOUGH_MONEY, 0);
		}
		else
		{
			errorHelp->handle_message(WIN_HIDE, 1, 0);
			buyButton->handle_message(WIN_HIDE, 0, 0);
			buyText->handle_message(WIN_HIDE, 0, 0);
			return;
		}
		errorHelp->handle_message(WIN_HIDE, 0, 0);
		buyButton->handle_message(WIN_HIDE, 1, 0);
		buyText->handle_message(WIN_HIDE, 1, 0);
	}

	void NN_ShipTrader::draw()
	{
		// The lit and the chosen package's controls drawn after the others.
		for (Win3D* window = child; window != nullptr; window = window->next)
		{
			window->zOrder = 0;
			if (lit >= 0)
			{
				const WinControl* control = window->as_control();
				if (control == buttons[lit] || control == texts[lit])
					window->zOrder = 1;
			}
			if (chosen >= 0)
			{
				const WinControl* control = window->as_control();
				if (control == buttons[chosen] || control == texts[chosen])
					window->zOrder = 2;
			}
		}
		WireControls_ShareSides(buttons, count);
		WireControls_ShareSides(texts, count);
		WinControl::draw();

		// The ship turned while a mouse button is held over it.
		if (view->hit_test(Win3D_GetMousePosition()))
		{
			if (mouseButtons & 3)
			{
				view->drag(dragStart);
				dragStart = false;
			}
			else
			{
				dragStart = true;
			}
		}
	}

	bool NN_ShipTrader::handle(int event)
	{
		if (event == USER_STACKABLE_CANCEL)
		{
			close();
			return true;
		}
		return false;
	}

	void NN_ShipTrader::update()
	{
		WinControl::update();
		if (Player_GetRankLevel() != shownLevel)
			update_packages();
	}

	void NN_ShipTrader::update_packages()
	{
		const int level = static_cast<int>(Player_GetRankLevel());
		shownLevel = level;
		LocationMarket* market = locationController.get_market(locationController.base);
		const int chosenIndex = chosen >= 0 ? packages[chosen].index : -1;
		for (int i = 0; i < count; i++)
		{
			Package& package = packages[i];
			package.state = PACKAGE_FOR_SALE;
			const float rep = market->get_rep(package.good);
			const float rank = market->get_rank(package.good);
			package.level = static_cast<int>(rep);
			if (level >= 0 && level < 999 && level < rep)
			{
				if (SinglePlayer())
					package.state = PACKAGE_LEVEL_TOO_LOW;
			}
			else if (rank > rankAllowed)
			{
				package.state = PACKAGE_RANK_TOO_LOW;
			}
		}

		// The ones for sale first (a stable sort: the shipped bubble sort's
		// order).
		std::stable_sort(packages, packages + count,
			[](const Package& a, const Package& b) { return a.state < b.state; });

		for (int i = 0; i < count; i++)
		{
			const Package& package = packages[i];
			wchar_t buffer[256];
			if (models[i] != nullptr)
				models[i]->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(package.model), 0);
			names[i]->handle_message(TEXT_SET_IDS, package.name, 0);
			classTexts[i]->handle_message(TEXT_SET_IDS, SHIP_CLASS_NAMES[package.shipClass], 0);
			FormatNumber(buffer, package.price, -1);
			priceTexts[i]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);

			// Greyed while it is not for sale.
			const unsigned int grey = package.state != PACKAGE_FOR_SALE ? 1 : 0;
			const RGBA dark(0x80, 0x80, 0x80, 0xFF);
			buttons[i]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&dark), grey);
			texts[i]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&dark), grey);
			const RGBA light(0xC0, 0xC0, 0xC0, 0xFF);
			names[i]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&light), grey);
			classTexts[i]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&light), grey);
			priceTexts[i]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&light), grey);
		}

		// The chosen package again at its new place, its state anew.
		for (int i = 0; i < count && chosenIndex >= 0; i++)
		{
			if (packages[i].index == chosenIndex)
			{
				choose(i);
				break;
			}
		}
	}
}
