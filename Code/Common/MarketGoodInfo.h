#pragma once

#ifndef MARKETGOODINFO_H
#define MARKETGOODINFO_H

#include "Common.h"

/*
 * MarketGoodInfo.h
 *
 * One good of a base's market: its price, the stock the base keeps, whether
 * the base sells or buys it, and the reputation and rank a player needs.
 * operator= is the implicit one.
 */

// Whether a base sells or buys a good (the enumerators are not known: the
// server treats 0 and 2 as sold, 0 and 1 as bought).
enum TransactionType : int
{
};

struct COMMON_DEC MarketGoodInfo
{
	MarketGoodInfo();

	unsigned int goodID;
	float price;							// 1 when constructed
	int minimum;
	int stock;
	TransactionType transType;
	float rep;
	float rank;								// -1 when constructed
};

// Whether the base sells the good (0, 2) and whether it buys it (0, 1).
inline bool IsSoldByBase(const MarketGoodInfo& good)
{
	return good.transType == 0 || good.transType == 2;
}

inline bool IsBoughtByBase(const MarketGoodInfo& good)
{
	return good.transType == 0 || good.transType == 1;
}

#endif // MARKETGOODINFO_H
