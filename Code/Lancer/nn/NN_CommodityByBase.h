#pragma once

#ifndef LANCER_NN_NN_COMMODITYBYBASE_H
#define LANCER_NN_NN_COMMODITYBYBASE_H

/*
 * nn/NN_CommodityByBase.h
 *
 * The window of the bases that trade a commodity (NN_CommodityByBase,
 * private to nn/NN_CommodityByBase.cpp) as the inventory's information text
 * uses it: the same list as text.
 */

class RenderDisplayList;

// The bases the player knows that trade the commodity of an archetype,
// dearest first, appended to the display list: a line of each with its price,
// base and system, and whether it has stock.
void NN_CommodityByBase_AppendBases(RenderDisplayList& list, unsigned int arch);

#endif // LANCER_NN_NN_COMMODITYBYBASE_H
