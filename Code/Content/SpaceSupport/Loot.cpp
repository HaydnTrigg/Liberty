#include <math.h>

#include <algorithm>

#include <Common/EquipDescVector.h>
#include <Server/Space/SpaceMessages.h>

#include "SpaceSupport/SpaceSupport.h"

/*
 * Loot.cpp
 *
 * The loot of a destroyed NPC ship and of the equipment a player's shot
 * knocks off a ship: how much of it drops depends on the worth of the players
 * near the ship (missions\lootprops.ini); a ship a player killed may drop
 * phantom loot of its rank as well.
 */

namespace
{
	// How far from the ship the players count for its loot.
	const float LOOT_PLAYER_RANGE = 5000.0f;

	// The affiliation whose ships drop no phantom loot.
	const unsigned int NO_PHANTOM_LOOT_AFFILIATION = 0x62E8;

	bool LootLess(const EquipDesc& a, const EquipDesc& b)
	{
		return a.get_arch_id() < b.get_arch_id();
	}
}

void SpaceSupport::make_loot(SystemInfo* system, unsigned int ship, EquipDescVector& loot, bool phantom)
{
	std::vector<EquipDesc>& items = loot.equip;

	// The items of one archetype become one.
	std::sort(items.begin(), items.end(), LootLess);
	for (std::vector<EquipDesc>::iterator it = items.begin(); it != items.end(); ++it)
	{
		std::vector<EquipDesc>::iterator next = it + 1;

		while (next != items.end() && next->get_arch_id() == it->get_arch_id())
		{
			it->set_count(it->get_count() + next->get_count());
			next = items.erase(next);
		}
	}

	NpcDirectives* npc = system->find_ship(ship);

	if (npc == nullptr)
	{
		return;
	}

	std::vector<MPlayer*> players;
	float worth = 0.0f;

	system->get_players_near(npc->get_position(), LOOT_PLAYER_RANGE, players);
	for (MPlayer* player : players)
	{
		worth += player->get_worth();
	}

	// Above a good's least worth, every worth_mult more of the players'
	// worth adds one to its least drop (up to the item's number and the most
	// drop); drop_chance of that drops, the fraction by chance.
	for (std::vector<EquipDesc>::iterator it = items.begin(); it != items.end(); ++it)
	{
		const int total_worth = static_cast<int>(worth);
		unsigned int good;
		bool commodity;

		pub::TranslateArchToGood(it->get_arch_id(), good);
		pub::IsCommodity(good, commodity);

		const LootProps* props = FindLootProps(good);

		if (props == nullptr)
		{
			props = commodity ? FindDefaultCommodityLoot() : FindDefaultEquipmentLoot();
		}

		const int item_count = it->get_count();
		int count = 0;

		if (total_worth >= props->min_worth)
		{
			const int excess = total_worth - props->min_worth;
			int extra = 0;

			if (excess > 0)
			{
				extra = item_count;
				if (props->worth_mult != 0)
				{
					extra = static_cast<int>(floor((std::min)(excess / props->worth_mult, item_count) + 0.5));
				}
			}

			extra = (std::min)(props->min_drop + extra, props->max_drop);

			const float amount = (std::min)(extra, item_count) * props->drop_chance;
			int drop = static_cast<int>(floor(amount));

			if (RandomChance(static_cast<float>(amount - floor(amount))))
			{
				drop++;
			}
			count = (std::min)(drop, props->max_drop_large);
		}

		it->set_status(static_cast<float>(RandomFraction() * 0.3f + 0.5));
		it->set_count(count);
	}

	if (phantom && npc->is_npc_ship() && npc->get_affiliation() != NO_PHANTOM_LOOT_AFFILIATION)
	{
		std::vector<const PhantomLoot*> phantoms;

		GetPhantomLoot(static_cast<NpcShip*>(npc)->get_rank(), phantoms);
		for (const PhantomLoot* loot_type : phantoms)
		{
			if (RandomChance(loot_type->chance))
			{
				EquipDesc item;

				item.set_arch_id(loot_type->nickname.get_id());
				item.set_count(RandomRange(loot_type->min_drop, loot_type->max_drop));
				items.push_back(item);
			}
		}
	}
}

void SpaceSupport::player_loot(EquipLootMessage* message)
{
	if (FindPlayerByShip(message->inflictor) == nullptr)
	{
		message->item.set_count(0);
		return;
	}

	EquipDescVector loot;

	loot.equip.push_back(message->item);
	make_loot(GetSystemInfo(message->system), message->object, loot, false);
	message->item = loot.equip.front();
}
