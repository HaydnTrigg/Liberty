#pragma once

#ifndef LANCER_GF_LOCATIONMARKET_H
#define LANCER_GF_LOCATIONMARKET_H

#include <list>
#include <map>

#include <Common/MarketGoodInfo.h>

/*
 * gf/LocationMarket.h
 *
 * The market of a base as the client knows it (gf/LocationMarket.cpp, the
 * second part of the location controller): one entry for each good of
 * goods.ini, the base's MarketGoodInfo (or the good's defaults when the base
 * does not trade it) with the count the base has and a random price factor
 * within the base's price variance. The location controller keeps one for each
 * base the player is at (LocationController::get_market); the dealers
 * (nn/NN_Inventory, nn/NN_ShipTrader, nn/NN_Repair ...) and the room's ships
 * read it, and the purchases go to the server through it.
 */

class BaseData;

struct LocationMarketGood
{
	MarketGoodInfo info;				// the base's market entry (goodID: the good)
	int count = 0;						// how many the base has: 0x7F000000 (unlimited) or 0
	float price_scale = 0.0f;			// the price factor (random, 1 +- the base's variance)
	bool buyable = false;				// the player can buy it from the dealer (nn/NN_Inventory's sorts set it)
};

class LocationMarket
{
public:
	// The entry of a good (nullptr: none).
	LocationMarketGood* find_good(unsigned int good);

	// An entry for each good of goods.ini (base nullptr: the current base's
	// market).
	void init(float variance, BaseData* base);

	// The goods of a GoodInfo category (3: the ship packages) that the base
	// has, appended to the list; returns how many.
	int find_goods(std::list<const LocationMarketGood*>& goods, int category);

	// The price of a good at the base: its price times the factor, whole
	// credits, at most 9999999 (0: not on the market).
	float get_price(unsigned int good);

	// -1: not on the market.
	int get_transaction_type(unsigned int good);

	// The reputation (0: not on the market) and the rank (-1: not on the
	// market) the good needs.
	float get_rep(unsigned int good);
	float get_rank(unsigned int good);

	// The player buys / sells a good (IServer::GFGoodBuy / GFGoodSell).
	void buy(unsigned int base, unsigned int good, unsigned int count);
	void sell(unsigned int base, unsigned int good, unsigned int count);

	std::map<unsigned int, LocationMarketGood> goods;
};

#endif // LANCER_GF_LOCATIONMARKET_H
