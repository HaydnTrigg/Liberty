#pragma once

#ifndef GOODDESCLIST_H
#define GOODDESCLIST_H

#include "Common.h"
#include "GoodDesc.h"
#include "MetaList.h"

/*
 * GoodDescList.h
 *
 * The goods of a trade offer: an OwnerList of GoodDesc. Common.dll exports
 * the list classes for GoodDesc: COMMON_DEC on GoodDescList carries over to
 * its template bases (OwnerList<GoodDesc>, MetaList<GoodDesc>), so they are
 * exported by Common and imported by the other modules. The copy constructor
 * and operator= copy the goods; the destructor is the implicit one.
 */

struct COMMON_DEC GoodDescList : public OwnerList<GoodDesc>
{
	GoodDescList()
	{
	}

	GoodDescList(const GoodDescList& list);
	const GoodDescList& operator=(const GoodDescList& list);
};

// The last good of that id in the list (and its node, when 'node' is not
// null).
COMMON_DEC GoodDesc* find_good_item(GoodDescList* list, unsigned int id, MetaNode<GoodDesc>** node);

// Adds 'count' to the good of that id when combining, else appends a new
// one; 1 when combined, 0 when appended.
COMMON_DEC int add_good_item(unsigned int id, int count, float unknown08, float unknown0C, bool combine, GoodDescList* list);

// Takes 'count' (all when -1) off the good of that id: 0 when it is gone, 1
// when some are left, -1 when there is no such good.
COMMON_DEC int remove_good_item(unsigned int id, int count, GoodDescList* list);

#endif // GOODDESCLIST_H
