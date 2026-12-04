#pragma once

#ifndef IMPFXPOOL_H
#define IMPFXPOOL_H

#include <vector>

/*
 * ImpFxPool.h
 *
 * A pool of equal-sized slots: the particle storage of an appearance class.
 * The free slots are handed out in the order they were given back (at first
 * in the order of the storage); the slots in use are kept in the order they
 * were handed out, so the oldest particle is the one an appearance takes over
 * when the pool is empty.
 */

class FxPool
{
public:
	// Count slots of size bytes each; what the pool held before is freed.
	void create(int slotCount, int slotSize)
	{
		clear();
		size = slotSize;
		data.resize(static_cast<size_t>(slotCount) * slotSize);
		links.resize(slotCount);
		freeCount = slotCount;
		for (int i = 0; i < slotCount; i++)
		{
			push_back(freeList, i);
		}
	}

	void clear()
	{
		data.clear();
		data.shrink_to_fit();
		links.clear();
		links.shrink_to_fit();
		usedList = List();
		freeList = List();
		size = 0;
		freeCount = 0;
	}

	// A free slot, null when there is none.
	void* alloc()
	{
		const int index = freeList.head;
		if (index < 0)
		{
			return nullptr;
		}
		freeCount--;
		unlink(freeList, index);
		push_back(usedList, index);
		return slot(index);
	}

	// Gives the slot back; returns the number of free slots.
	int free(void* block)
	{
		const int index = static_cast<int>((static_cast<unsigned char*>(block) - data.data()) / size);
		unlink(usedList, index);
		push_back(freeList, index);
		return ++freeCount;
	}

	// The slot in use the longest (null when none is).
	void* oldest()
	{
		return usedList.head >= 0 ? slot(usedList.head) : nullptr;
	}

	int free_count() const
	{
		return freeCount;
	}

private:
	struct Link
	{
		int next = -1;
		int prev = -1;
	};

	struct List
	{
		int head = -1;
		int tail = -1;
	};

	void* slot(int index)
	{
		return data.data() + static_cast<size_t>(index) * size;
	}

	void push_back(List& list, int index)
	{
		Link& link = links[index];
		link.next = -1;
		link.prev = list.tail;
		if (list.tail >= 0)
		{
			links[list.tail].next = index;
		}
		else
		{
			list.head = index;
		}
		list.tail = index;
	}

	void unlink(List& list, int index)
	{
		Link& link = links[index];
		if (link.prev >= 0)
		{
			links[link.prev].next = link.next;
		}
		else
		{
			list.head = link.next;
		}
		if (link.next >= 0)
		{
			links[link.next].prev = link.prev;
		}
		else
		{
			list.tail = link.prev;
		}
		link.next = -1;
		link.prev = -1;
	}

	std::vector<unsigned char> data;
	std::vector<Link> links;
	List usedList;
	List freeList;
	int size = 0;
	int freeCount = 0;
};

#endif // IMPFXPOOL_H
