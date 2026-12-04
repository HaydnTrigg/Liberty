#include <stdio.h>
#include <wchar.h>

#include <bit>
#include <vector>

#include <Common/Archetype.h>
#include <Common/BaseData.h>
#include <Common/CollisionGroupDesc.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>

#include "cmn/CliArch.h"
#include "cmn/ResourceString.h"
#include "cmn/RGBA.h"
#include "gf/LocationController.h"
#include "gf/LocationMarket.h"
#include "gf/NavBar.h"
#include "Interface/ButtonControl.h"
#include "Interface/CargoBarControl.h"
#include "Interface/Colors.h"
#include "Interface/Event.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/ShipViewControl.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "nn/NN_Inventory.h"
#include "nn/NN_Messaging.h"
#include "nn/NN_Repair.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"

/*
 * nn/NN_Repair.cpp
 *
 * The base's repair window of the neural net: what of the player's ship is
 * damaged - the hull, the ship's collision groups, the mounted equipment -
 * in nine rows with a scroll bar, each with a check box, an icon, its name,
 * the repair's price and its health; the total cost of the rows checked and
 * the player's cash. The ok button pays the total and asks the server to
 * restore what is checked; the list is made again whenever the player's ship
 * changes. The window's type is "NN_Repair" (gf/NavBar opens and closes it,
 * and asks NN_Repair_IsNeeded whether there is anything to repair).
 */

namespace
{
	// The rows of the list.
	const int ROW_COUNT = 9;

	// The share of a piece of equipment's price its repair costs.
	const float REPAIR_SCALE = 0.3f;

	// The string resources of the window.
	const unsigned int IDS_REPAIR_TIP = 0x438;
	const unsigned int IDS_REPAIR = 0x427;
	const unsigned int IDS_CHECK_TIP = 0x43A;
	const unsigned int IDS_ITEM_NAME = 0x3F6;
	const unsigned int IDS_ITEM_PRICE = 0x40E;
	const unsigned int IDS_HEALTH_TIP = 0x43C;
	const unsigned int IDS_LIST_TITLE = 0x4A8;
	const unsigned int IDS_TOGGLE_TIP = 0x439;
	const unsigned int IDS_TOTAL_COST = 0x4A9;
	const unsigned int IDS_NOT_ENOUGH_CASH = 0x4AA;
	const unsigned int IDS_HULL = 0x428;
	const unsigned int IDS_COLLISION_GROUP = 0x429;	// a collision group of a ship without an archetype

	// The icon of a row that has no model of its own.
	const char* const BLACK_BOX = "Interface\\NeuroNet\\Inventory\\repairblackbox.3db";

	// The health bars' colours: from 70 %, from 30 %, below.
	const RGBA HEALTH_GOOD(75, 194, 48, 255);
	const RGBA HEALTH_DAMAGED(245, 234, 38, 255);
	const RGBA HEALTH_CRITICAL(255, 38, 38, 255);

	// The draw orders of the controls and of the row under the mouse.
	const unsigned int ORDER_CONTROLS = 100;
	const unsigned int ORDER_HOVER = 101;

	// What a row repairs.
	enum RepairType
	{
		REPAIR_HULL = 0,
		REPAIR_GROUP = 1,			// a collision group (id)
		REPAIR_EQUIPMENT = 2		// a piece of equipment (id)
	};

	// A row of the list.
	struct RepairItem
	{
		RepairType type;
		unsigned short id;			// the collision group's / the equipment's id
		unsigned int name;			// a string resource
		int price;
		int health;					// percent
		const char* model;			// the icon's model (nullptr: the black box)
		const char* materials;		// the icon's material library
		bool checked;				// repaired
	};

	class NN_Repair : public WinControl, public Event::Handler
	{
	public:
		// The background, the ok and cancel buttons, the rows (a check box and
		// its frame, the icon's frame and the icon, the text's frame, the
		// name, the price, the health bar), the scroll bar, the toggle button,
		// the texts and the player's cash.
		bool setup(Win3D* parent, MsgArg param) override;
		// Every frame: closed outside a base; the list made again when the
		// player's equipment, collision groups or hull changed.
		void update() override;
		// The ok button shown when something is checked and the player has
		// the cash ("not enough cash" otherwise); the row under the mouse lit.
		void draw() override;
		// A row's controls lit together; a check box set; the scroll bar; the
		// window's place; the buttons: an icon or a text toggles its row's
		// check box, ok repairs, cancel closes, the toggle button inverts every
		// check box.
		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

		// USER_STACKABLE_CANCEL closes the window.
		bool handle(int event) override;

	private:
		// The list: the hull, each damaged collision group, each damaged piece
		// of mounted equipment; the scroll bar's range.
		void build_list();
		// The rows from the scroll bar's position.
		void refresh();
		// If the player has the cash: the total paid, the rows checked
		// repaired.
		void repair();

		// The cost of the rows checked.
		int get_total() const
		{
			int total = 0;
			for (const RepairItem& item : items)
			{
				if (item.checked)
					total += item.price;
			}
			return total;
		}

		// The total cost shown.
		void update_total()
		{
			wchar_t text[256];
			swprintf(text, 256, L"%d", get_total());
			totalCost->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
		}

		// The player's cash shown.
		void update_cash()
		{
			wchar_t text[256];
			FormatNumber(text, Player_GetCash(), IDS_CREDITS_PREFIX);
			playerCash->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
		}

		// Hidden and taken from its parent.
		void detach()
		{
			hide();
			Win3D_SetParent(this, nullptr);
		}

		// Closed: the navigation bar told, the window destroyed.
		void close()
		{
			detach();
			NavBar_ResumePendingEntry(false);
			Win3D_Destroy(this);
		}

		std::vector<RepairItem> items;
		int scrollPos = 0;							// the first row shown
		WireButtonControl* okButton = nullptr;
		ButtonControl* cancelButton = nullptr;
		ToggleButtonControl* checkBoxes[ROW_COUNT];
		WireButtonControl* frames[ROW_COUNT];		// the check boxes' frames
		WireButtonControl* iconFrames[ROW_COUNT];
		StaticControl* smallIcons[ROW_COUNT];
		WireButtonControl* textAreas[ROW_COUNT];
		TextControl* itemNames[ROW_COUNT];
		TextControl* itemPrices[ROW_COUNT];
		CargoBarControl* damageBars[ROW_COUNT];		// the health
		UIScroll* scroll = nullptr;
		ButtonControl* toggleChecks = nullptr;
		TextControl* totalCost = nullptr;
		TextControl* okText = nullptr;
		TextControl* playerCash = nullptr;
		TextControl* notEnoughCash = nullptr;
		int selected = -1;							// the row under the mouse (-1: none)
		int equipmentVersion = -1;					// the player's equipment, groups and hull the list is for
		int groupsVersion = -1;
		float hullStatus = -1.0f;
	};

	WINFACTORY<NN_Repair> factory("NN_Repair");

	bool NN_Repair::setup(Win3D* parent, MsgArg param)
	{
		char name[256];
		const Vector zero(0.0f, 0.0f, 0.0f);

		set_model("Interface\\NeuroNet\\Inventory\\repair_bakgrnd.cmp", nullptr);
		size.set(&object);

		okButton = create_button("RepairOkButton", "ui_execute_transaction", Vector(0.0f, -0.204f, 0.0f),
			Vector(0.133f, 0.026f, 0.0f), false, false, IDS_REPAIR_TIP, 0, 0);
		okButton->handle_message(WIN_HIDE, 1, 0);
		okText = create_text("RepairText", "ButtonText", Vector(0.0f, -0.216f, 0.0f), nullptr, 0.265f, 0.06f, 1.5f,
			IDS_REPAIR, 1, 0, false);
		okText->handle_message(WIN_HIDE, 1, 0);
		cancelButton = create_button_control("RepairCancelButton", "Interface\\NeuroNet\\Inventory\\X.3db", nullptr,
			"ui_select_item", nullptr, Vector(0.22f, 0.231f, 0.0f), nullptr, Vector(0.02f, 0.02f, 0.0f), false, false,
			false, false, IDS_CANCEL, 0, 0);

		for (int i = 0; i < ROW_COUNT; i++)
		{
			const float y = 0.141f - i * 0.0282f;
			const float checkY = 0.14f - i * 0.0282f;
			sprintf(name, "RepairCheckBox%d", i);
			checkBoxes[i] = create_toggle_button(name, "Interface\\NeuroNet\\Inventory\\check.3db", BLACK_BOX,
				"ui_select_item", nullptr, Vector(-0.215f, checkY, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false,
				false, true, false, IDS_CHECK_TIP, 0);
			sprintf(name, "RepairCheckBoxFrame%d", i);
			frames[i] = create_button(name, "ui_select_item", Vector(-0.215f, checkY, 0.0f),
				Vector(0.014f, 0.014f, 0.0f), false, false, 0, 0, 0);

			sprintf(name, "RepairIconFrames%d", i);
			iconFrames[i] = create_button(name, "ui_select_item", Vector(-0.176f, y, 0.0f),
				Vector(0.014f, 0.014f, 0.0f), false, false, 0, 0, 0);
			sprintf(name, "RepairSmallIcons%d", i);
			smallIcons[i] = create_static(name, BLACK_BOX, Vector(-0.176f, y, -1.1f), nullptr,
				Vector(0.014f, 0.014f, 0.0f), false, false, false, true, false, true, true, 110, 0, false, zero);
			smallIcons[i]->pickable = false;
			sprintf(name, "RepairTextArea%d", i);
			textAreas[i] = create_button(name, "ui_select_item", Vector(0.02f, y, 0.0f), Vector(0.171f, 0.014f, 0.0f),
				false, false, 0, 0, 0);

			sprintf(name, "RepairItemName%d", i);
			itemNames[i] = create_text(name, "ItemName", Vector(-0.01f, y, 0.0f), nullptr, 0.27f, 0.03f, 1.2f,
				IDS_ITEM_NAME, 0, 0, false);
			sprintf(name, "RepairItemPrice%d", i);
			itemPrices[i] = create_text(name, "ItemName", Vector(0.136f, y, 0.0f), nullptr, 0.105f, 0.03f, 1.2f,
				IDS_ITEM_PRICE, 2, 0, false);
			sprintf(name, "RepairItemDamage%d", i);
			damageBars[i] = create_cargobar(name, "", Vector(-0.176f, 0.13f - i * 0.0282f, 0.001f), nullptr,
				Vector(0.014f, 0.002f, 0.0f), true, IDS_HEALTH_TIP, colorGreen, colorGreen);
			// The bar without its frame.
			damageBars[i]->handle_message(WIN_SET_RENDER_FLAGS, 0x10000, 0);
		}

		scroll = create_scroll("RepairScroll", Vector(0.19f, 0.14f, -1.0f), 0.018f, 0.23f, 0, 5, ROW_COUNT, false);
		create_text("RepairList", "PageHeader", Vector(0.01f, 0.233f, 0.0f), nullptr, 0.483f, 0.03f, 1.7f,
			IDS_LIST_TITLE, 1, 0, false);
		toggleChecks = create_button_control("RepairToggleChecks", "Interface\\NeuroNet\\Inventory\\checktoggle.3db",
			nullptr, "ui_select_item", nullptr, Vector(-0.215f, -0.13f, 0.0f), nullptr, Vector(0.02f, 0.02f, 0.0f),
			false, false, false, false, IDS_TOGGLE_TIP, 0, 0);
		playerCash = create_text("RepairPlayerCash", "Normal", Vector(0.005f, 0.192f, 0.0f), nullptr, 0.488f, 0.03f,
			1.4f, 0, 1, 0, false);
		create_text("RepairTotalCostText", "Normal", Vector(-0.067f, -0.13f, 0.0f), nullptr, 0.15f, 0.03f, 1.2f,
			IDS_TOTAL_COST, 0, 0, false);
		totalCost = create_text("RepairTotalCost", "Normal", Vector(0.12f, -0.13f, 0.0f), nullptr, 0.15f, 0.03f, 1.2f,
			0, 2, 0, false);
		notEnoughCash = create_text("RepairNotEnoughCash", "Normal", Vector(0.005f, -0.195f, 0.0f), nullptr, 0.488f,
			0.03f, 1.2f, IDS_NOT_ENOUGH_CASH, 1, 0, false);
		notEnoughCash->handle_message(WIN_HIDE, 1, 0);

		update_cash();
		add_cancel(0);
		return WinControl::setup(parent, param);
	}

	int NN_Repair::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
	{
		switch (message)
		{
		case WIN_MOUSE_ENTER:
		case WIN_MOUSE_LEAVE:
			// A row's controls light up together.
			for (int row = 0; row < ROW_COUNT; row++)
			{
				if (arg1 == reinterpret_cast<MsgArg>(frames[row])
					|| arg1 == reinterpret_cast<MsgArg>(iconFrames[row])
					|| arg1 == reinterpret_cast<MsgArg>(textAreas[row])
					|| arg1 == reinterpret_cast<MsgArg>(checkBoxes[row]))
				{
					if (message == WIN_MOUSE_ENTER)
						selected = row;
					else if (selected == row)
						selected = -1;
					if (arg1 != reinterpret_cast<MsgArg>(frames[row]))
						frames[row]->handle_message(message, 0, 0);
					if (arg1 != reinterpret_cast<MsgArg>(checkBoxes[row]))
						checkBoxes[row]->handle_message(message, 0, 0);
					if (arg1 != reinterpret_cast<MsgArg>(iconFrames[row]))
						iconFrames[row]->handle_message(message, 0, 0);
					if (arg1 != reinterpret_cast<MsgArg>(textAreas[row]))
						textAreas[row]->handle_message(message, 0, 0);
					break;
				}
			}
			break;

		case WIN_VENDOR_CLOSE:
			detach();
			Win3D_Destroy(this);
			return 0;

		case TOGGLE_CHANGED:
			// A check box: its row checked in state 0.
			for (int row = 0; row < ROW_COUNT; row++)
			{
				if (arg1 == reinterpret_cast<MsgArg>(checkBoxes[row]))
				{
					const unsigned int index = scrollPos + row;
					if (index < items.size())
						items[index].checked = arg2 == 0;
				}
			}
			update_total();
			break;

		case SCROLL_CHANGED:
			if (arg1 == reinterpret_cast<MsgArg>(scroll))
			{
				scrollPos = static_cast<int>(arg2);
				refresh();
			}
			break;

		case WIN_VENDOR_SHOW_AT:
			set_offset(*reinterpret_cast<const Vector*>(arg1));
			move_to(transform.translation);
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WINDOW_OPEN);
			return 0;

		case WIN_CLICKED:
			// An icon or a text: the row's check box toggled.
			for (int row = 0; row < ROW_COUNT; row++)
			{
				if (arg1 == reinterpret_cast<MsgArg>(iconFrames[row])
					|| arg1 == reinterpret_cast<MsgArg>(textAreas[row]))
				{
					int state;
					checkBoxes[row]->handle_message(TOGGLE_GET_STATE, reinterpret_cast<MsgArg>(&state), 0);
					checkBoxes[row]->handle_message(TOGGLE_SET_STATE, state, 0);
					handle_message(TOGGLE_CHANGED, reinterpret_cast<MsgArg>(checkBoxes[row]), state != 0 ? 0 : 1);
					return 0;
				}
			}
			if (arg1 == reinterpret_cast<MsgArg>(okButton))
			{
				repair();
				Messaging_Say(CreateID("repair_complete"), false);
				return 0;
			}
			if (arg1 == reinterpret_cast<MsgArg>(cancelButton))
			{
				close();
				return 0;
			}
			if (arg1 == reinterpret_cast<MsgArg>(toggleChecks))
			{
				for (RepairItem& item : items)
					item.checked = !item.checked;
				refresh();
				update_total();
			}
			break;
		}
		return 0;
	}

	void NN_Repair::build_list()
	{
		items.clear();

		// The hull: the share of its hit points missing times the base's
		// repair cost (at least 1 while it is damaged).
		const float repairCost = locationController.get_current_base_data()->get_ship_repair_cost();
		const float hull = Player_GetHullStatus();
		int price = 0;
		const Archetype::Ship* ship = nullptr;
		const unsigned int shipArch = Player_GetShipArch();
		if (shipArch != 0)
		{
			ship = Archetype::GetShip(shipArch);
			if (ship != nullptr)
				price = static_cast<int>((1.0f - hull) * ship->hitPoints * repairCost);
		}
		if (hull != 1.0f && price == 0)
			price = 1;
		if (price > 0)
			items.push_back({ REPAIR_HULL, 0, IDS_HULL, price, static_cast<int>(hull * 100.0f), nullptr, nullptr,
				true });

		// The damaged collision groups, the same way.
		for (const CollisionGroupDesc& group : *Player_GetCollisionGroups())
		{
			if (group.health == 1.0f)
				continue;
			unsigned int name = IDS_COLLISION_GROUP;
			int groupPrice = 0;
			const Archetype::CollisionGroup* arch = ship != nullptr ? ship->get_group_by_id(group.id) : nullptr;
			if (arch != nullptr)
			{
				name = NeuroNet_GetTypeName(arch->type);
				groupPrice = static_cast<int>((1.0f - group.health) * static_cast<double>(arch->hitPts) * repairCost);
			}
			if (groupPrice == 0)
				groupPrice = 1;
			items.push_back({ REPAIR_GROUP, group.id, name, groupPrice, static_cast<int>(group.health * 100.0f),
				nullptr, nullptr, true });
		}

		// The damaged mounted equipment: a share of its price at the base by
		// the damage and the count (at least 1).
		LocationMarket* market = locationController.get_market(locationController.base);
		for (const EquipDesc& equip : Player_GetEquipment()->equip)
		{
			Archetype::Gun* gun = nullptr;
			Archetype::ShieldGenerator* shield = nullptr;
			if (GetEquipmentHardpointType(equip.get_arch_id(), gun, shield) == HP_CARGO)
				continue;

			const unsigned int good = Arch2Good(equip.get_arch_id());
			const unsigned int goodPrice = static_cast<unsigned int>(market->get_price(good));
			const unsigned int unitCost = static_cast<unsigned int>(goodPrice * REPAIR_SCALE);
			const float cost = unitCost * (1.0f - equip.get_status()) * equip.get_count();
			const Archetype::Equipment* arch = Archetype::GetEquipment(equip.get_arch_id());
			if (arch == nullptr || arch->idsName == 0 || equip.get_status() == 1.0f)
				continue;

			// The icon: the good's, else its shop model or the archetype's
			// with the first material library of its client archetype.
			const char* model;
			const char* materials = nullptr;
			const Archetype::CliRoot* cli = static_cast<const Archetype::CliRoot*>(arch->cliObj);
			const GoodInfo* info = GoodList::find_by_id(good);
			if (info != nullptr)
			{
				model = info->itemIcon;
				if (model == nullptr)
				{
					model = info->shopArchetype;
					if (cli != nullptr && !cli->materialLibs.empty())
						materials = cli->materialLibs[0].file;
				}
			}
			else
			{
				model = arch->archName;
				if (cli != nullptr && !cli->materialLibs.empty())
					materials = cli->materialLibs[0].file;
			}

			int equipPrice = static_cast<int>(cost);
			if (equipPrice == 0)
				equipPrice = 1;
			items.push_back({ REPAIR_EQUIPMENT, equip.get_id(), arch->idsName, equipPrice,
				static_cast<int>(equip.get_status() * 100.0f), model, materials, true });
		}

		scroll->handle_message(SCROLL_SET_RANGE, 0, static_cast<unsigned int>(items.size() - 1));
	}

	void NN_Repair::refresh()
	{
		wchar_t text[256];
		int row = 0;

		// The items from the scroll position.
		for (unsigned int index = scrollPos; index < items.size(); index++)
		{
			const RepairItem& item = items[index];
			itemNames[row]->handle_message(WIN_DISABLE, 0, 0);
			itemPrices[row]->handle_message(WIN_DISABLE, 0, 0);
			checkBoxes[row]->handle_message(WIN_DISABLE, 0, 0);
			frames[row]->handle_message(WIN_DISABLE, 0, 0);
			iconFrames[row]->handle_message(WIN_DISABLE, 0, 0);
			smallIcons[row]->handle_message(WIN_HIDE, 0, 0);
			textAreas[row]->handle_message(WIN_DISABLE, 0, 0);
			damageBars[row]->handle_message(WIN_HIDE, 0, 0);

			itemNames[row]->handle_message(TEXT_SET_IDS, item.name, 0);
			swprintf(text, 256, L"%d", item.price);
			itemPrices[row]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
			checkBoxes[row]->handle_message(TOGGLE_SET_STATE, item.checked, 0);
			if (item.model == nullptr)
				smallIcons[row]->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(BLACK_BOX), 0);
			else
				smallIcons[row]->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(item.model),
					reinterpret_cast<MsgArg>(item.materials));

			damageBars[row]->handle_message(CARGOBAR_SET_AMOUNT, 100, item.health);
			const RGBA color = item.health >= 70 ? HEALTH_GOOD : item.health >= 30 ? HEALTH_DAMAGED : HEALTH_CRITICAL;
			damageBars[row]->handle_message(CARGOBAR_SET_COLOR, std::bit_cast<unsigned int>(color), 0);

			if (++row >= ROW_COUNT)
				break;
		}

		// The rows below the list: empty and hidden.
		for (; row < ROW_COUNT; row++)
		{
			itemNames[row]->handle_message(TEXT_SET_IDS, 0, 0);
			itemNames[row]->handle_message(WIN_DISABLE, 1, 0);
			itemPrices[row]->handle_message(TEXT_SET_IDS, 0, 0);
			itemPrices[row]->handle_message(WIN_DISABLE, 1, 0);
			checkBoxes[row]->handle_message(WIN_DISABLE, 1, 0);
			frames[row]->handle_message(WIN_DISABLE, 1, 0);
			iconFrames[row]->handle_message(WIN_DISABLE, 1, 0);
			textAreas[row]->handle_message(WIN_DISABLE, 1, 0);
			damageBars[row]->handle_message(WIN_HIDE, 1, 0);
			checkBoxes[row]->handle_message(TOGGLE_SET_STATE, 0, 0);
			smallIcons[row]->handle_message(WIN_HIDE, 1, 0);
		}
	}

	void NN_Repair::repair()
	{
		const int total = get_total();
		if (Player_GetCash() < total)
			return;

		Player_ReqRemoveCash(total);
		CollisionGroupList groups(*Player_GetCollisionGroups());
		EquipDescList equipment(*Player_GetEquipment());
		bool groupsChanged = false;
		bool equipmentChanged = false;

		for (const RepairItem& item : items)
		{
			if (!item.checked)
				continue;
			switch (item.type)
			{
			case REPAIR_HULL:
				Player_ReqHullStatus(1.0f);
				break;

			case REPAIR_GROUP:
				for (CollisionGroupDesc& group : groups)
				{
					if (group.id == item.id)
					{
						group.health = 1.0f;
						groupsChanged = true;
					}
				}
				break;

			case REPAIR_EQUIPMENT:
				for (EquipDesc& equip : equipment.equip)
				{
					if (equip.get_id() == item.id)
					{
						equip.set_status(1.0f);
						equipmentChanged = true;
					}
				}
				break;
			}
		}

		if (groupsChanged)
			Player_ReqCollisionGroups(groups);
		if (equipmentChanged)
			Player_ReqEquipment(equipment);
		update_cash();
	}

	void NN_Repair::draw()
	{
		if (NeuroNet_IsUnavailable())
			return;

		const int total = get_total();
		if (total == 0)
		{
			notEnoughCash->handle_message(WIN_HIDE, 1, 0);
			okButton->handle_message(WIN_HIDE, 1, 0);
			okText->handle_message(WIN_HIDE, 1, 0);
		}
		else
		{
			const bool notEnough = total > Player_GetCash();
			notEnoughCash->handle_message(WIN_HIDE, !notEnough, 0);
			okButton->handle_message(WIN_HIDE, notEnough, 0);
			okText->handle_message(WIN_HIDE, notEnough, 0);
		}

		// The row under the mouse over the other controls.
		for (Win3D* window = child; window != nullptr; window = window->next)
		{
			window->zOrder = ORDER_CONTROLS;
			if (selected >= 0)
			{
				const WinControl* control = window->as_control();
				if (control == frames[selected] || control == iconFrames[selected] || control == textAreas[selected])
					window->zOrder = ORDER_HOVER;
			}
		}

		WireControls_ShareSides(iconFrames, ROW_COUNT);
		WireControls_ShareSides(textAreas, ROW_COUNT);
		WireControls_ShareSides(frames, ROW_COUNT);
		WinControl::draw();
	}

	void NN_Repair::update()
	{
		if (locationController.base == 0)
		{
			Win3D_Destroy(this);
			return;
		}

		WinControl::update();
		if (equipmentVersion != Player_GetEquipmentVersion() || groupsVersion != Player_GetCollisionGroupsVersion()
			|| Player_GetHullStatus() != hullStatus)
		{
			equipmentVersion = Player_GetEquipmentVersion();
			groupsVersion = Player_GetCollisionGroupsVersion();
			hullStatus = Player_GetHullStatus();
			build_list();
			refresh();
			update_total();
			update_cash();
		}
	}

	bool NN_Repair::handle(int event)
	{
		if (event == USER_STACKABLE_CANCEL)
		{
			close();
			return true;
		}
		return false;
	}
}

bool NN_Repair_IsNeeded()
{
	if (Player_GetHullStatus() != 1.0f)
		return true;

	for (const CollisionGroupDesc& group : *Player_GetCollisionGroups())
	{
		if (group.health != 1.0f)
			return true;
	}

	for (const EquipDesc& equip : Player_GetEquipment()->equip)
	{
		if (equip.get_status() != 1.0f)
		{
			Archetype::Gun* gun = nullptr;
			Archetype::ShieldGenerator* shield = nullptr;
			if (GetEquipmentHardpointType(equip.get_arch_id(), gun, shield) != HP_CARGO)
				return true;
		}
	}
	return false;
}
