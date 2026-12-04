#include <limits.h>

#include <Common/INI_Reader.h>

#include "ContentInternal.h"

/*
 * LootProps.cpp
 *
 * The loot tables of missions\lootprops.ini: the [mLootProps] sections (what
 * a destroyed ship drops of a good) and the [PhantomLoot] sections (what a
 * ship of a toughness drops besides its cargo). LoadContentData reads them,
 * SpaceSupport looks them up.
 */

std::vector<LootProps> g_loot_props;
std::vector<PhantomLoot> g_phantom_loot;

namespace
{
	const unsigned int ID_DEFAULT_COMMODITY = CreateID("default_commodity");
	const unsigned int ID_DEFAULT_EQUIPMENT = CreateID("default_equipment");

	const LootProps* FindLootPropsOf(unsigned int nickname)
	{
		for (const LootProps& props : g_loot_props)
		{
			if (props.nickname.get_id() == nickname)
			{
				return &props;
			}
		}
		return nullptr;
	}
}

void ReadLootProps(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("mLootProps"))
		{
			continue;
		}

		LootProps props;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				props.nickname = ini.get_value_string();
			}
			else if (ini.is_value("drop_properties"))
			{
				props.drop_chance = ini.get_value_float(0) * 0.01f;
				props.min_worth = ini.get_value_int(1);
				props.worth_mult = ini.get_value_int(2);
				props.min_drop = ini.get_value_int(3);
				props.max_drop = ini.get_value_int(4);
				props.max_drop_large = ini.get_value_int(5);
			}
		}
		g_loot_props.push_back(props);
	}
}

const LootProps* FindDefaultCommodityLoot()
{
	return FindLootPropsOf(ID_DEFAULT_COMMODITY);
}

const LootProps* FindDefaultEquipmentLoot()
{
	return FindLootPropsOf(ID_DEFAULT_EQUIPMENT);
}

// The loot of a good (SpaceSupport falls back on the defaults).
const LootProps* FindLootProps(const unsigned int& good)
{
	return FindLootPropsOf(good);
}

void ReadPhantomLoot(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("PhantomLoot"))
		{
			continue;
		}

		PhantomLoot loot;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				loot.nickname = ini.get_value_string();
			}
			else if (ini.is_value("toughness_range"))
			{
				loot.min_toughness = ini.get_value_int(0);
				loot.max_toughness = ini.get_value_int(1);
				if (loot.max_toughness == -1)
				{
					loot.max_toughness = INT_MAX;
				}
			}
			else if (ini.is_value("percent_chance"))
			{
				loot.chance = ini.get_value_float(0) * 0.01f;
			}
			else if (ini.is_value("num_to_drop"))
			{
				loot.min_drop = ini.get_value_int(0);
				loot.max_drop = ini.get_value_int(1);
			}
		}
		g_phantom_loot.push_back(loot);
	}
}

// The phantom loot of a toughness.
void GetPhantomLoot(const int& toughness, std::vector<const PhantomLoot*>& loot)
{
	for (const PhantomLoot& entry : g_phantom_loot)
	{
		if (entry.min_toughness <= toughness && entry.max_toughness >= toughness)
		{
			loot.push_back(&entry);
		}
	}
}
