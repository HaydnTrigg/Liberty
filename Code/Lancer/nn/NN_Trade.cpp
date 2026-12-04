#include <stdio.h>
#include <wchar.h>

#include <memory>
#include <vector>

#include <windows.h>

#include <Common/Archetype.h>
#include <Common/CShip.h>
#include <Common/CacheString.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>
#include <RendComp/IRenderer.h>
#include <RP9/RenderPipeline.h>
#include <Server/IServer.h>

#include "cmn/CliArch.h"
#include "cmn/EngineCamera.h"
#include "cmn/OpenGL.h"
#include "cmn/ResourceString.h"
#include "cmn/Timing.h"
#include "cmn/WString.h"
#include "Interface/ButtonControl.h"
#include "Interface/CargoBarControl.h"
#include "Interface/RichTextWin.h"
#include "Interface/ScrollControl.h"
#include "Interface/ShipViewControl.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/Win3D.h"
#include "Interface/WinFactory.h"
#include "network/ServerConnect.h"
#include "nn/NN_Chat.h"
#include "nn/NN_Messaging.h"
#include "nn/NN_Trade.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/ClientHandlers.h"
#include "space/HUD_Status.h"
#include "space/HUD_Target.h"
#include "space/ObjDB.h"
#include "space/Space.h"

/*
 * nn/NN_Trade.cpp
 *
 * The trade window between two players (NN_Trade) and its three lists
 * (CTradeEquipList): on the left the player's cash and cargo, in the middle
 * what he offers, on the right what the other player offers. A line of the
 * player's list or of the middle is picked to move some of it across (the
 * quantity's slider, or the amount typed); the server is told each change
 * (IServer's trade calls) and tells the other player's through IClientImpl.
 * The cargo bars show what both ships would hold after the trade.
 *
 * EquipDesc::selected (Common only copies it) marks the item picked or
 * shown in an infocard.
 */

int tradeRequests = 0;
NN_Trade* tradeWindow = nullptr;

namespace
{
	WINFACTORY<NN_Trade> factory("NN_Trade");

	// A nanobot or shield battery limit of none.
	const int NO_LIMIT = 50000000;

	const unsigned int IDS_TRADE_TITLE = 0x754;
	const unsigned int IDS_CARGO = 0x755;
	const unsigned int IDS_ACCEPT_TRADE = 0x756;
	const unsigned int IDS_GIVE = 0x757;
	const unsigned int IDS_TAKE = 0x758;
	const unsigned int IDS_ACCEPTED = 0x759;
	const unsigned int IDS_NOT_ACCEPTED = 0x75A;

	// The dealer's voice line when the other ship cannot take more.
	unsigned int InsufficientCargoSpaceLine()
	{
		static const unsigned int line = CreateID("insufficient_cargo_space");
		return line;
	}

	// The quantity text's cursor: shown, and the time since it changed.
	bool cursorShown = true;
	float cursorTime = 0.0f;

	// The controls of the lines are named by their kind and a running number
	// ("IconFrame-000012").
	int controlCount = 0;

	struct ControlName
	{
		explicit ControlName(const char* kind)
		{
			sprintf(text, "%s-%06d", kind, controlCount);
			controlCount++;
		}

		operator const char*() const
		{
			return text;
		}

		char text[64];
	};

	// How an item is shown: its good's icon (not for the infocard's model) or
	// its shop archetype with the good's material library (else its
	// archetype's first), its name and infocard; without a good, its
	// equipment archetype's own model and strings.
	void GetItemArt(const EquipDesc& item, CacheString& model, CacheString& material, unsigned int& idsName,
		unsigned int& idsInfo, bool shop)
	{
		const GoodInfo* good = GoodList::find_by_archetype(item.get_arch_id());
		model.clear();
		material.clear();
		const Archetype::Equipment* equipment = Archetype::GetEquipment(item.get_arch_id());
		if (good != nullptr)
		{
			if (good->itemIcon.value != nullptr && !shop)
				model = good->itemIcon;
			else
			{
				model = good->shopArchetype;
				if (good->materialLibrary.value != nullptr)
					material = good->materialLibrary;
				else if (equipment != nullptr)
				{
					const Archetype::CliRoot* cli = static_cast<const Archetype::CliRoot*>(equipment->cliObj);
					if (cli != nullptr && !cli->materialLibs.empty())
						material = cli->materialLibs[0].file;
				}
			}
			idsName = good->idsName;
			idsInfo = good->idsInfo;
		}
		else if (equipment != nullptr)
		{
			model = equipment->archName;
			const Archetype::CliRoot* cli = static_cast<const Archetype::CliRoot*>(equipment->cliObj);
			if (cli != nullptr && !cli->materialLibs.empty())
				material = cli->materialLibs[0].file;
			idsName = equipment->idsName;
			idsInfo = equipment->idsInfo;
		}
	}

	// Every half second a bar at the text's end shown or taken off.
	void BlinkCursor(TextControl* text)
	{
		cursorTime += static_cast<float>(Timing_GetDelta());
		if (cursorTime > 0.5f)
		{
			cursorTime = 0.0f;
			cursorShown = !cursorShown;
		}
		const wchar_t* str = text->get_text();
		int last = static_cast<int>(wcslen(str)) - 1;
		if (last >= 0 && (str[last] == L'|') != cursorShown)
		{
			WString s;
			if (cursorShown)
			{
				s = str;
				s.append(L"|");
			}
			else
				s.assign(str, last);
			text->set_text(s);
		}
	}

	// The part of a cargo bar beyond the fill (0 - 1) covered by a quad in
	// the bar's place with the depth test passing always, then the bar's
	// model drawn again. (As shipped: the quad is black and blended as
	// one + inverse source colour, which leaves the screen as it was.)
	void DrawCargoFill(StaticControl* bar, double fill)
	{
		if (fill > 1.0)
			fill = 1.0;
		bar->customColors = true;
		const WinSize& size = bar->size;
		float x = static_cast<float>(size.x * fill * 2.0 - size.x);
		DALib::Pipeline->set_render_state(D3DRS_ZENABLE, TRUE);
		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_ALWAYS);
		DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, TRUE);
		Transform transform = DALib::Engine->get_transform(bar->object.instance);
		glWorldTransform(nullptr, transform);
		glDisable(GL_TEXTURE_2D);
		glEnable(GL_BLEND);
		glBlendFunc(GL_ONE, D3DBLEND_INVSRCCOLOR);
		glColor4ub(0, 0, 0, 10);
		glBegin(GL_QUADS);
		glVertex3f(size.x, size.y, 0.0f);
		glVertex3f(size.x, -size.y, 0.0f);
		glVertex3f(x, -size.y, 0.0f);
		glVertex3f(x, size.y, 0.0f);
		glEnd();
		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
		DALib::Renderer->render_instance(&interfaceCamera, bar->object.instance, 1.0f, 0, nullptr, nullptr);
		glDisable(GL_BLEND);
	}
}

// ---- CTradeEquipListLine ---------------------------------------------------

// A line of a list: the item's icon in its frame, its name and count, a
// cargo bar of its health, an infocard button when the list has them. Each
// control's userData2 is the line (the window's handle_message finds it so).
class CTradeEquipListLine
{
public:
	// The line's controls made under the window at the position; owner:
	// the list (nullptr: the middle line, above the quantity's controls).
	CTradeEquipListLine(CTradeEquipList* owner, WinControl* parent, const Vector& position);
	virtual ~CTradeEquipListLine()
	{
	}

	void hide();
	// Shown, the icon enabled; the infocard button stays hidden.
	void show();
	// The frames drawn yellow while pressed and blinking under the mouse.
	void highlight(bool on);
	// The item shown (the money: the credits' icon), its count; the frames
	// selected with the item's mark.
	void set_item(EquipDesc* desc);
	// The controls drawn in front of the others (2: the item picked, 1: under
	// the mouse, 0).
	void set_order(unsigned int order);

	// A line past the items: emptied and hidden.
	void clear()
	{
		iconMesh->handle_message(WIN_SET_MODEL,
			reinterpret_cast<MsgArg>("interface\\multiplayer\\trade\\TRADE_item_view.3db"), 0);
		itemName->handle_message(TEXT_SET_IDS, 0, 0);
		itemCount->handle_message(TEXT_SET_IDS, 0, 0);
		shown = false;
		hide();
	}

	// Only the icon, its frame and the cargo bar shown (the money's icon
	// disabled), the frames highlighted: the list's infocard is open.
	void show_icon()
	{
		hide();
		iconFrame->handle_message(WIN_HIDE, 0, 0);
		iconMesh->handle_message(WIN_HIDE, 0, 0);
		cargoBar->handle_message(WIN_HIDE, 0, 0);
		if (item != nullptr && !item->archID)
		{
			iconFrame->handle_message(WIN_DISABLE, 1, 0);
			iconMesh->handle_message(WIN_DISABLE, 1, 0);
		}
		highlight(true);
	}

	CTradeEquipList* owner;
	ButtonControl* iconFrame;
	ButtonControl* infoFrame;
	ButtonControl* infocard;		// nullptr: the list has none
	StaticControl* iconMesh;
	TextControl* itemName;
	TextControl* itemCount;
	CargoBarControl* cargoBar;
	EquipDesc* item;				// the item shown (nullptr: none)
	bool shown;
};

// ---- CTradeEquipList -------------------------------------------------------

// A list of the trade: its items (and its money as an item of archetype 0),
// its lines and their scroll bar.
class CTradeEquipList
{
public:
	// Its lines from the window's hardpoint down (each one info frame high),
	// its scroll bar on the window's hardpoints (the middle's model for four
	// lines, the inventory's otherwise); infocards: the lines have infocard
	// buttons; highlightFrames: the frames highlight.
	CTradeEquipList(WinControl* parent, const char* hardpoint, const char* backHp, const char* prevHp,
		const char* nextHp, const char* thumbHp0, const char* thumbHp1, int lineCount, bool infocards,
		bool highlightFrames);
	virtual ~CTradeEquipList()
	{
	}

	// The money: the money item's count set (added for some, taken out for
	// none), the lines shown again; the amount returned.
	int set_money(int amount);
	// The money changed by an amount.
	int add_money(int amount)
	{
		return set_money(money.count + amount);
	}
	// The player's cash and cargo (not the mounted or temporary items).
	void fill_from_player();
	// The lines shown again: -1 each line from the first shown on (the lines
	// past the items emptied), else the line of that item if it is shown.
	void refresh(int index = -1);
	// The scroll bar's range: the items beyond the lines.
	void update_range();

	// An item added - a copy, not marked, combined with its like if it can
	// be; the cargo, the range, the lines.
	void add_item(const EquipDesc& item)
	{
		EquipDesc desc = item;
		desc.selected = false;
		items.add_equipment_item(desc, arch_is_combinable(desc.archID));
		cargo = items.get_cargo_space_occupied();
		update_range();
		refresh();
	}

	// Some of an item taken out; the cargo, the range, the lines. The item if
	// some of it is left (nullptr: it is gone, and no longer the one shown).
	EquipDesc* remove_item(unsigned short id, int count)
	{
		EquipDesc* found = items.find_equipment_item(id);
		items.remove_equipment_item(id, count);
		cargo = items.get_cargo_space_occupied();
		EquipDesc* left = items.find_equipment_item(id);
		if (left == nullptr && selected == found)
			selected = nullptr;
		update_range();
		refresh();
		return left != nullptr ? found : nullptr;
	}

	void hide()
	{
		for (const auto& line : lines)
			line->hide();
		scrollBar->handle_message(WIN_HIDE, 1, 0);
	}

	void show()
	{
		for (const auto& line : lines)
			line->show();
		scrollBar->handle_message(WIN_HIDE, 0, 0);
	}

	// The item shown in the infocard (nullptr: none).
	EquipDesc* get_selected() const
	{
		return selected;
	}

	void deselect()
	{
		if (selected != nullptr)
		{
			selected->selected = false;
			selected = nullptr;
		}
	}

	ScrollControl* scrollBar;
	WinControl* parent;
	std::vector<std::unique_ptr<CTradeEquipListLine>> lines;
	EquipDescList items;
	int firstLine;				// the first item shown (the scroll bar's position)
	int lineCount;				// the lines shown at once
	EquipDesc money;			// its count the money
	EquipDesc* selected;		// shown in the infocard
	bool infocards;				// its lines have infocard buttons
	bool iconsOnly;				// only the icons shown (its infocard is open)
	bool highlightFrames;
	double cargo;				// the cargo space its items take
};

CTradeEquipListLine::CTradeEquipListLine(CTradeEquipList* owner, WinControl* parent, const Vector& position) :
	owner(owner), item(nullptr), shown(false)
{
	const Vector zero(0.0f, 0.0f, 0.0f);
	Vector base(position.x + 0.029f, position.y, position.z);
	if (owner != nullptr && owner->infocards)
	{
		infocard = parent->create_button_control(ControlName("InfoCard"),
			"interface\\multiplayer\\trade\\TRADE_question.3db", "interface\\multiplayer\\trade\\TRADE_question.3db",
			nullptr, nullptr, base + Vector(0.119f, 0.021f, 0.0f), nullptr, zero, false, false, false, true, 0, 0, 0);
		infocard->userData2 = reinterpret_cast<intptr_t>(this);
		infocard->size.set(&infocard->object);
		infocard->pickOrder = 1000;
		infocard->handle_message(WIN_HIDE, 1, 0);
	}
	else
		infocard = nullptr;
	infoFrame = parent->create_button_control(ControlName("InfoFrame"),
		"interface\\multiplayer\\trade\\TRADE_plyr_item_info.3db",
		"interface\\multiplayer\\trade\\TRADE_plyr_item_info.3db", nullptr, nullptr, base, nullptr, zero, true, false,
		false, true, 0, 0, 0);
	infoFrame->userData2 = reinterpret_cast<intptr_t>(this);
	infoFrame->size.set(&infoFrame->object);
	iconFrame = parent->create_button_control(ControlName("IconFrame"),
		"interface\\multiplayer\\trade\\TRADE_item_view.3db", "interface\\multiplayer\\trade\\TRADE_item_view.3db",
		nullptr, nullptr, base - Vector(0.175f, 0.0f, 0.0f), nullptr, zero, true, false, false, true, 0, 0, 0);
	iconFrame->userData2 = reinterpret_cast<intptr_t>(this);
	iconFrame->drawWire = true;
	iconFrame->size.set(&iconFrame->object);
	iconMesh = parent->create_static(ControlName("IconMesh"), "interface\\multiplayer\\trade\\TRADE_item_view.3db",
		base - Vector(0.175f, 0.0f, 0.0f), nullptr, zero, false, false, false, true, false, true, true, 100, 0, false,
		zero);
	iconMesh->userData1 = reinterpret_cast<intptr_t>(iconMesh);
	iconMesh->userData2 = reinterpret_cast<intptr_t>(this);
	iconMesh->size.set(&iconMesh->object);
	infoFrame->userData1 = reinterpret_cast<intptr_t>(iconMesh);
	itemName = parent->create_text(ControlName("ItemName"), "ItemName", base - Vector(0.01f, 0.0f, 0.0f), nullptr,
		0.23f, 0.066f, 1.5f, 0, 0, 0, false);
	itemCount = parent->create_text(ControlName("ItemCount"), "ItemName", base + Vector(0.03f, -0.01f, 0.0f), nullptr,
		0.19f, 0.025f, 1.5f, 0, 2, 0, false);
	cargoBar = static_cast<CargoBarControl*>(Win3D_CreateWindow(ControlName("CargoBar"), "CargoBarControl", parent,
		0));
	cargoBar->size = Vector(0.0264f, 0.0032f, 0.0f);
	cargoBar->horizontal = true;
	cargoBar->offset = base - Vector(0.176f, 0.0272f, 0.0f);
	cargoBar->capacity = 100.0f;
	cargoBar->used = 100.0f;
	cargoBar->color = RGBA(0, 200, 0, 255);
	cargoBar->handle_message(WIN_SET_RENDER_FLAGS, 0x10000, 0);
}

void CTradeEquipListLine::hide()
{
	iconFrame->handle_message(WIN_HIDE, 1, 0);
	iconMesh->handle_message(WIN_HIDE, 1, 0);
	infoFrame->handle_message(WIN_HIDE, 1, 0);
	cargoBar->handle_message(WIN_HIDE, 1, 0);
	itemName->handle_message(WIN_HIDE, 1, 0);
	itemCount->handle_message(WIN_HIDE, 1, 0);
	if (infocard != nullptr)
		infocard->handle_message(WIN_HIDE, 1, 0);
}

void CTradeEquipListLine::show()
{
	iconFrame->handle_message(WIN_HIDE, 0, 0);
	iconFrame->handle_message(WIN_DISABLE, 0, 0);
	iconMesh->handle_message(WIN_HIDE, 0, 0);
	iconMesh->handle_message(WIN_DISABLE, 0, 0);
	infoFrame->handle_message(WIN_HIDE, 0, 0);
	cargoBar->handle_message(WIN_HIDE, 0, 0);
	itemName->handle_message(WIN_HIDE, 0, 0);
	itemCount->handle_message(WIN_HIDE, 0, 0);
	if (infocard != nullptr)
		infocard->handle_message(WIN_HIDE, 1, 0);
}

void CTradeEquipListLine::highlight(bool on)
{
	iconFrame->pressHighlight = on;
	iconFrame->hoverBlink = on;
	infoFrame->pressHighlight = on;
	infoFrame->hoverBlink = on;
}

void CTradeEquipListLine::set_order(unsigned int order)
{
	iconFrame->zOrder = order;
	iconMesh->zOrder = order;
	infoFrame->zOrder = order;
	cargoBar->zOrder = order;
	itemCount->zOrder = order;
	if (infocard != nullptr)
		infocard->zOrder = order;
}

void CTradeEquipListLine::set_item(EquipDesc* desc)
{
	show();
	if (!desc->archID)
	{
		iconMesh->handle_message(WIN_SET_MODEL,
			reinterpret_cast<MsgArg>("equipment\\models\\commodities\\nn_icons\\COMMOD_credits.3db"), 0);
		itemName->handle_message(TEXT_SET_IDS, IDS_CREDITS_PREFIX, 0);
		if (infocard != nullptr)
			infocard->handle_message(WIN_HIDE, 1, 0);
		cargoBar->used = 0.0f;
	}
	else
	{
		CacheString model;
		CacheString material;
		unsigned int idsName = 0;
		unsigned int idsInfo = 0;
		GetItemArt(*desc, model, material, idsName, idsInfo, false);
		if (model.value != nullptr)
		{
			iconMesh->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(model.value),
				reinterpret_cast<MsgArg>(material.value));
		}
		itemName->handle_message(TEXT_SET_IDS, idsName, 0);
		cargoBar->used = static_cast<float>(static_cast<int>(desc->status * 100.0));
	}
	wchar_t text[64];
	swprintf(text, 64, L"%d", desc->count);
	itemCount->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
	item = desc;
	bool selected = desc->selected;
	iconFrame->selected = selected;
	infoFrame->selected = selected;
	if (selected)
		set_order(2);
	else if (iconFrame->hover)
		set_order(1);
	else
		set_order(0);
	shown = true;
}

CTradeEquipList::CTradeEquipList(WinControl* parent, const char* hardpoint, const char* backHp, const char* prevHp,
	const char* nextHp, const char* thumbHp0, const char* thumbHp1, int lineCount, bool infocards,
	bool highlightFrames) :
	scrollBar(nullptr), parent(parent), firstLine(0), lineCount(lineCount), selected(nullptr), infocards(infocards),
	iconsOnly(false), highlightFrames(highlightFrames), cargo(0.0)
{
	money.set_count(0);
	Transform transform;
	parent->get_hardpoint_transform(hardpoint, transform);
	Vector position = transform.translation;
	lines.push_back(std::make_unique<CTradeEquipListLine>(this, parent, position));
	float step = lines.front()->infoFrame != nullptr ? lines.front()->infoFrame->size.y * 2.0f : 0.0f;
	for (int i = 1; i < lineCount; i++)
	{
		position.y -= step;
		lines.push_back(std::make_unique<CTradeEquipListLine>(this, parent, position));
	}
	const Vector zero(0.0f, 0.0f, 0.0f);
	scrollBar = parent->create_scroll_control(ControlName("ScrollBar"), lineCount == 4 ?
		"interface\\multiplayer\\trade\\TRADE_transscrollbar.3db" :
		"interface\\multiplayer\\trade\\TRADE_inventoryscrollbar.3db",
		zero, backHp, Vector(0.01f, 0.14f, 0.0f), true,
		"interface\\multiplayer\\trade\\TRADE_down_arrow.3db", zero, nextHp, Vector(0.012f, 0.009f, 0.0f), false,
		"interface\\multiplayer\\trade\\TRADE_up_arrow.3db", zero, prevHp, Vector(0.012f, 0.009f, 0.0f), false,
		"interface\\multiplayer\\trade\\TRADE_scrollhandle.3db", zero, zero, thumbHp0, thumbHp1,
		Vector(0.01f, 0.018f, 0.0f), false, 0, 0, lineCount, false, false);
	scrollBar->userData2 = reinterpret_cast<intptr_t>(this);
	refresh();
}

int CTradeEquipList::set_money(int amount)
{
	EquipDesc* desc = items.traverse_equipment_type(0, nullptr);
	if (desc != nullptr && !amount)
	{
		for (auto it = items.equip.begin(); it != items.equip.end();)
		{
			if (it->id == desc->id)
				it = items.equip.erase(it);
			else
				++it;
		}
	}
	else
	{
		if (desc == nullptr && amount)
		{
			items.equip.push_back(money);
			desc = items.traverse_equipment_type(0, nullptr);
		}
		if (amount && desc != nullptr)
			desc->set_count(amount);
	}
	money.set_count(amount);
	refresh();
	return amount;
}

void CTradeEquipList::fill_from_player()
{
	const EquipDescList* equipment = Player_GetEquipment();
	items.equip.clear();
	if (Player_GetCash())
	{
		money.set_count(Player_GetCash());
		items.equip.push_back(money);
	}
	for (const EquipDesc& desc : equipment->equip)
	{
		if (!desc.equipped && !desc.temporary)
			items.equip.push_back(desc);
	}
	refresh();
	update_range();
}

void CTradeEquipList::update_range()
{
	int range = static_cast<int>(items.equip.size()) - lineCount;
	if (range < 0)
		range = 0;
	scrollBar->handle_message(SCROLL_SET_RANGE, 0, range);
}

void CTradeEquipList::refresh(int index)
{
	if (index < 0)
	{
		auto it = items.equip.begin();
		for (int i = 0; i < firstLine; i++)
			++it;
		auto line = lines.begin();
		for (; line != lines.end() && it != items.equip.end(); ++line, ++it)
		{
			(*line)->set_item(&*it);
			if (iconsOnly)
				(*line)->show_icon();
			else
				(*line)->highlight(highlightFrames);
		}
		for (; line != lines.end(); ++line)
			(*line)->clear();
	}
	else
	{
		int row = index - firstLine;
		if (row < lineCount && row >= 0)
		{
			auto it = items.equip.begin();
			for (int i = 0; i < index; i++)
				++it;
			CTradeEquipListLine* line = lines[row].get();
			line->set_item(&*it);
			if (iconsOnly)
				line->show_icon();
			else
				line->highlight(highlightFrames);
		}
	}
}

// ---- NN_Trade --------------------------------------------------------------

NN_Trade::NN_Trade() :
	otherSide(nullptr), middle(nullptr), playerSide(nullptr), middleLine(nullptr), closeButton(nullptr),
	quantityTitle(nullptr), quantitySlider(nullptr), quantityFrame(nullptr), quantityAccept(nullptr),
	quantityReject(nullptr), quantityText(nullptr), digitTyped(false), quantity(0), playerInfoFrame(nullptr),
	playerInfoClose(nullptr), playerInfoModel(nullptr), playerInfoTitle(nullptr), playerInfoText(nullptr),
	otherInfoFrame(nullptr), otherInfoClose(nullptr), otherInfoModel(nullptr), otherInfoTitle(nullptr),
	otherInfoText(nullptr), middleMode(0), playerNameText(nullptr), otherNameText(nullptr), titleFrame(nullptr),
	titleArrow(nullptr), titleText(nullptr), playerCargoText(nullptr), playerCargoFull(nullptr),
	playerCargoEmpty(nullptr), playerCargo(0.0), playerNanobots(0), playerNanobotLimit(0), playerBatteries(0),
	playerBatteryLimit(0), otherCargoText(nullptr), otherCargoFull(nullptr), otherCargoEmpty(nullptr),
	otherCargo(0.0), otherHoldSize(0.0), otherNanobots(0), otherNanobotLimit(0), otherBatteries(0),
	otherBatteryLimit(0), nanobotsOffered(0), batteriesOffered(0), playerAcceptText(nullptr),
	otherAcceptText(nullptr), acceptTradeButton(nullptr), acceptTradeText(nullptr), pickedLine(nullptr),
	pickedItem(nullptr), otherShipID(-1), otherOwner(0), targetWasOpen(false), statusWasOpen(false),
	ownShip(nullptr), otherShip(nullptr)
{
	tradeWindow = this;
}

NN_Trade::~NN_Trade()
{
	delete middleLine;
	middleLine = nullptr;
	delete otherSide;
	otherSide = nullptr;
	delete middle;
	middle = nullptr;
	delete playerSide;
	playerSide = nullptr;
	tradeWindow = nullptr;
}

// WinControl's, on the window's plane: no z.
bool NN_Trade::get_hardpoint_transform(const char* hardpoint, Transform& transform)
{
	if (object.is_valid())
	{
		ARCHETYPE_INDEX archetype = DALib::Engine->get_instance_archetype(object.instance);
		DALib::Engine->release_archetype(archetype);
		HardpointInfo info;
		if (DALib::Hardpoint->retrieve_hardpoint_info(archetype, PartName(hardpoint), info))
		{
			transform = Transform(info.orientation, info.point);
			transform.translation += offset;
			transform.translation.z = 0.0f;
			return true;
		}
	}
	transform.set_identity();
	return false;
}

void NN_Trade::draw()
{
	NeuroNet_FlushControls();
	BlinkCursor(quantityText);
	WinControl::draw();
	if (playerCargoFull != nullptr)
		DrawCargoFill(playerCargoFull, playerCargo > 0.00001 ? playerCargo / Player_GetCargoCapacity() : 0.0);
	if (otherCargoFull != nullptr)
		DrawCargoFill(otherCargoFull, otherCargo > 0.00001 ? otherCargo / otherHoldSize : 0.0);
}

// The player's nanobots and shield batteries and their limits, the cargo the
// ship holds; the window's model and its controls; the three lists (the
// player's filled); the HUD's status and target windows closed while the
// trade is open, the chat's message window in its second layout.
bool NN_Trade::setup(Win3D* parent, MsgArg param)
{
	if (!WinControl::setup(parent, param))
		return false;
	EquipDesc* nanobots = Player_FindCargo(nanobotsID);
	EquipDesc* batteries = Player_FindCargo(batteriesID);
	if (nanobots != nullptr)
		playerNanobots = nanobots->get_count();
	if (batteries != nullptr)
		playerBatteries = batteries->get_count();
	CShip* ship = CShip::cast(Space_GetPlayer());
	if (ship != nullptr)
	{
		playerNanobotLimit = ship->shiparch()->nanobotLimit;
		playerBatteryLimit = ship->shiparch()->shieldBatteryLimit;
		if (playerBatteryLimit == -1)
			playerBatteryLimit = NO_LIMIT;
		if (playerNanobotLimit == -1)
			playerNanobotLimit = NO_LIMIT;
	}
	ownShip = ship;
	playerCargo = Player_GetCargoSpaceOccupied();
	offset = Vector(0.0f, -0.257f, 0.0f);
	const Vector zero(0.0f, 0.0f, 0.0f);
	set_model("interface\\multiplayer\\trade\\TRADE_background.cmp", nullptr);
	size.set(&object);

	titleFrame = create_static(ControlName("TitleFrame"), "Interface\\multiplayer\\trade\\TRADE_tradetitlebox.3db",
		zero, "hp_title_frame", zero, true, true, true, false, false, false, true, 0, 0, false, zero);
	titleFrame->handle_message(WIN_HIDE, 1, 0);
	titleArrow = create_static(ControlName("TitleArrow"),
		"Interface\\multiplayer\\trade\\TRADE_transactiondirection.3db", zero, "hp_title_arrow", zero, true, true,
		false, true, false, false, true, 0, 0, false, zero);
	titleText = create_text(ControlName("TitleText"), "PageHeader", zero, "hp_title_text", 0.172f, 0.051f, 2.0f,
		IDS_TRADE_TITLE, 1, 0, false);
	playerNameText = create_text(ControlName("PlayerName"), "TradePlayerName", zero, "hp_player_name", 0.415f, 0.039f,
		2.0f, 0, 1, 0, false);
	otherNameText = create_text(ControlName("TargetName"), "TradePlayerName", zero, "hp_target_name", 0.415f, 0.039f,
		2.0f, 0, 1, 0, false);
	playerNameText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(playerName), 0);
	otherNameText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(L"Target Name"), 0);
	playerAcceptText = create_text(ControlName("PlayerAcceptedText"), "SubHeader", zero, "hp_player_accepted", 0.415f,
		0.029f, 1.5f, 0, 1, 0, false);
	otherAcceptText = create_text(ControlName("TargetAcceptedText"), "SubHeader", zero, "hp_target_accepted", 0.415f,
		0.029f, 1.5f, 0, 1, 0, false);
	show_own_acceptance(false);
	show_other_acceptance(false);

	// The empty bars have the full bars' names (as shipped).
	playerCargoFull = create_static(ControlName("PlayerCargoBarFull"),
		"Interface\\multiplayer\\trade\\TRADE_cargofull.3db", zero, "hp_player_cargo_capacity", zero, true, true,
		false, true, false, false, true, 0, 0, false, zero);
	playerCargoFull->size.set(&playerCargoFull->object);
	playerCargoFull->meshColor = RGBA(255, 0, 0, 192);
	playerCargoFull->wireColor = RGBA(255, 0, 0, 192);
	playerCargoText = create_text(ControlName("PlayerCargoText"), "SubHeader", zero, "hp_player_cargo_text",
		playerCargoFull->size.x * 2.0f, 0.051f, 1.25f, IDS_CARGO, 1, 0, false);
	playerCargoEmpty = create_static(ControlName("PlayerCargoBarFull"),
		"Interface\\multiplayer\\trade\\TRADE_cargoempty.3db", zero, "hp_player_cargo_capacity", zero, true, true,
		false, true, false, false, true, 0, 0, false, zero);
	playerCargoFull->handle_message(WIN_HIDE, 1, 0);
	otherCargoFull = create_static(ControlName("TargetCargoBarFull"),
		"Interface\\multiplayer\\trade\\TRADE_cargofull.3db", zero, "hp_target_cargo_capacity", zero, true, true,
		false, true, false, false, true, 0, 0, false, zero);
	otherCargoFull->size.set(&otherCargoFull->object);
	otherCargoFull->meshColor = RGBA(255, 0, 0, 192);
	otherCargoFull->wireColor = RGBA(255, 0, 0, 192);
	otherCargoFull->handle_message(WIN_HIDE, 1, 0);
	otherCargoText = create_text(ControlName("TargetCargoText"), "SubHeader", zero, "hp_traget_cargo_text",
		otherCargoFull->size.x * 2.0f, 0.051f, 1.25f, IDS_CARGO, 1, 0, false);
	otherCargoEmpty = create_static(ControlName("TargetCargoBarFull"),
		"Interface\\multiplayer\\trade\\TRADE_cargoempty.3db", zero, "hp_target_cargo_capacity", zero, true, true,
		false, true, false, false, true, 0, 0, false, zero);

	Transform transform;
	get_hardpoint_transform("hp_center_inventory_list", transform);
	middleLine = new CTradeEquipListLine(nullptr, this, transform.translation + Vector(0.015f, -0.032f, 0.0f));
	quantityTitle = create_text(ControlName("QuantTitTxt"), "ItemName", zero, "hp_quantity_title", 0.415f, 0.051f,
		1.5f, 0, 1, 0, false);
	quantityFrame = create_static(ControlName("QuantFrame"), "Interface\\multiplayer\\trade\\TRADE_quantitybox.3db",
		zero, "hp_quantity_number_frame", zero, true, true, true, false, false, false, true, 0, 0, false, zero);
	quantityFrame->size.set(&quantityFrame->object);
	quantityText = create_text(ControlName("QuantText"), "ItemName", Vector(0.0f, 0.01f, 0.0f),
		"hp_quantity_number_frame", quantityFrame->size.x * 2.0f, quantityFrame->size.y, 1.5f, 0, 1, 0, false);
	set_money(0);
	quantityAccept = create_button_control(ControlName("QuantAccept"),
		"interface\\multiplayer\\trade\\TRADE_executetransaction.3db",
		"interface\\multiplayer\\trade\\TRADE_executetransaction.3db", nullptr, nullptr, zero, "hp_center_add_accept",
		zero, false, false, false, true, 0, 0, 0);
	quantityAccept->size.set(&quantityAccept->object);
	quantityReject = create_button_control(ControlName("QuantReject"),
		"interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
		"interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", nullptr, nullptr, zero, "hp_center_add_cancel",
		zero, false, false, false, true, 0, 0, 0);
	quantityReject->size.set(&quantityReject->object);
	quantitySlider = create_scroll_control(ControlName("QuantScrollBar"),
		"interface\\multiplayer\\trade\\TRADE_quantityscrollbar.3db", zero, "hp_center_quantity_bar", zero, true,
		"interface\\multiplayer\\trade\\TRADE_rightarrow.3db", zero, "hp_center_quantity_right", zero, false,
		"interface\\multiplayer\\trade\\TRADE_leftarrow.3db", zero, "hp_center_quantity_left", zero, false,
		"interface\\multiplayer\\trade\\TRADE_quantityscrollhandle.3db", zero, zero, "hp_center_quantity_thumb_left",
		"hp_center_quantity_thumb_right", zero, false, 0, 100, 1, false, false);
	quantitySlider->backMouse.set(&quantitySlider->backMesh);
	quantitySlider->nextbMouse.set(&quantitySlider->nextbMesh);
	quantitySlider->prevbMouse.set(&quantitySlider->prevbMesh);
	quantitySlider->thumbMouse.set(&quantitySlider->thumbMesh);
	acceptTradeButton = create_button_control(ControlName("AcceptTradeFrame"),
		"interface\\multiplayer\\trade\\TRADE_accepttradebox.3db",
		"interface\\multiplayer\\trade\\TRADE_accepttradebox.3db", nullptr, nullptr, zero, "hp_center_trade_accept",
		zero, true, false, false, true, 0, 0, 0);
	acceptTradeButton->size.set(&acceptTradeButton->object);
	acceptTradeText = create_text(ControlName("AcceptTradeText"), "ButtonText", zero, "hp_center_trade_accept",
		acceptTradeButton->size.x * 2.0f, acceptTradeButton->size.y * 2.0f, 2.0f, IDS_ACCEPT_TRADE, 1, 0, false);

	// The infocards: a frame, a close button, the item's model, its name and
	// its text (hidden).
	playerInfoFrame = create_static(ControlName("PICFrame"), "Interface\\multiplayer\\trade\\TRADE_infoframe.3db",
		Vector(0.002f, -0.007f, 0.0f), "hp_player_infocard_center", zero, false, true, true, false, false, false, true,
		0, 0, false, zero);
	playerInfoFrame->handle_message(WIN_HIDE, 1, 0);
	playerInfoClose = create_button_control(ControlName("PICClose"),
		"interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
		"interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", nullptr, nullptr, zero, "hp_player_infocard_close",
		zero, false, false, false, true, 0, 0, 0);
	playerInfoClose->size.set(&playerInfoClose->object);
	playerInfoClose->handle_message(WIN_HIDE, 1, 0);
	playerInfoModel = create_ship_view(ControlName("PICModel"), Vector(0.0f, 0.0f, 30.0f), zero,
		Vector(0.0f, 270.0f, 0.0f), Vector(0.13f, -0.047f, 0.0f), "hp_player_infocard_model", false, false,
		RGBA(0, 0, 0, 0), RGBA(0, 0, 0, 0));
	playerInfoModel->handle_message(WIN_HIDE, 1, 0);
	playerInfoModel->unknown518_7 = false;
	playerInfoTitle = create_text(ControlName("PICTitle"), "SubHeader", Vector(0.095f, 0.0125f, 0.0f),
		"hp_player_infocard_itemname", 0.255f, 0.01f, 1.5f, 0, 0, 0, false);
	playerInfoTitle->handle_message(WIN_HIDE, 1, 0);
	playerInfoText = static_cast<RichTextWin*>(Win3D_CreateWindow(ControlName("PICInfo"), "RichTextWin",
		playerInfoFrame, 0));
	playerInfoText->set_size(0.23f, 0.205f);
	playerInfoText->set_position(Vector(-0.124f, 0.0325f, 0.0f));
	playerInfoText->hide();

	otherInfoFrame = create_static(ControlName("TICFrame"), "Interface\\multiplayer\\trade\\TRADE_infoframe.3db",
		Vector(0.01f, -0.007f, 0.0f), "hp_target_infocard_center", zero, false, true, true, false, false, false, true,
		0, 0, false, zero);
	otherInfoFrame->handle_message(WIN_HIDE, 1, 0);
	otherInfoClose = create_button_control(ControlName("TICClose"),
		"interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
		"interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", nullptr, nullptr, Vector(0.01f, 0.0f, 0.0f),
		"hp_target_infocard_close", zero, false, false, false, true, 0, 0, 0);
	otherInfoClose->size.set(&otherInfoClose->object);
	otherInfoClose->handle_message(WIN_HIDE, 1, 0);
	otherInfoModel = create_ship_view(ControlName("TICModel"), Vector(0.0f, 0.0f, 30.0f), Vector(0.01f, 0.0f, 0.0f),
		Vector(0.0f, 270.0f, 0.0f), Vector(0.13f, -0.047f, 0.0f), "hp_target_infocard_model", false, false,
		RGBA(0, 0, 0, 0), RGBA(0, 0, 0, 0));
	otherInfoModel->handle_message(WIN_HIDE, 1, 0);
	otherInfoModel->unknown518_7 = false;
	otherInfoTitle = create_text(ControlName("TICTitle"), "SubHeader", Vector(0.105f, 0.0125f, 0.0f),
		"hp_target_infocard_itemname", 0.255f, 0.01f, 1.5f, 0, 0, 0, false);
	otherInfoTitle->handle_message(WIN_HIDE, 1, 0);
	otherInfoText = static_cast<RichTextWin*>(Win3D_CreateWindow(ControlName("TICInfo"), "RichTextWin",
		otherInfoFrame, 0));
	otherInfoText->set_size(0.23f, 0.205f);
	otherInfoText->set_position(Vector(-0.117f, 0.0325f, 0.0f));
	otherInfoText->hide();

	closeButton = create_button_control(ControlName("TradeClose"),
		"interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
		"interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", nullptr, nullptr, zero, "hp_tradecancel", zero,
		false, false, false, true, 0, 0, 0);
	closeButton->size.set(&closeButton->object);
	otherSide = new CTradeEquipList(this, "hp_target_inventory_list", "hp_target_scroll_bar", "hp_target_scroll_up",
		"hp_target_scroll_down", "hp_target_thumb_top", "hp_target_thumb_bottom", 5, true, false);
	playerSide = new CTradeEquipList(this, "hp_player_inventory_list", "hp_player_scroll_bar", "hp_player_scroll_up",
		"hp_player_scroll_down", "hp_player_scroll_thumb_top", "hp_player_scroll_thumb_bottom", 5, true, true);
	playerSide->fill_from_player();
	middle = new CTradeEquipList(this, "hp_center_inventory_list", "hp_center_scroll_bar", "hp_center_scroll_up",
		"hp_center_scroll_down", "hp_center_thumb_top", "hp_center_thumb_down", 5, false, true);
	set_mode(TRADE_MODE_NONE);
	set_mode(TRADE_MODE_OFFERS);
	zOrder = 1;
	if (hudStatus != nullptr)
	{
		statusWasOpen = hudStatus->shown;
		if (statusWasOpen)
			hudStatus->toggle();
	}
	if (hudTarget != nullptr)
	{
		targetWasOpen = hudTarget->shown;
		if (targetWasOpen)
			hudTarget->toggle();
	}
	Chat_SetMessageWindowLayout(1);
	return true;
}

void NN_Trade::set_money(int money)
{
	if (quantitySlider != nullptr)
	{
		if (money > quantitySlider->maxRange)
			money = quantitySlider->maxRange;
		else if (money < quantitySlider->minRange)
			money = quantitySlider->minRange;
	}
	// The digits copied from the end, a comma before each further three.
	wchar_t digits[32];
	wchar_t text[32];
	swprintf(digits, 32, L"%d", money);
	int length = static_cast<int>(wcslen(digits));
	int count = 0;
	wchar_t* out = &text[length + length / 3];
	const wchar_t* in = &digits[length - 1];
	*out = 0;
	while (length)
	{
		*--out = *in--;
		length--;
		count++;
		if (count == 3 && length)
		{
			*--out = L',';
			count = 0;
		}
	}
	quantityText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(out), 0);
	quantity = money;
}

// TRADE_MODE_QUANTITY: the line picked in the middle line with the quantity's
// controls. The slider runs from 0 to what the item has; from the player at
// most what the other ship can take - for shield batteries and nanobots its
// limit less what it has and what is offered, for ammunition its capacity
// left less what is offered, else its free hold over one unit's volume.
// When nothing fits the dealer says so and the pick is dropped.
void NN_Trade::set_mode(int mode)
{
	bool typed = mode == TRADE_MODE_QUANTITY_TYPED;
	if (typed)
		mode = TRADE_MODE_QUANTITY;
	middleMode = mode;
	switch (mode)
	{
	case TRADE_MODE_NONE:
		titleFrame->handle_message(WIN_HIDE, 1, 0);
		titleArrow->handle_message(WIN_HIDE, 1, 0);
		titleText->handle_message(WIN_HIDE, 1, 0);
		middleLine->hide();
		quantityTitle->handle_message(WIN_HIDE, 1, 0);
		quantityFrame->handle_message(WIN_HIDE, 1, 0);
		quantityAccept->handle_message(WIN_HIDE, 1, 0);
		quantityReject->handle_message(WIN_HIDE, 1, 0);
		quantityText->handle_message(WIN_HIDE, 1, 0);
		quantitySlider->handle_message(WIN_HIDE, 1, 0);
		middle->hide();
		acceptTradeButton->handle_message(WIN_HIDE, 1, 0);
		acceptTradeText->handle_message(WIN_HIDE, 1, 0);
		break;

	case TRADE_MODE_OFFERS:
		titleFrame->handle_message(WIN_HIDE, 1, 0);
		titleArrow->handle_message(WIN_HIDE, 0, 0);
		titleText->handle_message(WIN_HIDE, 0, 0);
		middleLine->hide();
		quantityTitle->handle_message(WIN_HIDE, 1, 0);
		quantityFrame->handle_message(WIN_HIDE, 1, 0);
		quantityAccept->handle_message(WIN_HIDE, 1, 0);
		quantityReject->handle_message(WIN_HIDE, 1, 0);
		quantityText->handle_message(WIN_HIDE, 1, 0);
		quantitySlider->handle_message(WIN_HIDE, 1, 0);
		middle->show();
		middle->refresh();
		acceptTradeButton->handle_message(WIN_HIDE, 0, 0);
		acceptTradeText->handle_message(WIN_HIDE, 0, 0);
		break;

	case TRADE_MODE_QUANTITY:
	{
		middle->hide();
		acceptTradeButton->handle_message(WIN_HIDE, 1, 0);
		acceptTradeText->handle_message(WIN_HIDE, 1, 0);
		titleFrame->handle_message(WIN_HIDE, 1, 0);
		titleArrow->handle_message(WIN_HIDE, 0, 0);
		titleText->handle_message(WIN_HIDE, 0, 0);
		middleLine->set_item(pickedItem);
		middleLine->show();
		quantityTitle->handle_message(WIN_HIDE, 0, 0);
		quantityFrame->handle_message(WIN_HIDE, 0, 0);
		quantityAccept->handle_message(WIN_HIDE, 0, 0);
		quantityReject->handle_message(WIN_HIDE, 0, 0);
		quantityText->handle_message(WIN_HIDE, 0, 0);
		quantitySlider->handle_message(WIN_HIDE, 0, 0);
		bool fromPlayer = pickedLine->owner == playerSide;
		int count;
		if (fromPlayer)
		{
			EquipDesc item = *pickedItem;
			item.set_count(1);
			double volume = item.get_cargo_space_occupied();
			double room = otherHoldSize != 0.0 ? otherHoldSize - otherCargo : 1000.0;
			unsigned int arch = item.get_arch_id();
			if (arch == batteriesID)
				count = otherBatteryLimit - otherBatteries - batteriesOffered;
			else if (arch == nanobotsID)
				count = otherNanobotLimit - otherNanobots - nanobotsOffered;
			else if (ownShip != nullptr && ownShip->get_ammo_capacity_remaining(arch) > -1)
			{
				int offered = 0;
				const EquipDesc* found = middle->items.find_matching_cargo(arch, 1, 1.0f);
				if (found != nullptr)
					offered = found->get_count();
				count = otherShip != nullptr ? otherShip->get_ammo_capacity_remaining(arch) - offered :
					pickedItem->get_count();
			}
			else
				count = volume != 0.0 ? static_cast<int>(room / volume) : pickedItem->get_count();
			if (count < 0)
				count = 0;
		}
		else
			count = pickedItem->get_count();
		quantitySlider->minRange = 0;
		quantitySlider->maxRange = pickedItem->get_count() < count ? pickedItem->get_count() : count;
		if (fromPlayer && pickedItem->get_count() == 1)
			quantitySlider->handle_message(WIN_HIDE, 1, 0);
		if (typed)
		{
			if (quantitySlider->scrollPosition > count)
				Messaging_Say(InsufficientCargoSpaceLine(), false);
		}
		else
			digitTyped = false;
		quantitySlider->handle_message(SCROLL_SET_POS, count, 0);
		set_money(count);
		quantityTitle->set_text_resource(fromPlayer ? IDS_GIVE : IDS_TAKE);
		if (count < 1)
		{
			Messaging_Say(InsufficientCargoSpaceLine(), false);
			drop_pick(pickedItem);
		}
		break;
	}
	}
}

void NN_Trade::drop_pick(EquipDesc* item)
{
	CTradeEquipList* side = pickedLine->owner;
	if (item != nullptr)
		item->selected = false;
	pickedLine = nullptr;
	pickedItem = nullptr;
	side->refresh();
	set_mode(TRADE_MODE_OFFERS);
}

void NN_Trade::update_cargo()
{
	GameObject* object = ObjDB_FindByID(otherShipID, OBJDB_SHIP);
	if (object != nullptr)
	{
		CShip* ship = static_cast<Ship*>(object)->get_cship();
		otherCargo = otherHoldSize - ship->get_cargo_hold_remaining() - otherSide->cargo + middle->cargo;
	}
	playerCargo = Player_GetCargoSpaceOccupied() - middle->cargo + otherSide->cargo;
}

void NN_Trade::add_other_item(const EquipDesc& item)
{
	if (otherSide != nullptr)
	{
		otherSide->add_item(item);
		update_cargo();
	}
	if (middleMode == TRADE_MODE_QUANTITY)
		set_mode(TRADE_MODE_QUANTITY_TYPED);
}

// The infocard is closed when the item it shows is taken out (some or all).
void NN_Trade::remove_other_item(const EquipDesc& item)
{
	if (otherSide != nullptr)
	{
		EquipDesc* found = otherSide->remove_item(item.get_id(), item.get_count());
		update_cargo();
		if (found == otherSide->get_selected())
		{
			show_infocard(otherSide, false);
			otherSide->deselect();
			otherSide->refresh();
		}
	}
	if (middleMode == TRADE_MODE_QUANTITY)
		set_mode(TRADE_MODE_QUANTITY_TYPED);
}

void NN_Trade::set_other_ship(unsigned int target)
{
	GameObject* object = ObjDB_FindByID(target, OBJDB_SHIP);
	otherShipID = target;
	if (object != nullptr)
	{
		CShip* ship = static_cast<Ship*>(object)->get_cship();
		otherShip = ship;
		otherHoldSize = ship->shiparch()->holdSize;
		otherCargo = otherHoldSize - ship->get_cargo_hold_remaining();
		otherNameText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(ship->get_pilot_name()), 0);
		otherOwner = ship->GetOwnerPlayer();
		otherNanobotLimit = ship->shiparch()->nanobotLimit;
		if (otherNanobotLimit == -1)
			otherNanobotLimit = NO_LIMIT;
		otherNanobots = ship->shiparch()->nanobotLimit - ship->get_repair_kit_capacity_remaining();
		otherBatteryLimit = ship->shiparch()->shieldBatteryLimit;
		if (otherBatteryLimit == -1)
			otherBatteryLimit = NO_LIMIT;
		otherBatteries = ship->shiparch()->shieldBatteryLimit - ship->get_shield_battery_capacity_remaining();
	}
}

void NN_Trade::show_other_acceptance(bool accept)
{
	otherAcceptText->handle_message(TEXT_SET_IDS, accept ? IDS_ACCEPTED : IDS_NOT_ACCEPTED, 0);
	otherAcceptText->color = accept ? RGBA(0, 255, 0, 192) : RGBA(255, 0, 0, 192);
}

void NN_Trade::show_own_acceptance(bool accept)
{
	playerAcceptText->handle_message(TEXT_SET_IDS, accept ? IDS_ACCEPTED : IDS_NOT_ACCEPTED, 0);
	playerAcceptText->color = accept ? RGBA(0, 255, 0, 192) : RGBA(255, 0, 0, 192);
}

void NN_Trade::set_other_money(unsigned int money)
{
	otherSide->set_money(money);
}

// The list shows only its icons while its infocard is open; the item's model,
// its name and infocard. The middle's line picked is marked again when it is
// the list's.
void NN_Trade::show_infocard(CTradeEquipList* side, bool show)
{
	CacheString model;
	CacheString material;
	unsigned int idsName = 0;
	unsigned int idsInfo = 0;
	if (show)
		GetItemArt(*side->get_selected(), model, material, idsName, idsInfo, true);
	if (side == playerSide || side == otherSide)
	{
		bool player = side == playerSide;
		StaticControl* frame = player ? playerInfoFrame : otherInfoFrame;
		ButtonControl* close = player ? playerInfoClose : otherInfoClose;
		ShipViewControl* view = player ? playerInfoModel : otherInfoModel;
		TextControl* title = player ? playerInfoTitle : otherInfoTitle;
		RichTextWin* text = player ? playerInfoText : otherInfoText;
		side->iconsOnly = show;
		side->refresh();
		frame->handle_message(WIN_HIDE, !show, 0);
		close->handle_message(WIN_HIDE, !show, 0);
		view->handle_message(WIN_HIDE, !show, 0);
		title->handle_message(WIN_HIDE, !show, 0);
		if (show)
		{
			// (As shipped: the other player's model is loaded without the test.)
			if (!player || model.value != nullptr)
				view->load(model, material, false, false);
			title->handle_message(TEXT_SET_IDS, idsName, 0);
			RenderDisplayList infocard;
			infocard.nodes.push_back(StyleNode(RICHTEXT_SYSTEM_STYLE));
			RichText_ReadInfocard(idsInfo, infocard);
			text->clear();
			text->append(infocard);
			text->show();
			text->show_scroll_bar(true);
		}
		else
		{
			text->hide();
			text->show_scroll_bar(false);
		}
	}
	if (pickedLine != nullptr && pickedLine->owner == side)
		pickedItem->selected = show;
}

// While the quantity is shown: backspace drops the last digit, a digit is
// added (the first one typed replaces the amount) while the amount stays
// within the slider's range.
bool NN_Trade::on_key(int key, const WinKey& state)
{
	bool handled = false;
	if (middleMode == TRADE_MODE_QUANTITY && (state.up || state.down))
	{
		if (key == VK_BACK)
		{
			if (state.up)
				quantity /= 10;
			handled = true;
		}
		else if (key >= '0' && key <= '9')
		{
			handled = true;
			if (state.up)
			{
				if (!digitTyped)
					quantity = 0;
				int amount = quantity * 10 + key - '0';
				if (amount >= quantitySlider->minRange && amount <= quantitySlider->maxRange)
					quantity = amount;
			}
		}
		digitTyped = true;
		if (handled)
		{
			quantitySlider->handle_message(SCROLL_SET_POS, quantity, 0);
			set_money(quantity);
		}
	}
	return handled;
}

int NN_Trade::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_CLICKED:
	{
		WinControl* control = reinterpret_cast<WinControl*>(arg1);
		if (control == closeButton)
		{
			g_pServer->TerminateTrade(clientID, 0);
			closeButton->handle_message(WIN_DISABLE, 1, 0);
		}
		else if (control == playerInfoClose)
		{
			show_infocard(playerSide, false);
			playerSide->deselect();
			playerSide->refresh();
		}
		else if (control == otherInfoClose)
		{
			show_infocard(otherSide, false);
			otherSide->deselect();
			otherSide->refresh();
		}
		else if (control == quantityAccept)
		{
			// The amount moves across (the server told), the picked item is
			// unmarked unless it went across whole.
			EquipDesc* item = pickedItem;
			int amount = quantitySlider->scrollPosition;
			if (!item->archID)
			{
				if (pickedLine->owner == middle)
				{
					// Money offered taken back down to the amount.
					if (amount < item->count)
					{
						int back = item->count - amount;
						if (!middle->add_money(-back))
							item = nullptr;
						playerSide->add_money(back);
						g_pServer->SetTradeMoney(clientID, middle->money.count);
					}
				}
				else if (amount)
				{
					g_pServer->SetTradeMoney(clientID, middle->money.count + amount);
					middle->add_money(amount);
					if (!playerSide->add_money(-amount))
						item = nullptr;
				}
			}
			else if (pickedLine->owner == middle)
			{
				// An item offered taken back down to the amount.
				if (amount < item->count)
				{
					EquipDesc desc = *pickedItem;
					int back = desc.count - amount;
					if (desc.archID == batteriesID)
						batteriesOffered = amount;
					else if (desc.archID == nanobotsID)
						nanobotsOffered = amount;
					if (back > 0)
					{
						desc.set_count(back);
						g_pServer->DelTradeEquip(clientID, desc);
						item = middle->remove_item(desc.id, desc.count);
						playerSide->add_item(desc);
						update_cargo();
					}
				}
			}
			else if (amount)
			{
				// The amount of the player's item offered.
				EquipDesc desc = *pickedItem;
				desc.set_count(amount);
				g_pServer->AddTradeEquip(clientID, desc);
				if (desc.archID == batteriesID)
					batteriesOffered += amount;
				else if (desc.archID == nanobotsID)
					nanobotsOffered += amount;
				middle->add_item(desc);
				item = playerSide->remove_item(desc.id, desc.count);
				update_cargo();
			}
			drop_pick(item);
		}
		else if (control == quantityReject)
			drop_pick(pickedItem);
		else if (control == acceptTradeButton)
		{
			show_own_acceptance(true);
			g_pServer->AcceptTrade(clientID, true);
		}
		else
		{
			// A line's control: its infocard (the infocard button, or any of
			// it while the list shows only its icons); else a line of the
			// player's list or of the middle picked.
			CTradeEquipListLine* line = reinterpret_cast<CTradeEquipListLine*>(control->userData2);
			if (line != nullptr && line->shown)
			{
				CTradeEquipList* side = line->owner;
				if (control == line->infocard || (side != nullptr && side->iconsOnly))
				{
					EquipDesc* desc = line->item;
					side->deselect();
					if (desc != nullptr)
					{
						side->selected = desc;
						desc->selected = true;
					}
					show_infocard(side, true);
					side->refresh();
				}
				else if (side != nullptr && side != otherSide && line->item != pickedItem)
				{
					if (pickedItem != nullptr)
						pickedItem->selected = false;
					pickedLine = line;
					pickedItem = line->item;
					pickedItem->selected = true;
					side->refresh();
					set_mode(TRADE_MODE_QUANTITY);
				}
			}
		}
		break;
	}

	case WIN_MOUSE_ENTER:
	case WIN_MOUSE_LEAVE:
	{
		// Both frames of the line take the frame's state.
		ButtonControl* control = reinterpret_cast<ButtonControl*>(arg1);
		CTradeEquipListLine* line = reinterpret_cast<CTradeEquipListLine*>(control->userData2);
		if (line != nullptr && control != line->infocard)
		{
			bool enter = message == WIN_MOUSE_ENTER;
			bool inside = control->inside;
			line->iconFrame->inside = inside;
			line->infoFrame->inside = inside;
			line->iconFrame->hover = enter;
			line->infoFrame->hover = enter;
			if (line->iconFrame->selected)
				line->set_order(2);
			else
				line->set_order(enter ? 1 : 0);
		}
		break;
	}

	case SCROLL_CHANGED:
		if (reinterpret_cast<ScrollControl*>(arg1) == quantitySlider)
		{
			if (quantity != static_cast<int>(arg2))
				set_money(static_cast<int>(arg2));
		}
		else
		{
			CTradeEquipList* side = reinterpret_cast<CTradeEquipList*>(reinterpret_cast<WinControl*>(arg1)->userData2);
			if (side != nullptr && side->firstLine != static_cast<int>(arg2))
			{
				side->firstLine = static_cast<int>(arg2);
				side->refresh();
			}
		}
		break;

	case WIN_COMMAND_HIDE:
		if (statusWasOpen && hudStatus != nullptr && !hudStatus->shown)
			hudStatus->toggle();
		if (targetWasOpen && hudTarget != nullptr && !hudTarget->shown)
			hudTarget->toggle();
		Chat_SetMessageWindowLayout(0);
		Win3D_SetParent(this, nullptr);
		Win3D_Destroy(this);
		break;
	}
	return 0;
}

bool NN_Trade::handle(int event)
{
	return true;
}
