#include <stdio.h>
#include <wchar.h>
#include <windows.h>

#include <algorithm>
#include <list>
#include <vector>

#include <Common/Archetype.h>
#include <Common/BaseData.h>
#include <Common/BaseDataList.h>
#include <Common/CEqObj.h>
#include <Common/CLoot.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/Common.h>
#include <Common/GoodInfo.h>
#include <Common/GoodInfoList.h>
#include <Common/GoodList.h>
#include <Common/INI_Reader.h>
#include <Common/ObjectType.h>
#include <Common/RenderDisplayList.h>
#include <Common/Reputation.h>
#include <Common/StyleNode.h>
#include <Common/Universe.h>
#include <x86math/3dMath.h>

#include "Interface/ButtonControl.h"
#include "Interface/RichTextWin.h"
#include "Interface/TextControl.h"
#include "Interface/WinFactory.h"
#include "cmn/ResourceString.h"
#include "cmn/WString.h"
#include "gf/LocationController.h"
#include "gf/LocationMarket.h"
#include "nn/InfocardMap.h"
#include "nn/NN_Help.h"
#include "nn/NN_Inventory.h"
#include "nn/NN_NavMap.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/SortedGood.h"
#include "space/ClientHandlers.h"
#include "space/GameObject.h"
#include "space/HUD_Core.h"
#include "space/HUD_Waypoint.h"
#include "space/ObjDB.h"
#include "space/Space.h"

/*
 * nn/NN_Help.cpp
 *
 * The neural net's help window (the information button): in space the
 * player's target - its name, pilot, attitude, hull and shield, group and
 * faction, waypoint or objective, the base's trade - or, without a target,
 * the system, the sector and the zone the player is in; docked the base's
 * name, infocard and trade. The base trade text is also the nav map's
 * (NN_Help_AppendBaseTrade), and the solars missions create
 * (Universe\MissionCreatedSolars.ini) are kept here for the nav map.
 *
 * The neural net's text buffers, which its windows and the HUD share, are
 * defined here too.
 */

int neuroNetBufferSize = 4096;
unsigned short neuroNetBuffer[4096];
unsigned short neuroNetText[4096];

namespace
{
	WINFACTORY<NN_Help> factory("NN_Help");

	// The trade's parts: their headings; the line when a part is empty.
	const unsigned int IDS_TRADE_DEAR = 0x667;
	const unsigned int IDS_TRADE_CHEAP = 0x668;
	const unsigned int IDS_TRADE_SHIPS = 0x669;
	const unsigned int IDS_TRADE_EQUIPMENT = 0x66A;
	const unsigned int IDS_TRADE_NONE = 0x67B;

	// The player's target when the window opened in space: shown by setup,
	// then forgotten.
	unsigned int targetID = 0;
	bool hasTarget = false;

	// Universe\MissionCreatedSolars.ini's [MissionCreatedSolar] blocks: a
	// base, its position, its infocard (read once).
	struct MissionCreatedSolar
	{
		unsigned int base;
		Vector position;
		int infocard;
	};

	std::vector<MissionCreatedSolar> missionCreatedSolars;
	bool missionCreatedSolarsRead = false;

	void ReadMissionCreatedSolars()
	{
		if (missionCreatedSolarsRead)
			return;
		missionCreatedSolarsRead = true;

		char path[MAX_PATH];
		GetFileSysPath(path, "Universe\\MissionCreatedSolars.ini", nullptr);
		INI_Reader ini;
		if (!ini.open(path, false))
			return;
		while (ini.read_header())
		{
			if (!ini.is_header("MissionCreatedSolar"))
				continue;
			// An entry for every complete base / pos / ids_info triple.
			bool hasBase = false;
			bool hasPos = false;
			bool hasInfo = false;
			MissionCreatedSolar solar;
			while (ini.read_value())
			{
				if (ini.is_value("base"))
				{
					solar.base = CreateID(ini.get_value_string());
					hasBase = true;
				}
				else if (ini.is_value("ids_info"))
				{
					solar.infocard = static_cast<int>(ini.get_value_float(0));
					hasInfo = true;
				}
				else if (ini.is_value("pos"))
				{
					solar.position = ini.get_vector();
					hasPos = true;
				}
				if (hasBase && hasInfo && hasPos)
				{
					missionCreatedSolars.push_back(solar);
					hasBase = false;
					hasPos = false;
					hasInfo = false;
				}
			}
		}
	}

	// A text appended to the display list as rich text (through
	// neuroNetText).
	void AppendText(RenderDisplayList& list, const wchar_t* text)
	{
		wchar_t* buffer = NeuroNet_Text();
		wcscpy(buffer, text);
		RichText_Read(buffer, wcslen(buffer), list, false);
	}

	// neuroNetText appended to the display list as rich text.
	void AppendNeuroNetText(RenderDisplayList& list)
	{
		const wchar_t* text = NeuroNet_Text();
		RichText_Read(text, wcslen(text), list, false);
	}

	// A string resource appended to neuroNetText (through neuroNetBuffer).
	void AppendString(unsigned int ids)
	{
		wchar_t* buffer = NeuroNet_Buffer();
		LoadResourceString(resourceModule, ids, buffer, neuroNetBufferSize);
		wcscat(NeuroNet_Text(), buffer);
	}

	// A percentage appended to neuroNetText. (The shipped format "%d%\n" has
	// a stray "%", which Visual C++ 6's printf dropped and the UCRT's rejects
	// as invalid: written without it.)
	void AppendPercent(int value)
	{
		wchar_t* buffer = NeuroNet_Buffer();
		swprintf(buffer, neuroNetBufferSize, L"%d\n", value);
		wcscat(NeuroNet_Text(), buffer);
	}

	// A string of at most 128 characters (empty if there is none).
	void LoadName(unsigned int ids, wchar_t* text)
	{
		if (!LoadResourceString(resourceModule, ids, text, 128))
			text[0] = 0;
	}

	// A trade part's heading: the string on a line of its own in the heading
	// style, the items in the text style after it.
	void AppendHeading(RenderDisplayList& list, unsigned int ids)
	{
		list.nodes.push_back(StyleNode(RICHTEXT_HEADING_STYLE));
		AppendText(list, L"\n");
		RichText_ReadInfocard(ids, list);
		AppendText(list, L"\n    ");
		list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
	}

	// An item's name and price.
	void AppendPricedItem(RenderDisplayList& list, unsigned int name, float price)
	{
		RichText_ReadInfocard(name, list);
		wchar_t* buffer = NeuroNet_Buffer();
		wchar_t* text = NeuroNet_Text();
		FormatNumber(buffer, static_cast<int>(price), -1);
		wcscpy(text, L" ");
		wcscat(text, buffer);
		wcscat(text, L"\n     ");
		AppendNeuroNetText(list);
	}

	// The list's goods sorted by their equipment's names, no case (a good
	// without equipment has an empty name).
	void SortGoods(std::list<const LocationMarketGood*>& goods)
	{
		std::vector<SortedGood> sorted;
		std::vector<GoodName> names(goods.size());
		int i = 0;
		for (const LocationMarketGood* good : goods)
		{
			sorted.push_back({ good, i });
			const Archetype::Equipment* equipment = Archetype::GetEquipment(Good2Arch(good->info.goodID));
			if (equipment == nullptr)
				names[i].text[0] = 0;
			else
				LoadResourceString(resourceModule, equipment->idsName, names[i].text, 64);
			i++;
		}
		std::stable_sort(sorted.begin(), sorted.end(), [&names](const SortedGood& a, const SortedGood& b)
		{
			return _wcsicmp(names[a.index].text, names[b.index].text) < 0;
		});
		goods.clear();
		for (const SortedGood& good : sorted)
			goods.push_back(good.good);
	}

	// The infocard of the player's base: the system object that is the base,
	// else the one that docks with it, else the mission-created solar's (0:
	// none); visit gets the object's visited flags.
	unsigned int FindBaseInfocard(const Universe::ISystem* system, unsigned int base, unsigned char& visit)
	{
		Universe::ISystem::Object object;
		unsigned int count = system->get_object_count();
		for (int pass = 0; pass < 2; pass++)
		{
			for (unsigned int i = 0; i < count; i++)
			{
				if (!system->get_object(i, object))
					continue;
				if ((pass == 0 ? object.baseID : object.dockWith) != base)
					continue;
				visit = object.visit;
				unsigned int ids = object.idsInfo;
				// (The shipped code reads the state uninitialised when the
				// object has none: 0 here.)
				unsigned char state = 0;
				Player_GetVisitedState(CreateID(object.nickname), state);
				visit |= state;
				if (ids != 0)
					return ids;
				break;
			}
		}

		ReadMissionCreatedSolars();
		for (const MissionCreatedSolar& solar : missionCreatedSolars)
		{
			if (solar.base == base)
				return solar.infocard;
		}
		return 0;
	}
}

bool NN_Help::setup(Win3D* parent, MsgArg param)
{
	// In space the player's target, the first time.
	if (!hasTarget && !Player_InBase())
	{
		CShip* ship = CShip::cast(Space_GetPlayer());
		if (ship != nullptr)
		{
			IObjRW* target = ship->get_target();
			if (target != nullptr)
			{
				targetID = target->get_id();
				hasTarget = true;
			}
		}
	}

	set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", nullptr);
	size.set(&object);
	closeButton = create_button_control("PlayerInfoCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", nullptr,
		"ui_select_item", nullptr, Vector(0.397f, 0.238f, 0.0f), nullptr, Vector(0.018f, 0.018f, 0.0f), false, false,
		false, false, IDS_CLOSE, 0, 0);
	title = create_text("PlayerInfoTitle", "PageHeader", Vector(-0.418f, 0.256f, 0.0f), nullptr, 0.836f, 0.03f, 1.65f,
		0x389, 1, 0, true);
	text = create_rich_text("PlayerInfoText", 0.795f, 0.455f, Vector(-0.409f, 0.208f, 0.0f), true);

	if (hasTarget)
	{
		GameObject* target = ObjDB_FindByID(targetID, OBJDB_ANY);
		if (target != nullptr)
			show_object(target);
		targetID = 0;
		hasTarget = false;
	}
	else
	{
		unsigned int systemName = 0;
		const Universe::ISystem* system = Universe::get_system(Player_GetSystem());
		if (system != nullptr)
			systemName = system->get_name();
		wchar_t* buffer = NeuroNet_Buffer();
		wchar_t* result = NeuroNet_Text();

		RenderDisplayList list;
		list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
		if (Player_InBase())
		{
			// The base and its system, the base's infocard and trade.
			unsigned int name = locationController.get_base_name();
			if (name != 0 && systemName != 0)
			{
				wchar_t format[64];
				wchar_t* second = buffer + neuroNetBufferSize / 2;
				LoadResourceString(resourceModule, 0x55C, format, _countof(format));
				LoadResourceString(resourceModule, name, buffer, neuroNetBufferSize / 2);
				LoadResourceString(resourceModule, systemName, second, neuroNetBufferSize / 2);
				swprintf(result, neuroNetBufferSize, format, buffer, second);
				AppendNeuroNetText(list);

				unsigned char visit = 0;
				unsigned int base = *Player_GetBase();
				unsigned int ids = FindBaseInfocard(system, base, visit);
				if (ids != 0)
				{
					AppendText(list, L"\n\n");
					RichText_ReadInfocard(ids, list);
					const InfocardMapEntry* entry;
					if (InfocardMap_Find(ids, entry))
					{
						bool goods = (visit & VISITED_COMMODITIES) && entry->flag2;
						bool equipment = (visit & VISITED_EQUIPMENT) && entry->flag1;
						bool ships = (visit & VISITED_SHIPS) && entry->flag3;
						NN_Help_AppendBaseTrade(list, base, goods, equipment, ships);
						if ((visit & VISITED_INFO) && entry->infocard != 0)
						{
							AppendText(list, RICHTEXT_PARAGRAPH);
							RichText_ReadInfocard(entry->infocard, list);
						}
					}
				}
			}
		}
		else
		{
			// The system, the sector, the zone and its infocard.
			GameObject* player = Space_GetPlayer();
			if (player != nullptr)
			{
				LoadResourceString(resourceModule, systemName, buffer, neuroNetBufferSize);
				wcscpy(result, buffer);
				LoadResourceString(resourceModule, 0x561, buffer, neuroNetBufferSize);
				wcscat(result, buffer);
				NavMap_GetGridSquare(player->get_position(), buffer, neuroNetBufferSize);
				wcscat(result, buffer);
				AppendNeuroNetText(list);
				const Universe::IZone* zone = NavMap_FindZone(system, player->get_position(), true, false, false);
				if (zone != nullptr)
				{
					AppendText(list, L"\n\n");
					RichText_ReadInfocard(zone->get_name(), list);
					AppendText(list, RICHTEXT_PARAGRAPH);
					RichText_ReadInfocard(zone->get_ids_info(), list);
				}
			}
		}
		text->clear();
		text->append(list);
	}

	set_offset(Vector(0.0f, 0.0f, 0.0f));
	move_to(transform.translation);
	return WinControl::setup(parent, param);
}

int NN_Help::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message == WIN_CLICKED && arg1 == reinterpret_cast<MsgArg>(closeButton))
	{
		NeuroNet_CloseWindow();
		return 1;
	}
	return 0;
}

bool NN_Help::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	// The neural net closed.
	if (command == WIN_COMMAND_HIDE)
	{
		Win3D_SetParent(this, nullptr);
		Win3D_Destroy(this);
		return true;
	}
	return WinControl::handle_command(command, arg1, arg2);
}

void NN_Help::show_object(GameObject* object)
{
	if (object == nullptr)
		return;
	CSimple* simple = CSimple::cast(object->cobj);
	if (simple == nullptr)
		return;

	wchar_t* buffer = NeuroNet_Buffer();
	wchar_t* result = NeuroNet_Text();
	unsigned int infocard = 0;
	unsigned int type = simple->type;
	RenderDisplayList list;
	list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
	unsigned char visit = HUD_GetVisitFlags(simple);
	wchar_t name[128];

	if (!(visit & VISITED_SEEN))
	{
		// Not seen yet: its type's name and a line that it is not known.
		result[0] = 0;
		LoadName(HUD_GetTypeName(simple), name);
		wcscat(result, name);
		CharUpperW(result);
		title->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(result), 0);
		LoadResourceString(resourceModule, 0xD6EF, result, neuroNetBufferSize);
		AppendNeuroNetText(list);
	}
	else
	{
		result[0] = 0;
		LoadName(Ship_GetObjectName(simple), name);
		wcscat(result, name);
		CharUpperW(result);
		title->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(result), 0);

		result[0] = 0;
		GameObject* player = Space_GetPlayer();
		WString pilot;
		Ship_GetPilotName(simple, pilot);
		if (!pilot.empty())
		{
			AppendString(0x454);
			wcscat(result, pilot.str);
			wcscat(result, L"\n");
		}

		// The attitude to the player (ships and stations).
		if (player != nullptr && (type & (OBJ_SHIPS | OBJ_STATION)))
		{
			int attitude = NeuroNet_GetAttitude(player, object);
			AppendString(0x455);
			switch (attitude)
			{
			case -1:
				AppendString(0x466);
				break;
			case 0:
				AppendString(0x467);
				break;
			case 1:
				AppendString(0x468);
				break;
			}
			wcscat(result, L"\n");
		}

		// A ship's hull, shield, group and faction.
		if (type & OBJ_SHIPS)
		{
			float max = simple->get_max_hit_pts();
			AppendString(0x457);
			AppendPercent(static_cast<int>(simple->get_hit_pts() / max * 100.0f));
			if ((simple->objectClass & CObject::CEQOBJ_MASK) == CObject::CEQOBJ_MASK)
			{
				float capacity = 0.0f;
				float strength = 0.0f;
				HUD_GetShieldPoints(static_cast<CEqObj*>(simple), &capacity, &strength, nullptr);
				if (capacity > 0.0f)
				{
					AppendString(0x464);
					AppendPercent(static_cast<int>(strength / capacity * 100.0f));
				}
			}
			if ((simple->objectClass & CObject::CSHIP_OBJECT) == CObject::CSHIP_OBJECT)
			{
				CShip* ship = static_cast<CShip*>(simple);
				unsigned int group = ship->get_group_name();
				if (group != 0)
				{
					AppendString(0x456);
					wchar_t groupName[128];
					LoadName(group, groupName);
					wcscat(result, groupName);
					wcscat(result, L"\n");
					unsigned int affiliation;
					Reputation::Vibe::GetAffiliation(ship->get_vibe(), affiliation, false);
					unsigned int ids = Reputation::get_info_card(affiliation);
					if (ids > 0)
					{
						wcscat(result, L"\n");
						infocard = ids;
					}
				}
			}
		}

		// A waypoint: the player's own (its number) or a mission objective's.
		if (type & OBJ_WAYPOINT)
		{
			bool isPlayer;
			int index;
			if (hudWaypoint->get_waypoint(isPlayer, index))
			{
				if (isPlayer)
				{
					AppendString(0x465);
					swprintf(buffer, neuroNetBufferSize, L"%d\n", index + 1);
					wcscat(result, buffer);
				}
				else
				{
					MissionObjective* objective = Player_GetObjective(index);
					if (objective != nullptr)
					{
						objective->text.sprintf(neuroNetBuffer, neuroNetBufferSize);
						wcscat(result, buffer);
						wcscat(result, L"\n");
					}
				}
			}
		}

		// A loot: the whole text as the title, the contents' infocard.
		if (type & OBJ_LOOT)
		{
			title->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(result), 0);
			CLoot* loot = CLoot::cast(object->cobj);
			if (loot != nullptr)
			{
				const Archetype::Equipment* contents = loot->contents_arch();
				if (contents != nullptr)
				{
					const GoodInfo* info = GoodList::find_by_archetype(contents->get_id());
					if (info != nullptr)
						infocard = info->idsInfo;
					else
						infocard = contents->idsInfo;
				}
			}
		}

		if (result[0] != 0)
			AppendNeuroNetText(list);
		if (infocard > 0)
			RichText_ReadInfocard(infocard, list);

		// Its faction's infocard and, for a base's object, the base's trade.
		CEqObj* eqobj = CEqObj::cast(object->cobj);
		if (eqobj != nullptr)
		{
			unsigned int ids = 0;
			Reputation::Vibe::GetInfocard(eqobj->get_vibe(), ids);
			if (ids != 0)
			{
				RichText_ReadInfocard(ids, list);
				AppendText(list, L"\n");
				unsigned int base = eqobj->base;
				const InfocardMapEntry* entry;
				if (InfocardMap_Find(ids, entry) && base != 0)
				{
					bool goods = (visit & VISITED_COMMODITIES) != 0;
					bool equipment = (visit & VISITED_EQUIPMENT) != 0;
					bool ships = (visit & VISITED_SHIPS) != 0;
					NN_Help_AppendBaseTrade(list, base, goods, equipment, ships);
					AppendText(list, L"\n");
					if ((visit & VISITED_INFO) && entry->infocard != 0)
					{
						RichText_ReadInfocard(entry->infocard, list);
						AppendText(list, L"\n");
					}
				}
			}
		}
	}

	text->clear();
	text->append(list);
	text->scroll_to_start();
}

void NN_Help_AppendBaseTrade(RenderDisplayList& list, unsigned int base, bool goods, bool equipment, bool ships)
{
	BaseData* data = BaseDataList_get()->get_base_data(base);
	if (data == nullptr || (!goods && !equipment && !ships))
		return;
	list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
	LocationMarket market;
	market.init(data->get_price_variance(), data);

	// The ships for sale: the ships of the packages' hulls.
	if (ships)
	{
		AppendHeading(list, IDS_TRADE_SHIPS);
		std::list<const LocationMarketGood*> packages;
		market.find_goods(packages, GoodInfo::SHIP);
		int count = 0;
		for (const LocationMarketGood* package : packages)
		{
			const GoodInfo* packageInfo = GoodList::find_by_id(package->info.goodID);
			const GoodInfo* hull = packageInfo != nullptr ? GoodList::find_by_id(packageInfo->hullGoodID) : nullptr;
			const Archetype::Ship* ship = hull != nullptr ? Archetype::GetShip(hull->shipGoodID) : nullptr;
			if (ship == nullptr)
				continue;
			RichText_ReadInfocard(ship->idsName, list);
			AppendText(list, L"\n     ");
			count++;
		}
		if (count == 0)
			RichText_ReadInfocard(IDS_TRADE_NONE, list);
	}

	if (goods)
	{
		// The commodities sold cheap: the price at most the good's good buy
		// price, by name.
		AppendHeading(list, IDS_TRADE_CHEAP);
		std::list<const LocationMarketGood*> sold;
		market.find_goods(sold, GoodInfo::COMMODITY);
		SortGoods(sold);
		int count = 0;
		for (const LocationMarketGood* good : sold)
		{
			if (good->count <= 0)
				continue;
			unsigned int arch = Good2Arch(good->info.goodID);
			const Archetype::Equipment* item = Archetype::GetEquipment(arch);
			const GoodInfo* info = GoodList::find_by_archetype(arch);
			if (item == nullptr || info == nullptr)
				continue;
			float price = market.get_price(info->goodID);
			if (price <= info->goodBuyPrice)
			{
				AppendPricedItem(list, item->idsName, price);
				count++;
			}
		}
		if (count == 0)
			RichText_ReadInfocard(IDS_TRADE_NONE, list);

		// The goods bought dear: every good whose price is at least its good
		// sell price.
		AppendHeading(list, IDS_TRADE_DEAR);
		count = 0;
		for (const GoodInfo* good : GoodList_get()->goods)
		{
			if (good->archID == 0)
				continue;
			const Archetype::Equipment* item = Archetype::GetEquipment(good->archID);
			const GoodInfo* info = GoodList::find_by_archetype(good->archID);
			if (item == nullptr || info == nullptr)
				continue;
			float price = market.get_price(info->goodID);
			if (price >= info->goodSellPrice)
			{
				AppendPricedItem(list, item->idsName, price);
				count++;
			}
		}
		if (count == 0)
			RichText_ReadInfocard(IDS_TRADE_NONE, list);
	}

	// The equipment for sale, by name (no ammunition).
	if (equipment)
	{
		AppendHeading(list, IDS_TRADE_EQUIPMENT);
		int count = 0;
		std::list<const LocationMarketGood*> items;
		market.find_goods(items, GoodInfo::EQUIPMENT);
		SortGoods(items);
		for (const LocationMarketGood* good : items)
		{
			if (good->count <= 0)
				continue;
			const Archetype::Equipment* item = Archetype::GetEquipment(Good2Arch(good->info.goodID));
			if (item != nullptr && item->get_hp_type() != HP_AMMO)
			{
				RichText_ReadInfocard(item->idsName, list);
				AppendText(list, L"\n     ");
				count++;
			}
		}
		if (count == 0)
			RichText_ReadInfocard(IDS_TRADE_NONE, list);
	}
}

bool NN_Help_FindMissionSolar(unsigned int base, Vector& position, int& infocard)
{
	ReadMissionCreatedSolars();
	for (const MissionCreatedSolar& solar : missionCreatedSolars)
	{
		if (solar.base == base)
		{
			position = solar.position;
			infocard = solar.infocard;
			return true;
		}
	}
	return false;
}
