#include "Common.h"
#include "GoodDesc.h"
#include "GoodDescList.h"
#include "GoodInfo.h"
#include "GoodList.h"

/*
 * GoodItems.cpp
 *
 * The goods of a GoodDescList by id (find, add, remove) and whether the
 * items of an archetype stack.
 */

// Whether items of the archetype stack: its good's flag (false without a
// good).
bool arch_is_combinable(unsigned int arch_id)
{
	const GoodInfo* good = GoodList::find_by_archetype(arch_id);
	return good != nullptr && good->multiCount;
}

GoodDesc* find_good_item(GoodDescList* list, unsigned int id, MetaNode<GoodDesc>** node)
{
	GoodDesc* good = nullptr;
	MetaNode<GoodDesc>* good_node = nullptr;
	MetaNode<GoodDesc>* current = nullptr;
	while (list->traverse(current))
	{
		if (current->data->id == id)
		{
			good = current->data;
			good_node = current;
		}
	}
	if (node != nullptr)
	{
		*node = good_node;
	}
	return good;
}

int add_good_item(unsigned int id, int count, float unknown08, float unknown0C, bool combine, GoodDescList* list)
{
	GoodDesc* good = find_good_item(list, id, nullptr);
	if (good != nullptr && combine)
	{
		good->count += count;
		return 1;
	}

	good = new GoodDesc;
	good->id = id;
	good->count = count;
	good->unknown08 = unknown08;
	good->unknown0C = unknown0C;
	list->append(good);
	return 0;
}

int remove_good_item(unsigned int id, int count, GoodDescList* list)
{
	MetaNode<GoodDesc>* node;
	GoodDesc* good = find_good_item(list, id, &node);
	if (good == nullptr)
	{
		return -1;
	}

	if (count != -1)
	{
		good->count -= count;
	}
	else
	{
		good->count = 0;
	}

	if (good->count != 0)
	{
		return 1;
	}
	delete node->data;
	node->data = nullptr;
	list->remove(node);
	return 0;
}
