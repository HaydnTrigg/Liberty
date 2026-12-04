#pragma once

#ifndef LANCER_NN_INVENTORYITEMS_H
#define LANCER_NN_INVENTORYITEMS_H

#include <Common/EquipDescList.h>

/*
 * nn/InventoryItems.h
 *
 * The ship of the inventory window and its equipment: the ship view (its
 * model, the equipment mounted and the hardpoint chosen), the ship's name and
 * hull texts, the archetype and the equipment list the window shows; and the
 * market values of a ship and of a list of items that the inventory, the
 * dealer and the ship trader offer.
 */

struct CacheString;
struct EquipDesc;
struct ShipViewControl;
struct TextControl;
struct WinControl;

struct InventoryItems
{
	// No view or texts, no ship; reset.
	InventoryItems();
	~InventoryItems();

	// No equipment, nothing chosen in the view.
	void reset();
	// The ship (archID, set before; none: only the view reset) with its
	// equipment from the list, sorted, the goods' owner set; its name and hull
	// (percent) shown.
	void set_ship(const EquipDescList* list, bool damaged);
	// The ship's hold and what its equipment takes of it (0 without a ship).
	void get_cargo(float& capacity, float& used);
	// The count of an item (0: all of it) taken out of the list, the item
	// removed when none is left; false when it is not in the list.
	bool remove(EquipDesc* item, int count);
	// The count of an item (0: all of it) added to the list, unmounted; with
	// sound the sound of it.
	bool add(EquipDesc* item, int count, bool sound);
	// The count of an item (0: all of it) put on a hardpoint of the ship (BAY:
	// into the hold). False when the hold has no room for it ("insufficient
	// cargo space", said with sound) or the ship has no such hardpoint.
	bool install(EquipDesc* item, const CacheString& hardpoint, int count, bool sound);
	// The sound of mounting equipment of the archetype's class.
	void play_sound(unsigned int archID);
	// An item put on a hardpoint (BAY: carried, else mounted) unless it is
	// there already; the view's equipment again and the sound of it.
	void mount(EquipDesc* item, const char* hardpoint);
	// An item chosen in the view in a category mode of the inventory (false
	// without a view; nullptr: nothing chosen). 'bought' is passed on to the view.
	bool show(const EquipDesc* item, bool bought, int mode);
	// The list's items in order: what can be mounted first, temporary items
	// first, then by the archetype's class and id; the named commodities last,
	// by name.
	void sort(const EquipDescList* list);
	// The view's equipment again.
	void update_view();

	ShipViewControl* view;
	TextControl* name;					// the ship's name
	WinControl* hull;					// the hull's bar (percent)
	WinControl* frame;					// "Shipview_Frame"
	WinControl* toggle;					// "ShipView_Toggle"
	WinControl* info;					// "ShipView_Info"
	unsigned int archID;				// the ship's archetype (the scanner: the scanned ship's)
	EquipDescList equipment;
	bool damaged;						// set_ship's second argument
};

// A ship's price at the current base's market (0: no base, market or good) -
// with 'damaged' times its collision groups' average health and the hull's -
// then 80 % of that.
int Inventory_GetShipValue(unsigned int ship, bool damaged);

// The value of a list's items at the current base's market (0: no base or
// market), goods only, of the owner given (0: any). Equipment that is not
// combinable and not of the inventory's category 4 (the rest) - and, with a
// second list, that this one has too - at the used price (30 % of the price
// rounded, times the count and the health), the rest at the price times the
// count.
int Inventory_GetItemsValue(const EquipDescList& items, int owner, EquipDescList* mounted);

#endif // LANCER_NN_INVENTORYITEMS_H
