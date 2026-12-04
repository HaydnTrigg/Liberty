#include <stdint.h>
#include <string.h>
#include <wchar.h>

#include <algorithm>
#include <vector>

#include <Common/Archetype.h>
#include <Common/CacheString.h>
#include <Common/CollisionGroupDesc.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Common/GoodInfo.h>
#include <Common/GoodInfoList.h>
#include <Common/GoodList.h>
#include <Common/HardpointSummary.h>

#include "cmn/ResourceString.h"
#include "gf/LocationController.h"
#include "gf/LocationMarket.h"
#include "Interface/CargoBarControl.h"
#include "Interface/InterfaceSound.h"
#include "Interface/ShipViewControl.h"
#include "Interface/TextControl.h"
#include "Interface/WinControl.h"
#include "nn/InventoryItems.h"
#include "nn/NN_Inventory.h"
#include "nn/NN_Messaging.h"
#include "nn/Player.h"

/*
 * nn/InventoryItems.cpp
 *
 * The inventory window's ship and its equipment (the list the window shows,
 * kept in order, and the ship view that shows where each piece is mounted),
 * and the market values of a ship and of a list of items the inventory, the
 * dealer and the ship trader offer.
 */

namespace
{
	// The hull bar's tool tip (string resource).
	const int IDS_HULL_TOOLTIP = 0x408;

	// The used price of equipment: this part of the price.
	const float USED_PRICE_FACTOR = 0.3f;
	// A ship sold back: this part of its value.
	const float SHIP_RESALE_FACTOR = 0.8f;

	// The voice line of a hold without room.
	unsigned int InsufficientCargoSpace()
	{
		static const unsigned int id = CreateID("insufficient_cargo_space");
		return id;
	}

	// An item of the list with what it is ordered by.
	struct InventorySortEntry
	{
		const EquipDesc* item;
		Archetype::Equipment* arch;
		bool mountable;			// a free hardpoint takes it, or a launcher of the list its ammunition
		bool named;				// a commodity (category 4) with a name: ordered by the name
		wchar_t name[64];
	};

	// The list's order: what is not named first - mountable before not
	// mountable, temporary items before the others, then by the archetype's
	// class and id - then the named ones by name.
	bool SortsBefore(const InventorySortEntry& a, const InventorySortEntry& b)
	{
		if (a.named != b.named)
			return b.named;
		if (a.named)
			return _wcsicmp(a.name, b.name) < 0;
		if (a.mountable != b.mountable)
			return a.mountable;
		bool temporaryA = a.item->get_temporary();
		bool temporaryB = b.item->get_temporary();
		if (temporaryA != temporaryB)
			return temporaryA;

		int typeA = a.arch != nullptr ? a.arch->get_class_type() : 0;
		int typeB = b.arch != nullptr ? b.arch->get_class_type() : 0;
		if (typeA != typeB)
			return typeA < typeB;
		return a.item->get_arch_id() < b.item->get_arch_id();
	}
}

InventoryItems::InventoryItems() : view(nullptr), name(nullptr), hull(nullptr), frame(nullptr), toggle(nullptr),
	info(nullptr), archID(0), damaged(false)
{
	reset();
}

InventoryItems::~InventoryItems()
{
}

void InventoryItems::reset()
{
	equipment.equip.clear();
	damaged = false;
	if (view != nullptr)
	{
		view->set_type(0u, false);
		view->select(-1, false, 0);
	}
}

void InventoryItems::set_ship(const EquipDescList* list, bool damaged)
{
	if (view != nullptr)
		view->reset();
	if (archID == 0)
		return;
	const Archetype::Ship* ship = Archetype::GetShip(archID);
	if (ship == nullptr)
		return;

	reset();
	this->damaged = damaged;
	if (view != nullptr)
	{
		view->set_ship(ship->archID.id, true, damaged);
		view->set_equipment(list);
	}
	sort(list);

	// The goods are marked as this list's (Inventory_GetItemsValue's owner;
	// 32-bit only, as shipped).
	for (EquipDesc& item : equipment.equip)
	{
		if (GoodList::find_by_archetype(item.get_arch_id()) != nullptr)
			item.set_owner(static_cast<int>(reinterpret_cast<intptr_t>(this)));
	}

	if (name != nullptr)
		name->set_text_resource(ship->idsName);
	if (hull != nullptr)
	{
		hull->handle_message(CARGOBAR_SET_AMOUNT, 100, static_cast<int>(Player_GetHullStatus() * 100.0f));
		hull->handle_message(WIN_SET_TOOLTIP, IDS_HULL_TOOLTIP, 0);
	}
}

void InventoryItems::get_cargo(float& capacity, float& used)
{
	capacity = 0.0f;
	used = 0.0f;
	if (archID != 0)
	{
		capacity = Archetype::GetShip(archID)->holdSize;
		used = equipment.get_cargo_space_occupied();
	}
}

bool InventoryItems::remove(EquipDesc* item, int count)
{
	if (count == 0)
		count = item->count;

	for (auto it = equipment.equip.begin(); it != equipment.equip.end(); ++it)
	{
		if (&*it != item)
			continue;

		if (static_cast<unsigned int>(count) >= static_cast<unsigned int>(item->count))
			equipment.equip.erase(it);
		else
			item->set_count(item->count - count);
		if (view != nullptr)
			view->set_equipment(&equipment);
		return true;
	}
	return false;
}

bool InventoryItems::add(EquipDesc* item, int count, bool sound)
{
	if (item == nullptr)
		return false;
	if (count == 0)
		count = item->count;

	// The item's own count is kept.
	int old = item->count;
	item->set_count(count);
	item->set_equipped(false);
	equipment.add_equipment_item(*item, arch_is_combinable(item->get_arch_id()));
	if (sound)
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_LOAD_CARGO);
	item->set_count(old);
	return true;
}

bool InventoryItems::install(EquipDesc* item, const CacheString& hardpoint, int count, bool sound)
{
	if (item == nullptr || view == nullptr)
		return false;
	if (count == 0)
		count = item->count;

	float volume = 0.0f;
	if (item->get_arch_id() != 0)
	{
		Archetype::Equipment* arch = Archetype::GetEquipment(item->get_arch_id());
		if (arch != nullptr)
			volume = arch->volume;
	}
	unsigned int space = static_cast<int>((count < 1 ? 1 : count) * volume);
	float capacity, used;
	get_cargo(capacity, used);
	bool full = space > static_cast<unsigned int>(static_cast<int>(capacity - used));

	// The item's own count is kept.
	int old = item->count;
	item->set_count(count);

	// As shipped: the hold's room is checked for the cargo bay only.
	bool toBay = hardpoint.value == EquipDesc::CARGO_BAY_HP_NAME.value;
	if (item->is_internal() && toBay)
	{
		if (full)
		{
			item->set_count(old);
			if (sound)
				Messaging_Say(InsufficientCargoSpace(), false);
			return false;
		}
		item->set_equipped(false);
		equipment.add_equipment_item(*item, arch_is_combinable(item->get_arch_id()));
		if (sound)
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_LOAD_CARGO);
	}
	else
	{
		HardpointSummary summary;
		summary.analyze_instance(view->instance);
		if (toBay)
		{
			if (full)
			{
				item->set_count(old);
				if (sound)
					Messaging_Say(InsufficientCargoSpace(), false);
				return false;
			}
			item->make_internal();
			item->set_equipped(false);
		}
		else
		{
			if (summary.find_name(hardpoint) == -1)
			{
				item->set_count(old);
				return false;
			}
			item->set_hardpoint(hardpoint);
			item->set_equipped(true);
		}

		equipment.add_equipment_item(*item, arch_is_combinable(item->get_arch_id()));
		if (sound)
		{
			if (item->is_internal())
				InterfaceSound_PlayOrRestart(INTERFACE_SOUND_LOAD_CARGO);
			else
				play_sound(item->get_arch_id());
		}
	}

	view->set_equipment(&equipment);
	item->set_count(old);
	return true;
}

void InventoryItems::play_sound(unsigned int archID)
{
	Archetype::Equipment* arch = Archetype::GetEquipment(archID);
	if (arch == nullptr)
		return;

	switch (arch->get_class_type())
	{
	case Archetype::MINE_DROPPER:
	case Archetype::PROJECTILE:
	case Archetype::MUNITION:
	case Archetype::MINE:
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_MOUNT03);
		break;

	case Archetype::GUN:
	case Archetype::COUNTER_MEASURE_DROPPER:
	case Archetype::COUNTER_MEASURE:
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_MOUNT01);
		break;

	case Archetype::EQUIPMENT:
	case Archetype::COMMODITY:
	case Archetype::SCANNER:
	case Archetype::LIGHT:
	case Archetype::TRACTOR:
	case Archetype::REPAIR_DROID:
	case Archetype::CLOAKING_DEVICE:
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_MOUNT05);
		break;

	case Archetype::ENGINE:
	case Archetype::THRUSTER:
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_MOUNT02);
		break;

	case Archetype::POWER:
	case Archetype::SHIELD:
	case Archetype::SHIELD_GENERATOR:
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_MOUNT04);
		break;

	default:
		break;
	}
}

void InventoryItems::mount(EquipDesc* item, const char* hardpoint)
{
	if (item == nullptr || view == nullptr)
		return;
	if (!_stricmp(item->hardpoint, hardpoint))
		return;

	item->set_hardpoint(CacheString(hardpoint));
	// (The cache's strings compare by address.)
	if (hardpoint != EquipDesc::CARGO_BAY_HP_NAME.value)
		item->set_equipped(true);
	view->set_equipment(&equipment);
	if (item->is_internal())
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_LOAD_CARGO);
	else
		play_sound(item->get_arch_id());
}

bool InventoryItems::show(const EquipDesc* item, bool bought, int mode)
{
	if (view == nullptr)
		return false;

	if (item == nullptr)
	{
		view->set_type(0u, false);
		view->select(-1, false, 0);
	}
	else if (item->is_internal() && (mode == INVENTORY_WEAPONS || mode == INVENTORY_EQUIPMENT))
	{
		// Internal equipment in the weapons or equipment mode: the hardpoints
		// that take it.
		Archetype::Gun* gun = nullptr;
		Archetype::ShieldGenerator* shield = nullptr;
		int type = GetEquipmentHardpointType(item, gun, shield);
		view->set_type(type, gun, shield, bought);
		view->select(-1, false, 0);
	}
	else if (item->is_internal())
	{
		view->set_type(0u, bought);
		view->select(-1, false, 0);
	}
	else
	{
		view->set_type(item, bought);
		view->select(view->find_instance(item->hardpoint), true, 0);
	}
	return true;
}

void InventoryItems::sort(const EquipDescList* list)
{
	equipment.equip.clear();

	std::vector<InventorySortEntry> entries;
	entries.reserve(list->equip.size());
	for (const EquipDesc& item : list->equip)
	{
		InventorySortEntry entry;
		const GoodInfo* good = GoodList::find_by_archetype(item.get_arch_id());
		entry.item = &item;
		entry.arch = Archetype::GetEquipment(item.get_arch_id());
		entry.mountable = true;
		entry.named = false;
		entry.name[0] = 0;

		int category = NN_Inventory_GetCategory(item.get_arch_id());
		if (good != nullptr && view != nullptr)
		{
			if (category == INVENTORY_WEAPONS || category == INVENTORY_EQUIPMENT)
			{
				if (view->find_free_hardpoint(good->goodID, true) == nullptr)
					entry.mountable = false;
			}
			else if (category == INVENTORY_AMMO)
				entry.mountable = NN_Inventory_HasLauncherFor(*list, item.get_arch_id());

			if (category == INVENTORY_COMMODITIES && entry.arch != nullptr && !item.get_temporary())
			{
				entry.named = true;
				LoadResourceString(resourceModule, entry.arch->idsName, entry.name, 64);
			}
		}
		entries.push_back(entry);
	}

	// A stable sort: equal items keep the list's order.
	std::stable_sort(entries.begin(), entries.end(), SortsBefore);

	for (const InventorySortEntry& entry : entries)
		equipment.equip.push_back(*entry.item);
}

void InventoryItems::update_view()
{
	if (view != nullptr)
		view->set_equipment(&equipment);
}

int Inventory_GetShipValue(unsigned int ship, bool damaged)
{
	if (ship == 0 || locationController.base == 0)
		return 0;
	LocationMarket* market = locationController.get_market(locationController.base);
	if (market == nullptr)
		return 0;
	const GoodInfo* good = GoodList_get()->find_by_ship_arch(ship);
	if (good == nullptr)
		return 0;

	int price = static_cast<int>(market->get_price(good->goodID));
	if (!damaged)
		return price;

	// The collision groups' average health (1 without groups) and the hull's.
	float hull = Player_GetHullStatus();
	float total = 0.0f;
	int count = 0;
	for (const CollisionGroupDesc& group : *Player_GetCollisionGroups())
	{
		total += group.health;
		count++;
	}
	float health = count > 0 ? total / count : 1.0f;
	int value = static_cast<int>(price * health * hull);
	return static_cast<int>(value * SHIP_RESALE_FACTOR);
}

int Inventory_GetItemsValue(const EquipDescList& items, int owner, EquipDescList* mounted)
{
	if (locationController.base == 0)
		return 0;
	LocationMarket* market = locationController.get_market(locationController.base);
	if (market == nullptr)
		return 0;

	int total = 0;
	for (const EquipDesc& item : items.equip)
	{
		unsigned int arch = item.get_arch_id();
		const GoodInfo* good = GoodList::find_by_archetype(arch);
		if (good == nullptr)
			continue;
		if (owner != 0 && item.owner != owner)
			continue;

		bool listed = mounted == nullptr || mounted->find_equipment_item(item.get_id()) != nullptr;
		if (NN_Inventory_GetCategory(arch) != INVENTORY_COMMODITIES && !good->multiCount && listed)
		{
			// Used equipment: the used price rounded, times the count and the
			// health.
			int price = static_cast<int>(market->get_price(good->goodID) * USED_PRICE_FACTOR + 0.499999f);
			total += static_cast<int>(item.count * item.status * price);
		}
		else
			total += item.count * static_cast<int>(market->get_price(good->goodID));
	}
	return total;
}
