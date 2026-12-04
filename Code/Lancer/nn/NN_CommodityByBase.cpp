#include <Core/Immortal.h>
#include <stdio.h>
#include <wchar.h>

#include <algorithm>
#include <map>
#include <string>
#include <vector>

#include <Common/Archetype.h>
#include <Common/BaseData.h>
#include <Common/BaseDataList.h>
#include <Common/Common.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/MarketGoodInfo.h>
#include <Common/Universe.h>

#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/ResourceString.h"
#include "cmn/Timing.h"
#include "gf/NavBar.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/Event.h"
#include "Interface/KeyMap.h"
#include "Interface/MouseRay.h"
#include "Interface/RichTextWin.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "nn/NN_CommodityByBase.h"
#include "nn/NN_Inventory.h"
#include "nn/NN_NavMap.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/Space.h"

/*
 * nn/NN_CommodityByBase.cpp
 *
 * The bases that trade a commodity: the window the inventory's trade route
 * button opens (made with the commodity's archetype as the factory's param)
 * and the same list as text for the inventory's information. The bases are
 * those the nav map shows and the player has visited (bit 2 of the visited
 * state, the player's or the base's own) whose market has the commodity -
 * its price and whether it has stock - or, without the commodity in the
 * market, the good's default price. The window's columns sort the list; a
 * click on a row shows its base on the nav map.
 */

// A base whose market has the commodity.
struct CommodityBase
{
	unsigned int id;			// the base's space object (the names' key)
	int price;
	bool stocked;				// the market's stock is not 0
};

// The window.
class NN_CommodityByBase : public WinControl, public Event::Handler
{
public:
	// The window's controls, the bases listed (the factory's param is the
	// commodity's archetype) by price; the cancel key taken.
	bool setup(Win3D* parent, MsgArg param) override;
	// Destroyed while it cannot be used; the titles and the rows coloured by
	// the mouse.
	void update() override;
	// The scroll bar, the close button, the titles (the orders) and the rows.
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// The cancel key closes the window.
	bool handle(int event) override;

	// The rows from the first base shown on; the scroll bar.
	void fill_rows();
	// The order set when it changes, the rows again.
	void sort_by(int value);

	// A row of the list.
	struct Row
	{
		WinControl* price;
		WinControl* buySell;
		WinControl* base;
		WinControl* system;
	};

	static const int ROW_COUNT = 13;

	unsigned int arch;							// the commodity's archetype
	WinControl* closeButton;
	WinControl* columns[4];						// the titles: by price, base, system, stock (the orders 1 - 4)
	UIScroll* scrollBar;
	int order;									// the bases' order (SortBases)
	int first;									// the first base shown (the scroll bar's)
	Row rows[ROW_COUNT];
};

namespace
{
	// The bases' orders (the columns).
	enum
	{
		ORDER_PRICE		= 1,		// the highest price first, then by the base's name
		ORDER_BASE		= 2,		// by the base's name
		ORDER_SYSTEM	= 3,		// by the system's name, then by price and the base's name
		ORDER_STOCK		= 4			// the stocked ones first, then by price
	};

	// The string resources.
	const unsigned int IDS_BASES_TITLE = 0x3D5;		// the window's title (the commodity's name after it)
	const unsigned int IDS_PRICE_TITLE = 0x3D6;
	const unsigned int IDS_BASE_TITLE = 0x3CC;
	const unsigned int IDS_SYSTEM_TITLE = 0x3CD;
	const unsigned int IDS_STOCK_TITLE = 0x3D8;
	const unsigned int IDS_STOCKED = 0x3D9;
	const unsigned int IDS_NOT_STOCKED = 0x3DA;
	const unsigned int IDS_LINE_STOCKED = 0x3E5;		// (the text's lines) after a base with stock
	const unsigned int IDS_LINE_BEST = 0x3DD;			// after the first line

	// The bases of the last commodity listed and their names.
	struct CommodityBases
	{
		std::vector<CommodityBase> bases;
		std::map<unsigned int, std::wstring> baseNames;
		std::map<unsigned int, std::wstring> systemNames;
	};

	CommodityBases& Bases()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<CommodityBases> basesStorage;
		static CommodityBases& bases = basesStorage;
		return bases;
	}

	WINFACTORY<NN_CommodityByBase> factory("NN_CommodityByBase");

	// A name of the map ("???": none).
	const wchar_t* FindName(const std::map<unsigned int, std::wstring>& names, unsigned int id)
	{
		auto it = names.find(id);
		return it != names.end() ? it->second.c_str() : L"???";
	}

	const wchar_t* BaseName(unsigned int id)
	{
		return FindName(Bases().baseNames, id);
	}

	const wchar_t* SystemName(unsigned int id)
	{
		return FindName(Bases().systemNames, id);
	}

	// The bases that trade the commodity of the archetype, with their names.
	void ListBases(unsigned int arch)
	{
		CommodityBases& list = Bases();
		list.bases.clear();
		list.baseNames.clear();
		list.systemNames.clear();

		for (const Universe::IBase* base = Universe::GetFirstBase(); base != nullptr; base = Universe::GetNextBase())
		{
			unsigned int id = base->get_space_object();
			const Universe::ISystem* system = Universe::get_system(base->get_system());
			if (system == nullptr || id == 0)
				continue;
			if (!NavMap_IsListedName(base->get_name()))
				continue;

			unsigned char state = 0;
			Player_GetVisitedState(id, state);
			state |= base->get_visit();
			if (!(state & VISITED_COMMODITIES))
				continue;

			if (list.systemNames.find(id) == list.systemNames.end())
			{
				LoadResourceString(resourceModule, system->get_name(), NeuroNet_Text(), neuroNetBufferSize);
				list.systemNames.emplace(id, NeuroNet_Text());
			}
			if (list.baseNames.find(id) == list.baseNames.end())
			{
				LoadResourceString(resourceModule, base->get_name(), NeuroNet_Text(), neuroNetBufferSize);
				list.baseNames.emplace(id, NeuroNet_Text());
			}

			BaseData* data = BaseDataList_get()->get_base_data(base->get_id());
			if (data == nullptr)
				continue;

			CommodityBase entry;
			entry.id = id;
			entry.price = 0;
			entry.stocked = true;
			const std::map<unsigned int, MarketGoodInfo>* market = data->get_market();
			auto it = market->find(Arch2Good(arch));
			if (it != market->end())
			{
				const MarketGoodInfo& info = (*it).second;
				entry.price = static_cast<int>(info.price);
				if (info.stock == 0)
					entry.stocked = false;
			}
			else
			{
				// Not in the market: the good's default price.
				const GoodInfo* good = GoodList::find_by_archetype(arch);
				if (good != nullptr)
				{
					entry.price = static_cast<int>(good->price);
					entry.stocked = false;
				}
			}
			list.bases.push_back(entry);
		}
	}

	// The higher price first (0: equal).
	int ComparePrice(const CommodityBase& a, const CommodityBase& b)
	{
		if (a.price > b.price)
			return -1;
		if (a.price < b.price)
			return 1;
		return 0;
	}

	// The bases sorted in the order (ORDER_*; others: unchanged). Equal bases
	// keep their order.
	void SortBases(int order)
	{
		int (*compare)(const CommodityBase&, const CommodityBase&) = nullptr;
		switch (order)
		{
		case ORDER_PRICE:
			compare = [](const CommodityBase& a, const CommodityBase& b)
			{
				int c = ComparePrice(a, b);
				return c != 0 ? c : _wcsicmp(BaseName(a.id), BaseName(b.id));
			};
			break;

		case ORDER_BASE:
			compare = [](const CommodityBase& a, const CommodityBase& b)
			{
				return _wcsicmp(BaseName(a.id), BaseName(b.id));
			};
			break;

		case ORDER_SYSTEM:
			compare = [](const CommodityBase& a, const CommodityBase& b)
			{
				int c = _wcsicmp(SystemName(a.id), SystemName(b.id));
				if (c == 0)
					c = ComparePrice(a, b);
				return c != 0 ? c : _wcsicmp(BaseName(a.id), BaseName(b.id));
			};
			break;

		case ORDER_STOCK:
			compare = [](const CommodityBase& a, const CommodityBase& b)
			{
				if (a.stocked != b.stocked)
					return a.stocked ? -1 : 1;
				return ComparePrice(a, b);
			};
			break;

		default:
			return;
		}

		std::vector<CommodityBase>& bases = Bases().bases;
		std::stable_sort(bases.begin(), bases.end(),
			[compare](const CommodityBase& a, const CommodityBase& b) { return compare(a, b) < 0; });
	}

	// The window cannot be used now: in a base while the nav bar is busy, in
	// space without a ship; a mission message, trade or scanner window open,
	// the neural net up or one of its dialogs open, the game suspended, the
	// letterbox on, the mouse off.
	bool IsBlocked()
	{
		if (!Player_InBase())
		{
			if (Space_GetPlayer() == nullptr)
				return true;
		}
		else if (NavBar_IsVendorOpen() || NavBar_IsAnimating())
			return true;

		return Win3D_Find("NeuroNetMissionMessage") != nullptr || Win3D_Find("NN_Trade") != nullptr ||
			Win3D_Find("NN_Scanner") != nullptr || NeuroNet_IsWindowOpen() || neuroNetDialogOpen ||
			Timing_IsSuspended() || Letterbox_IsOn() || !Mouse_IsEnabled();
	}

	// A text control's own colour.
	void SetColor(WinControl* control, const RGBA& color)
	{
		control->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
	}
}

bool NN_CommodityByBase::setup(Win3D* owner, MsgArg param)
{
	arch = static_cast<unsigned int>(param);
	first = 0;
	order = 0;
	set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", nullptr);
	size.set(&object);

	// The title: "bases" and the commodity's name, in capitals.
	TextControl* title = create_text("CommodityByBaseTitle", "PageHeader", Vector(-0.417f, 0.258f, 0.0f), nullptr,
		0.837f, 0.06f, 1.5f, 0, TextBox::ALIGN_CENTER, 0, true);
	LoadResourceString(resourceModule, IDS_BASES_TITLE, NeuroNet_Text(), neuroNetBufferSize);
	if (arch != 0)
	{
		Archetype::Equipment* equipment = Archetype::GetEquipment(arch);
		if (equipment != nullptr)
		{
			wcscat(NeuroNet_Text(), L" - ");
			LoadResourceString(resourceModule, equipment->idsName, NeuroNet_Buffer(), neuroNetBufferSize);
			wcscat(NeuroNet_Text(), NeuroNet_Buffer());
		}
	}
	CharUpperW(NeuroNet_Text());
	title->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(NeuroNet_Text()), 0);

	closeButton = create_button_control("CommodityByBaseCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db",
		nullptr, "ui_select_item", nullptr, Vector(0.401f, 0.237f, 0.0f), nullptr, Vector(0.018f, 0.018f, 0.0f),
		false, false, false, false, IDS_CLOSE, 0, 0);

	struct Column
	{
		const char* name;
		float x;
		float width;
		unsigned int ids;
	};
	static const Column COLUMNS[4] =
	{
		{ "CommodityByBasePriceTitle", -0.39f, 0.1f, IDS_PRICE_TITLE },
		{ "CommodityByBaseBaseTitle", -0.099f, 0.26f, IDS_BASE_TITLE },
		{ "CommodityByBaseSystemTitle", 0.176f, 0.2f, IDS_SYSTEM_TITLE },
		{ "CommodityByBaseBuySellTitle", -0.272f, 0.1f, IDS_STOCK_TITLE }
	};
	for (int i = 0; i < 4; i++)
	{
		const Column& column = COLUMNS[i];
		columns[i] = create_text(column.name, "SubHeader", Vector(column.x, 0.19f, 0.0f), nullptr, column.width, 0.03f,
			1.9f, column.ids, TextBox::ALIGN_NEAR, 0, true);
		columns[i]->handle_message(TEXT_SET_CLICKABLE, 1, 0);
	}

	// The rows, 0.03 apart.
	for (int i = 0; i < ROW_COUNT; i++)
	{
		char name[256];
		float y = 0.153f - i * 0.03f;
		sprintf(name, "CommodityByBasePrice%d", i);
		rows[i].price = create_text(name, "ItemName", Vector(-0.39f, y, 0.0f), nullptr, 0.1f, 0.03f, 1.9f, 0,
			TextBox::ALIGN_NEAR, 0, true);
		rows[i].price->handle_message(TEXT_SET_CLICKABLE, 1, 0);
		sprintf(name, "CommodityByBuySellPrice%d", i);
		rows[i].buySell = create_text(name, "ItemName", Vector(-0.272f, y, 0.0f), nullptr, 0.1f, 0.03f, 1.9f, 0,
			TextBox::ALIGN_NEAR, 0, true);
		rows[i].buySell->handle_message(TEXT_SET_CLICKABLE, 1, 0);
		sprintf(name, "CommodityByBaseBase%d", i);
		rows[i].base = create_text(name, "ItemName", Vector(-0.099f, y, 0.0f), nullptr, 0.26f, 0.03f, 1.9f, 0,
			TextBox::ALIGN_NEAR, 0, true);
		rows[i].base->handle_message(TEXT_SET_CLICKABLE, 1, 0);
		sprintf(name, "CommodityByBaseSystem%d", i);
		rows[i].system = create_text(name, "ItemName", Vector(0.176f, y, 0.0f), nullptr, 0.2f, 0.03f, 1.9f, 0,
			TextBox::ALIGN_NEAR, 0, true);
		rows[i].system->handle_message(TEXT_SET_CLICKABLE, 1, 0);
	}
	scrollBar = create_scroll("CommodityByBaseScroll", Vector(0.391f, 0.232f, -1.288f), 0.019f, 0.406f, 0, 5, 3,
		false);

	ListBases(arch);
	sort_by(ORDER_PRICE);
	add(USER_CANCEL);
	set_offset(Vector(0.0f, 0.076f, -1.288f));
	move_to(transform.translation);
	// As shipped: the base's set-up gets the window's tree parent (none yet)
	// and no param.
	return WinControl::setup(parent, 0);
}

void NN_CommodityByBase::update()
{
	if (IsBlocked())
	{
		Win3D_Destroy(this);
		return;
	}
	Win3D::update();

	Vector mouse;
	PixelDirection(mouse);

	// The titles: the order's yellow, the one under the mouse blinking.
	for (int i = 0; i < 4; i++)
	{
		WinControl* title = columns[i];
		if (title == nullptr || !title->visible)
			continue;
		RGBA color = colorLightBlue;
		if (order == i + 1)
			color = colorYellow;
		else if (title->hit_test(mouse))
			color = BlinkColor();
		SetColor(title, color);
	}

	// A row blinks while the mouse is on one of its texts.
	for (Row& row : rows)
	{
		if (row.base == nullptr || !row.base->visible)
			continue;
		RGBA color = colorLightBlue;
		if (row.base->hit_test(mouse) || row.buySell->hit_test(mouse) || row.price->hit_test(mouse) ||
			row.system->hit_test(mouse))
			color = BlinkColor();
		SetColor(row.base, color);
		SetColor(row.buySell, color);
		SetColor(row.price, color);
		SetColor(row.system, color);
	}
}

int NN_CommodityByBase::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case SCROLL_CHANGED:
		if (arg1 == reinterpret_cast<MsgArg>(scrollBar))
		{
			first = static_cast<int>(arg2);
			fill_rows();
			return 1;
		}
		// As shipped: another control's change is looked at as a click.
		[[fallthrough]];

	case WIN_CLICKED:
		if (arg1 == reinterpret_cast<MsgArg>(closeButton))
		{
			Win3D_Destroy(this);
			KeyMap_SendEvent(USER_INVENTORY, false);
			return 1;
		}
		for (int i = 0; i < 4; i++)
		{
			if (arg1 == reinterpret_cast<MsgArg>(columns[i]))
			{
				sort_by(i + 1);
				return 0;
			}
		}
		for (int i = 0; i < ROW_COUNT; i++)
		{
			const Row& row = rows[i];
			if (arg1 == reinterpret_cast<MsgArg>(row.base) || arg1 == reinterpret_cast<MsgArg>(row.price) ||
				arg1 == reinterpret_cast<MsgArg>(row.system) ||
				arg1 == reinterpret_cast<MsgArg>(row.buySell))
			{
				unsigned int id = Bases().bases[first + i].id;
				Win3D_Destroy(this);
				NavMap_SetPendingSystem(id, false);
				return 1;
			}
		}
		break;
	}
	return 0;
}

bool NN_CommodityByBase::handle(int event)
{
	if (NeuroNet_IsUnavailable() || event != USER_CANCEL)
		return false;
	Win3D_Destroy(this);
	return true;
}

void NN_CommodityByBase::fill_rows()
{
	const std::vector<CommodityBase>& bases = Bases().bases;
	int count = static_cast<int>(bases.size());
	for (int i = 0; i < ROW_COUNT; i++)
	{
		Row& row = rows[i];
		int index = first + i;
		if (index >= count)
		{
			row.base->hide();
			row.price->hide();
			row.system->hide();
			row.buySell->hide();
			continue;
		}

		row.base->show();
		row.price->show();
		row.system->show();
		row.buySell->show();
		const CommodityBase& base = bases[index];
		row.price->handle_message(TEXT_SET_TEXT,
			reinterpret_cast<MsgArg>(FormatNumber(NeuroNet_Text(), base.price, -1)), 0);
		row.buySell->handle_message(TEXT_SET_IDS, base.stocked ? IDS_STOCKED : IDS_NOT_STOCKED, 0);
		row.base->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(BaseName(base.id)), 0);
		row.system->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(SystemName(base.id)), 0);
	}

	// The scroll bar over the bases the rows do not show.
	int rest = count - ROW_COUNT;
	if (rest <= 0)
	{
		scrollBar->handle_message(WIN_DISABLE, 1, 0);
		scrollBar->visible = false;
	}
	else
	{
		scrollBar->handle_message(WIN_DISABLE, 0, 0);
		scrollBar->visible = true;
		scrollBar->handle_message(SCROLL_SET_RANGE, 0, rest + 2);
	}
}

void NN_CommodityByBase::sort_by(int value)
{
	if (order != value)
	{
		order = value;
		SortBases(value);
	}
	fill_rows();
}

void NN_CommodityByBase_AppendBases(RenderDisplayList& list, unsigned int arch)
{
	ListBases(arch);
	SortBases(ORDER_PRICE);

	const std::vector<CommodityBase>& bases = Bases().bases;
	for (size_t i = 0; i < bases.size(); i++)
	{
		// A line: the price, the base and its system.
		const CommodityBase& base = bases[i];
		wchar_t* text = NeuroNet_Text();
		wcscpy(text, L"\n");
		wcscat(text, FormatNumber(NeuroNet_Buffer(), base.price, -1));
		wcscat(text, L" ");
		wcscat(text, BaseName(base.id));
		wcscat(text, L", ");
		wcscat(text, SystemName(base.id));
		if (base.stocked)
		{
			LoadResourceString(resourceModule, IDS_LINE_STOCKED, NeuroNet_Buffer(), neuroNetBufferSize);
			wcscat(text, NeuroNet_Buffer());
		}
		if (i == 0)
		{
			LoadResourceString(resourceModule, IDS_LINE_BEST, NeuroNet_Buffer(), neuroNetBufferSize);
			wcscat(text, NeuroNet_Buffer());
		}
		RichText_Read(text, static_cast<unsigned int>(wcslen(text)), list, false);
	}
}
