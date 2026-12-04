#include <string.h>

#include <DALib/DALib.h>

#include "Archetype.h"
#include "Common.h"
#include "CommonInternal.h"
#include "GoodInfo.h"
#include "GoodInfoList.h"
#include "GoodList.h"
#include "INI_Reader.h"
#include "TString.h"

/*
 * GoodList.cpp
 *
 * The goods of goods.ini: GoodInfo, the list of all goods (GoodInfoList) and
 * the global one with its look-ups.
 */

namespace
{
	// The categories of a good (GoodInfo::type).
	struct GoodCategory
	{
		const char* name;
		int value;
	};

	const GoodCategory GOOD_CATEGORIES[] =
	{
		{ "Commodity", 0 },
		{ "Equipment", 1 },
		{ "ShipHull", 2 },
		{ "Ship", 3 },
	};

	// Every good.
	GoodInfoList Goods;
}

//-----------------------------------------------------------------------------
// GoodInfo
//-----------------------------------------------------------------------------

GoodInfo::GoodInfo() : goodID(0), type(-1), archID(0), shipGoodID(0), price(0.0f), goodBuyPrice(0.0f),
	badBuyPrice(0.0f), goodSellPrice(0.0f), badSellPrice(0.0f), jumpDist(50), multiCount(false), idsName(0),
	idsInfo(0), hullGoodID(0), freeAmmoArchetype(0), freeAmmoCount(0)
{
}

GoodInfo::~GoodInfo()
{
}

bool GoodInfo::has_visual_attachment() const
{
	return *attachmentArchetype.value != 0;
}

//-----------------------------------------------------------------------------
// GoodInfoList
//-----------------------------------------------------------------------------

GoodInfoList::GoodInfoList()
{
}

GoodInfoList::~GoodInfoList()
{
	destroy();
}

// Deletes every good and empties the list and the maps.
void GoodInfoList::destroy()
{
	for (GoodInfo* good : goods)
	{
		delete good;
	}
	goods.clear();
	byID.clear();
	byArchetype.clear();
}

// One [Good] block. A good whose nickname is known already is dropped: the
// rest of its block is not read.
void GoodInfoList::read_Good_block(INI_Reader* ini, GoodInfo* good)
{
	unsigned int equipment = 0;

	while (ini->read_value())
	{
		if (ini->is_value("nickname"))
		{
			const unsigned int id = CreateID(ini->get_value_string());
			if (find_by_id(id) != nullptr)
			{
				return;
			}
			good->goodID = id;
		}
		else if (ini->is_value("equipment"))
		{
			equipment = Archetype::GetEquipmentID(ID_String(ini->get_value_string()));
		}
		else if (ini->is_value("free_ammo"))
		{
			good->freeAmmoArchetype = Archetype::GetEquipmentID(ID_String(ini->get_value_string(0)));
			good->freeAmmoCount = ini->get_value_int(1);
		}
		else if (ini->is_value("ids_name") || ini->is_value("name"))
		{
			good->idsName = ini->get_value_int(0);
		}
		else if (ini->is_value("ids_info") || ini->is_value("info_desc"))
		{
			good->idsInfo = ini->get_value_int(0);
		}
		else if (ini->is_value("category"))
		{
			const char* value = ini->get_value_string();
			bool found = false;
			for (const GoodCategory& category : GOOD_CATEGORIES)
			{
				if (_stricmp(value, category.name) == 0)
				{
					good->type = category.value;
					found = true;
					break;
				}
			}
			if (!found)
			{
				COMMON_ERROR("unknown value: category = %s", ini->get_value_string());
			}
		}
		else if (ini->is_value("ship"))
		{
			good->shipGoodID = Archetype::GetShipID(ID_String(ini->get_value_string()));
		}
		else if (ini->is_value("price"))
		{
			// The buy and sell prices default to 5 % around the price.
			good->price = static_cast<float>(ini->get_value_int(0));
			if (good->goodBuyPrice == 0.0f)
			{
				good->goodBuyPrice = good->price * 0.95f;
			}
			if (good->badBuyPrice == 0.0f)
			{
				good->badBuyPrice = good->price * 1.05f;
			}
			if (good->goodSellPrice == 0.0f)
			{
				good->goodSellPrice = good->price * 1.05f;
			}
			if (good->badSellPrice == 0.0f)
			{
				good->badSellPrice = good->price * 0.95f;
			}
		}
		else if (ini->is_value("good_buy_price"))
		{
			good->goodBuyPrice = ini->get_value_float(0) * good->price;
		}
		else if (ini->is_value("bad_buy_price"))
		{
			good->badBuyPrice = ini->get_value_float(0) * good->price;
		}
		else if (ini->is_value("good_sell_price"))
		{
			good->goodSellPrice = ini->get_value_float(0) * good->price;
		}
		else if (ini->is_value("bad_sell_price"))
		{
			good->badSellPrice = ini->get_value_float(0) * good->price;
		}
		else if (ini->is_value("jump_dist"))
		{
			good->jumpDist = ini->get_value_int(0);
		}
		else if (ini->is_value("shop_archetype"))
		{
			good->shopArchetype = UniqueCacheString(ini->get_value_string());
		}
		else if (ini->is_value("material_library"))
		{
			good->materialLibrary = UniqueCacheString(ini->get_value_string());
		}
		else if (ini->is_value("item_icon"))
		{
			good->itemIcon = UniqueCacheString(ini->get_value_string());
		}
		else if (ini->is_value("HP_child"))
		{
			good->hpChild = CacheString(ini->get_value_string());
		}
		else if (ini->is_value("attachment_archetype"))
		{
			good->attachmentArchetype = UniqueCacheString(ini->get_value_string());
		}
		else if (ini->is_value("hull"))
		{
			// (The shipped code did not check for an unknown hull.)
			const GoodInfo* hull = GoodList::find_by_nickname(ini->get_value_string());
			if (hull != nullptr)
			{
				good->hullGoodID = hull->goodID;
			}
			else
			{
				COMMON_WARNING("unknown hull = %s", ini->get_value_string());
			}
		}
		else if (ini->is_value("addon"))
		{
			// addon = archetype, hardpoint ("internal": none), count, slot
			// (low, mid or high).
			const ID_String archetype(ini->get_value_string(0));
			const CacheString hardpoint(ini->get_value_string(1));
			int count = ini->get_value_int(2);
			if (count <= 0)
			{
				count = 1;
			}

			TString<64> slot;
			if (!ini->is_value_empty(3))
			{
				slot = ini->get_value_string(3);
			}

			EquipDesc* desc;
			if (_stricmp(slot, "mid") == 0)
			{
				good->addonsMid.push_back(EquipDesc());
				desc = &good->addonsMid.back();
			}
			else if (_stricmp(slot, "high") == 0)
			{
				good->addonsHigh.push_back(EquipDesc());
				desc = &good->addonsHigh.back();
			}
			else
			{
				good->loadout.equip.push_back(EquipDesc());
				desc = &good->loadout.equip.back();
			}

			desc->set_arch_id(Archetype::GetEquipmentID(archetype));
			desc->set_count(count);
			desc->set_status(1.0f);
			desc->set_equipped(true);
			if (_stricmp(hardpoint.value, "internal") == 0)
			{
				desc->make_internal();
			}
			else
			{
				desc->set_hardpoint(hardpoint);
			}
		}
		else if (ini->is_value("combinable"))
		{
			good->multiCount = ini->get_value_bool(0);
		}
		else
		{
			good->read_comm_ini_data(*ini);
		}
	}

	// Commodities and equipment take their names and their art from the
	// equipment archetype where the block gives none.
	if (good->type == 0 || good->type == 1)
	{
		good->archID = equipment;

		// (The shipped code did not check for a missing or unknown equipment
		// archetype.)
		const Archetype::Equipment* archetype = Archetype::GetEquipment(equipment);
		if (archetype == nullptr)
		{
			COMMON_WARNING("Good (%u) has no known equipment archetype", good->goodID);
		}
		else
		{
			if (good->idsName == 0)
			{
				good->idsName = archetype->idsName;
			}
			if (good->idsInfo == 0)
			{
				good->idsInfo = archetype->idsInfo;
			}
			if (archetype->is_attached())
			{
				if (*good->attachmentArchetype.value == 0 && *archetype->archName.value != 0)
				{
					good->attachmentArchetype.value = archetype->archName.value;
				}

				const Archetype::AttachedEquipment* attached = static_cast<const Archetype::AttachedEquipment*>(archetype);
				if (*good->hpChild.value == 0 && *attached->hpChild.value != 0)
				{
					good->hpChild = attached->hpChild;
				}
			}
		}
	}
	else
	{
		good->archID = 0;
	}

	if (*good->shopArchetype.value == 0 && *good->attachmentArchetype.value != 0)
	{
		good->shopArchetype = good->attachmentArchetype;
	}
}

// Reads every [Good] of a file into the list and the two maps.
void GoodInfoList::load(const char* file)
{
	char path[MAX_PATH];
	GetFileSysPath(path, file, DALib::Data);

	INI_Reader ini;
	if (ini.open(path, false))
	{
		while (ini.read_header())
		{
			if (ini.is_header("Good"))
			{
				GoodInfo* good = new GoodInfo;
				read_Good_block(&ini, good);
				goods.push_back(good);

				const unsigned int id = good->goodID;
				const unsigned int equipment = good->archID;
				if (id != 0 && equipment != 0 && id != equipment)
				{
					ID_String nickname;
					nickname.id = id;
					COMMON_WARNING("Good (%s) nickname different from equipment", nickname.get_string());
				}
				byID[id] = good;
				byArchetype[equipment] = good;
			}
			else if (ini.is_header("GoodType"))
			{
				COMMON_WARNING("[GoodType] is obsolete in ini file %s\n", file);
			}
		}
		ini.close();
	}
	else
	{
		COMMON_ERROR("Cannot open goods file %s\n", path);
	}
}

const GoodInfo* GoodInfoList::find_by_id(unsigned int id) const
{
	const auto it = byID.find(id);
	return it != byID.end() ? it->second : nullptr;
}

const GoodInfo* GoodInfoList::find_by_archetype(unsigned int id) const
{
	const auto it = byArchetype.find(id);
	return it != byArchetype.end() ? it->second : nullptr;
}

const GoodInfo* GoodInfoList::find_by_name(const char* name) const
{
	return find_by_id(CreateID(name));
}

// The good of a ship archetype (null when there is none).
const GoodInfo* GoodInfoList::find_by_ship_arch(unsigned int ship) const
{
	for (GoodInfo* good : goods)
	{
		if (good->shipGoodID == ship)
		{
			return good;
		}
	}
	return nullptr;
}

//-----------------------------------------------------------------------------
// The global list
//-----------------------------------------------------------------------------

void GoodList_destroy()
{
	Goods.destroy();
}

void GoodList_load(const char* file_name)
{
	Goods.load(file_name);
}

GoodInfoList* GoodList_get()
{
	return &Goods;
}

const GoodInfo* GoodList::find_by_id(unsigned int id)
{
	return Goods.find_by_id(id);
}

const GoodInfo* GoodList::find_by_nickname(const char* name)
{
	return Goods.find_by_name(name);
}

const GoodInfo* GoodList::find_by_archetype(unsigned int id)
{
	return Goods.find_by_archetype(id);
}

// The equipment of a good (0 when there is no such good).
unsigned int Good2Arch(unsigned int good_id)
{
	const GoodInfo* good = GoodList::find_by_id(good_id);
	return good != nullptr ? good->archID : 0;
}

// The good of an equipment (0 when there is none).
unsigned int Arch2Good(unsigned int arch_id)
{
	const GoodInfo* good = GoodList::find_by_archetype(arch_id);
	return good != nullptr ? good->goodID : 0;
}
