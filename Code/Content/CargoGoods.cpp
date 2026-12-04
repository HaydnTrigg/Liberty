#include <stdlib.h>

#include "ContentInternal.h"
#include "MissionBases.h"

/*
 * CargoGoods.cpp
 *
 * The factions and the NPC ships of the encounters, and the cargo of the
 * traders: how a faction regards another one or a reputation, the factions
 * whose NPC ships have given [NPCShipArch] nicknames or ship classes, the
 * [NPCShipArch] records of a faction with all of a list of classes (and one
 * of them near a level), a price rounded to its leading digits, and what a
 * trader carries - a good of its faction that its home base sells and its
 * destination buys, as much of it as its hold takes.
 *
 * The goods are (good, count) pairs throughout, as BaseInfo's market lists
 * and NpcShipInfo::cargo hold them.
 */

namespace
{
	typedef std::pair<unsigned int, unsigned int> Good;
	typedef weighted_vector<Good> WeightedGoods;

	// The attitude flags of a reputation value.
	int AttitudeOf(float reputation)
	{
		if (reputation >= ATTITUDE_NEUTRAL_MAX)
		{
			return ATTITUDE_FLAG_FRIENDLY;
		}
		return reputation > ATTITUDE_NEUTRAL_MIN ? ATTITUDE_FLAG_NEUTRAL : ATTITUDE_FLAG_HOSTILE;
	}

	// The goods of 'goods' (weighted) whose good is wanted by 'wanted', in the
	// order of 'wanted'.
	void FilterMarketGoods(const std::vector<Good>& wanted, const WeightedGoods& goods, WeightedGoods& result)
	{
		for (const Good& want : wanted)
		{
			for (const std::pair<Good, float>& good : goods)
			{
				if (want.first == good.first.first)
				{
					result.push_back(good);
				}
			}
		}
	}

	// The good of a weighted pick.
	unsigned int PickGood(WeightedGoods& goods)
	{
		return goods.Pick()->first.first;
	}
}

int GetAttitude(unsigned int group, unsigned int other)
{
	float reputation;
	pub::Reputation::GetReputation(group, other, reputation);
	return AttitudeOf(reputation);
}

int GetAttitude(unsigned int group, int rep)
{
	float reputation;
	pub::Reputation::GetReputation(rep, group, reputation);
	return AttitudeOf(reputation);
}

// 0 for both when the list is empty.
void GetHostileShares(const weighted_vector<unsigned int>& factions, const unsigned int& group, float& hostile,
	float& hostile_back)
{
	if (factions.empty())
	{
		hostile = 0.0f;
		hostile_back = 0.0f;
		return;
	}

	float hostile_weight = 0.0f;
	float hostile_back_weight = 0.0f;
	float total = 0.0f;
	for (const std::pair<unsigned int, float>& faction : factions)
	{
		if (GetAttitude(group, faction.first) & ATTITUDE_FLAG_HOSTILE)
		{
			hostile_weight += faction.second;
		}
		if (GetAttitude(faction.first, group) & ATTITUDE_FLAG_HOSTILE)
		{
			hostile_back_weight += faction.second;
		}
		total += faction.second;
	}

	const float scale = 1.0f / total;
	hostile = hostile_weight * scale;
	hostile_back = scale * hostile_back_weight;
}

void GetFactionsWithShips(const VectorSet<unsigned int>& ships, VectorSet<unsigned int>& factions)
{
	factions.clear();
	for (unsigned int group : GetFactionGroups())
	{
		const FactionProps* props = FindFactionProps(group);
		if (props == nullptr)
		{
			continue;
		}

		bool all = true;
		for (unsigned int ship : ships)
		{
			if (std::find(props->npc_ships.begin(), props->npc_ships.end(), ship) == props->npc_ships.end())
			{
				all = false;
				break;
			}
		}
		if (all)
		{
			factions.insert(group);
		}
	}
}

void GetFactionsWithClass(const VectorSet<unsigned int>& classes, VectorSet<unsigned int>& factions)
{
	factions.clear();
	for (unsigned int group : GetFactionGroups())
	{
		const FactionProps* props = FindFactionProps(group);
		if (props == nullptr)
		{
			continue;
		}
		for (unsigned int ship : props->npc_ships)
		{
			const NpcShipArch* arch = FindNpcShipArch(ship, g_npc_ship_archs);
			if (arch != nullptr && !Intersection(classes, arch->npc_class).empty())
			{
				factions.insert(group);
				break;
			}
		}
	}
}

void GetFactionsWithClasses(VectorSet<unsigned int>& classes, VectorSet<unsigned int>& factions)
{
	factions.clear();
	for (unsigned int group : GetFactionGroups())
	{
		const FactionProps* props = FindFactionProps(group);
		if (props == nullptr)
		{
			continue;
		}
		for (unsigned int ship : props->npc_ships)
		{
			if (HasShipClasses(classes, FindNpcShipArch(ship, g_npc_ship_archs)))
			{
				factions.insert(group);
				break;
			}
		}
	}
}

// A class of missions\shipclasses.ini counts through any of its members in
// the record's "npc_class"; any other class must be one of the record's
// "npc_class" values or a mission property of its ship archetype. No record
// has none.
bool HasShipClasses(const VectorSet<unsigned int>& classes, const NpcShipArch* arch)
{
	if (arch == nullptr)
	{
		return false;
	}
	for (unsigned int ship_class : classes)
	{
		const VectorSet<unsigned int>* members = FindShipClass(ship_class);
		if (members == nullptr)
		{
			if (arch->npc_class.contains(ship_class))
			{
				continue;
			}

			VectorSet<unsigned int> properties;
			GetShipClasses(arch->ship_arch, properties);
			if (!properties.contains(ship_class))
			{
				return false;
			}
		}
		else
		{
			bool found = false;
			for (unsigned int member : *members)
			{
				if (arch->npc_class.contains(member))
				{
					found = true;
					break;
				}
			}
			if (!found)
			{
				return false;
			}
		}
	}
	return true;
}

bool HasShipClass(unsigned int faction, VectorSet<unsigned int>& classes)
{
	const FactionProps* props = FindFactionProps(faction);
	if (props == nullptr)
	{
		return false;
	}

	for (unsigned int ship : props->npc_ships)
	{
		const NpcShipArch* arch = FindNpcShipArch(ship, g_npc_ship_archs);
		if (arch == nullptr)
		{
			continue;
		}
		for (unsigned int ship_class : classes)
		{
			if (arch->npc_class.contains(ship_class))
			{
				return true;
			}
		}
	}
	return false;
}

void GetNpcShipArchs(unsigned int faction, VectorSet<unsigned int>& classes, std::list<const NpcShipArch*>& archs)
{
	archs.clear();
	const FactionProps* props = FindFactionProps(faction);
	if (props == nullptr)
	{
		return;
	}
	for (unsigned int ship : props->npc_ships)
	{
		const NpcShipArch* arch = FindNpcShipArch(ship, g_npc_ship_archs);
		if (HasShipClasses(classes, arch))
		{
			archs.push_back(arch);
		}
	}
}

// One of the faction's records with all of 'classes', at random: of 'level'
// or one level off (any level when 'level' is 0 or less); when there is none
// of those, the one nearest to the level (0 if the faction has none).
const NpcShipArch* PickNpcShipArch(unsigned int faction, VectorSet<unsigned int>& classes, int level)
{
	const NpcShipArch* nearest = nullptr;
	std::list<const NpcShipArch*> archs;

	if (FindFactionProps(faction) != nullptr)
	{
		GetNpcShipArchs(faction, classes, archs);

		if (level > 0)
		{
			std::list<const NpcShipArch*>::iterator it = archs.begin();
			while (it != archs.end())
			{
				const int arch_level = (*it)->get_level();
				if (nearest == nullptr || abs(level - arch_level) < abs(level - nearest->get_level()))
				{
					nearest = *it;
				}

				if (arch_level < level - 1 || arch_level > level + 1)
				{
					it = archs.erase(it);
				}
				else
				{
					++it;
				}
			}
		}

		if (archs.empty() && nearest != nullptr)
		{
			archs.push_back(nearest);
		}
	}

	std::list<const NpcShipArch*>::iterator pick = RandomElement(archs);
	return pick != archs.end() ? *pick : nearest;
}

// A price of more than 100 rounded down to its two leading digits; when the
// first of them is less than 5 a third digit is kept, as 0 or 5 (1234 ->
// 1200, 4567 -> 4550).
unsigned int RoundPrice(unsigned int price)
{
	if (price <= 100)
	{
		return price;
	}

	unsigned int digits[16];
	int count = 0;
	unsigned int scale = 1;
	for (unsigned int rest = price; rest > 0; rest /= 10)
	{
		digits[count++] = rest % 10;
		scale *= 10;
	}

	const bool low = digits[count - 1] < 5;
	unsigned int result = 0;
	scale /= 10;
	result += digits[--count] * scale;
	scale /= 10;
	result += digits[--count] * scale;
	scale /= 10;
	if (low)
	{
		count--;
		result += (digits[count] < 5 ? 0 : 5) * scale;
	}
	return result;
}

// The counts of the cargo a ship of the archetype takes: 80% of its hold,
// less the volume of the goods that have a count already, shared out by the
// weights; a good of which not one unit fits is dropped.
void FitCargo(unsigned int ship_arch, weighted_vector<std::pair<unsigned int, unsigned int>>& cargo)
{
	unsigned int space = 0;
	pub::GetCargoHoldSize(ship_arch, space);
	space = static_cast<unsigned int>(space * 0.8);

	// As shipped: the total of the weights is kept as a whole number.
	unsigned int total = 0;
	for (WeightedGoods::iterator it = cargo.begin(); it != cargo.end(); ++it)
	{
		total = static_cast<unsigned int>(total + it->second);
		if (it->first.second > 0)
		{
			float volume = 0.0f;
			float price;
			pub::GetGoodProperties(it->first.first, volume, price);

			const unsigned int used = static_cast<unsigned int>(it->first.second * volume);
			space = used >= space ? 0 : space - used;
		}
	}

	WeightedGoods::iterator it = cargo.begin();
	while (it != cargo.end())
	{
		if (it->second > 0.0f && total > 0)
		{
			const float share = it->second / total * space;
			float volume = 0.0f;
			float price;
			pub::GetGoodProperties(it->first.first, volume, price);
			if (volume > 0.0f && volume <= share)
			{
				it->first.second = static_cast<unsigned int>(share / volume);
			}
			else
			{
				it->first.second = 0;
			}
		}

		if (it->first.second == 0)
		{
			it = cargo.erase(it);
		}
		else
		{
			++it;
		}
	}
}

// The goods of 'goods' (a faction's) that are in 'market' (a base's goods for
// sale or in demand), weighted by their count there (at least 1).
void AddMarketGoods(const std::vector<unsigned int>& goods, const std::vector<std::pair<unsigned int, unsigned int>>& market,
	weighted_vector<std::pair<unsigned int, unsigned int>>& weighted)
{
	for (unsigned int good : goods)
	{
		for (const Good& entry : market)
		{
			if (entry.first == good)
			{
				weighted.push_back(std::pair<Good, float>(entry, entry.second != 0 ? static_cast<float>(entry.second) : 1.0f));
			}
		}
	}
}

// The cargo of a trader of the info's faction on the route of the info's
// behaviour (MetaBehaviorParams): a good of its faction that the home base
// sells and the destination buys; or one that both bases buy; or (the good it
// wants, MetaBehaviorParams::wanted_good) one the destination sells; or one the
// home base sells or buys; or any good of the faction. The good goes into the
// behaviour (good), as much of it as the hold takes into 'cargo' and the
// ship's cargo. A faction without [FactionProps] leaves the behaviour as it
// is.
void PickCargo(SystemInfo* system, NpcShipInfo& info, weighted_vector<std::pair<unsigned int, unsigned int>>& cargo)
{
	cargo.clear();

	BaseInfo* home_base = nullptr;
	BaseInfo* destination_base = nullptr;
	MetaBehaviorParams* params = static_cast<MetaBehaviorParams*>(info.behavior.ptr);
	unsigned int home;
	unsigned int destination;
	params->get_route(home, destination, &home_base, &destination_base);

	const FactionProps* props = FindFactionProps(info.rep->get_affiliation());
	if (props == nullptr)
	{
		return;
	}
	bool found = false;
	unsigned int good = 0;
	unsigned int wanted_good = 0;

	if (home_base != nullptr)
	{
		std::vector<Good> home_sales;
		home_base->get_commodities_for_sale(home_sales);
		WeightedGoods home_goods;
		AddMarketGoods(props->goods, home_sales, home_goods);

		std::vector<Good> destination_demand;
		if (destination_base != nullptr)
		{
			destination_base->get_commodities_in_demand(destination_demand);
		}

		WeightedGoods trade_goods;
		FilterMarketGoods(destination_demand, home_goods, trade_goods);
		if (!trade_goods.empty())
		{
			found = true;
			good = PickGood(trade_goods);
		}
		else
		{
			std::vector<Good> home_demand;
			home_base->get_commodities_in_demand(home_demand);
			WeightedGoods home_wanted;
			AddMarketGoods(props->goods, home_demand, home_wanted);

			WeightedGoods both_wanted;
			FilterMarketGoods(destination_demand, home_wanted, both_wanted);
			if (!both_wanted.empty())
			{
				found = true;
				good = PickGood(both_wanted);
			}
			else
			{
				if (destination_base != nullptr)
				{
					std::vector<Good> destination_sales;
					destination_base->get_commodities_for_sale(destination_sales);
					WeightedGoods destination_goods;
					AddMarketGoods(props->goods, destination_sales, destination_goods);
					if (!destination_goods.empty())
					{
						found = true;
						wanted_good = PickGood(destination_goods);
					}
				}

				if (!found)
				{
					if (!home_goods.empty())
					{
						found = true;
						good = PickGood(home_goods);
					}
					else if (!home_wanted.empty())
					{
						found = true;
						good = PickGood(home_wanted);
					}
				}
			}
		}
	}
	else if (destination_base != nullptr)
	{
		std::vector<Good> destination_sales;
		destination_base->get_commodities_for_sale(destination_sales);
		WeightedGoods destination_goods;
		AddMarketGoods(props->goods, destination_sales, destination_goods);
		if (!destination_goods.empty())
		{
			found = true;
			wanted_good = PickGood(destination_goods);
		}
		else
		{
			std::vector<Good> destination_demand;
			destination_base->get_commodities_in_demand(destination_demand);
			WeightedGoods destination_wanted;
			AddMarketGoods(props->goods, destination_demand, destination_wanted);
			if (!destination_wanted.empty())
			{
				found = true;
				good = PickGood(destination_wanted);
			}
		}
	}

	if (!found)
	{
		// A faction without goods leaves the behaviour as it is.
		if (props->goods.empty())
		{
			return;
		}
		good = props->goods[RandomIndex(static_cast<int>(props->goods.size()))];
	}

	params->good = good;
	params->wanted_good = wanted_good;
	if (good != 0)
	{
		cargo.push_back(std::pair<Good, float>(Good(good, 1), 1.0f));
		FitCargo(info.ship_arch, cargo);
		for (const std::pair<Good, float>& entry : cargo)
		{
			info.cargo.push_back(entry.first);
		}
	}
}
