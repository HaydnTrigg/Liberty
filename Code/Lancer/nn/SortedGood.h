#pragma once

#ifndef LANCER_NN_SORTEDGOOD_H
#define LANCER_NN_SORTEDGOOD_H

/*
 * nn/SortedGood.h
 *
 * The two records a list of a base's market goods is sorted by name with
 * (the help window's trade of a base, the dealer's commodities and
 * equipment): each good with the index of its name, and the names read from
 * the goods' string resources.
 */

struct LocationMarketGood;

// A good of the list being sorted and the index of its name.
struct SortedGood
{
	const LocationMarketGood* good;
	int index;							// into the GoodName array
};

// A good's name (its string resource, empty when the good has no archetype).
struct GoodName
{
	wchar_t text[64];
};

#endif // LANCER_NN_SORTEDGOOD_H
