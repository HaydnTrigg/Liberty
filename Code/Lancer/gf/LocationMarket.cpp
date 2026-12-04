#include <stdlib.h>

#include <Common/BaseData.h>
#include <Common/Common.h>
#include <Common/GoodInfo.h>
#include <Common/GoodInfoList.h>
#include <Common/GoodList.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>

#include "gf/LocationController.h"
#include "gf/LocationMarket.h"
#include "network/ServerConnect.h"
#include "nn/Player.h"
#include "space/SpaceMath.h"

/*
 * gf/LocationMarket.cpp
 *
 * The client's market of a base: an entry for each good, the base's
 * MarketGoodInfo (or the good's defaults when the base does not trade it),
 * with a count (unlimited when the base has a stock) and a random price
 * factor within the base's price variance. The dealers read prices,
 * transaction types and requirements from it, and the purchases go to the
 * server through it.
 */

namespace
{
	const float MAX_PRICE = 9999999.0f;

	// What the market keeps for a good the base has in stock.
	const int UNLIMITED_COUNT = 0x7F000000;

	// A base's market entry of a good (base nullptr: the current base's;
	// nullptr: none).
	const MarketGoodInfo* GetMarketGood(BaseData* base, unsigned int good)
	{
		BaseData* data = base != nullptr ? base : locationController.get_current_base_data();
		auto it = data->market.find(good);
		if (it == data->market.end())
		{
			return nullptr;
		}
		return &(*it).second;
	}

	// The good is of the GoodInfo category.
	bool IsCategory(unsigned int good, int category)
	{
		const GoodInfo* info = GoodList::find_by_id(good);
		return info != nullptr && info->type == category;
	}
}

LocationMarketGood* LocationMarket::find_good(unsigned int good)
{
	auto it = goods.find(good);
	if (it == goods.end())
	{
		return nullptr;
	}
	return &it->second;
}

void LocationMarket::init(float variance, BaseData* base)
{
	for (const GoodInfo* info : GoodList_get()->goods)
	{
		LocationMarketGood good;
		const MarketGoodInfo* entry = GetMarketGood(base, info->goodID);
		if (entry != nullptr)
		{
			good.info = *entry;
		}
		else
		{
			good.info.goodID = info->goodID;
			good.info.price = info->price;
			good.info.minimum = 0;
			good.info.stock = 0;
			good.info.transType = static_cast<TransactionType>(0);
		}
		good.count = 0;
		if (good.info.minimum != 0 && good.info.stock > 0)
		{
			good.count = UNLIMITED_COUNT;
		}
		good.price_scale = RandRange(1.0f - variance, 1.0f + variance);
		goods[info->goodID] = good;
	}
}

int LocationMarket::find_goods(std::list<const LocationMarketGood*>& list, int category)
{
	int count = 0;
	for (const auto& [id, good] : goods)
	{
		if (good.count > 0 && IsCategory(good.info.goodID, category))
		{
			list.push_back(&good);
			count++;
		}
	}
	return count;
}

float LocationMarket::get_price(unsigned int good)
{
	const LocationMarketGood* entry = find_good(good);
	if (entry == nullptr)
	{
		return 0.0f;
	}
	float price = static_cast<float>(static_cast<int>(entry->info.price * entry->price_scale));
	if (price > MAX_PRICE)
	{
		price = MAX_PRICE;
	}
	if (price < 0.0f)
	{
		price = 1.0f;
	}
	return price;
}

int LocationMarket::get_transaction_type(unsigned int good)
{
	const LocationMarketGood* entry = find_good(good);
	if (entry == nullptr)
	{
		return -1;
	}
	return entry->info.transType;
}

float LocationMarket::get_rep(unsigned int good)
{
	const LocationMarketGood* entry = find_good(good);
	if (entry == nullptr)
	{
		return 0.0f;
	}
	return entry->info.rep;
}

float LocationMarket::get_rank(unsigned int good)
{
	const LocationMarketGood* entry = find_good(good);
	if (entry == nullptr)
	{
		return -1.0f;
	}
	return entry->info.rank;
}

void LocationMarket::buy(unsigned int base, unsigned int good, unsigned int count)
{
	SGFGoodBuyInfo info;
	info.unknown00 = base;
	info.unknown04 = 0;
	info.unknown08 = good;
	info.unknown0C = count;
	g_pServer->GFGoodBuy(info, clientID);
}

void LocationMarket::sell(unsigned int base, unsigned int good, unsigned int count)
{
	SGFGoodSellInfo info;
	info.unknown00 = base;
	info.unknown04 = good;
	info.unknown08 = count;
	g_pServer->GFGoodSell(info, clientID);
}
