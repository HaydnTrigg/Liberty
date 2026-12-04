#pragma once

#ifndef GOODINFO_H
#define GOODINFO_H

#include <list>

#include "CacheString.h"
#include "CommReferrable.h"
#include "Common.h"
#include "EquipDescList.h"

/*
 * GoodInfo.h
 *
 * A good of goods.ini: a commodity, a piece of equipment, a ship or a ship's
 * hull, with its archetype, prices and the art the shop shows. A ship's good
 * has the good of its hull and the ship's equipment (the addons). The copy
 * constructor and operator= are the implicit ones.
 */

// Equipment a ship's good adds (the [Good] block's addon lines).
class GoodAddonList : public std::list<EquipDesc>
{
};

struct COMMON_DEC GoodInfo final : public CommReferrable
{
	GoodInfo();
	~GoodInfo();

	bool has_visual_attachment() const;

	// The categories (type; goods.ini's "category").
	enum Category
	{
		COMMODITY = 0,
		EQUIPMENT = 1,
		SHIP_HULL = 2,
		SHIP = 3								// a ship package
	};

	unsigned int goodID;					// the nickname's id
	int type;								// the category (-1 when constructed)
	unsigned int archID;					// the equipment or ship archetype
	unsigned int shipGoodID;				// a hull's ship archetype
	float price;
	float goodBuyPrice;
	float badBuyPrice;
	float goodSellPrice;
	float badSellPrice;
	int jumpDist;							// 50 when constructed
	bool multiCount;						// combinable
	UniqueCacheString shopArchetype;
	UniqueCacheString itemIcon;
	UniqueCacheString materialLibrary;
	CacheString hpChild;
	UniqueCacheString attachmentArchetype;
	int idsName;
	int idsInfo;
	unsigned int hullGoodID;				// a ship's hull
	EquipDescList loadout;					// a ship's equipment (the low addons)
	GoodAddonList addonsMid;
	GoodAddonList addonsHigh;
	unsigned int freeAmmoArchetype;
	int freeAmmoCount;
};

#endif // GOODINFO_H
