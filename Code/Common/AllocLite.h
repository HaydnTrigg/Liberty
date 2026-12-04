#pragma once

#ifndef ALLOCLITE_H
#define ALLOCLITE_H

#include <stddef.h>

#include <limits.h>
#include <new>

/*
 * AllocLite.h
 *
 * A standard allocator that keeps the blocks it is given back on a free list
 * of its own and hands them out again, to spare the heap the many small
 * allocations of a node based container (std::list, std::map). Every
 * instantiation (after the container's rebind: every node type) has a free
 * list of its own; the blocks on it all have the node's size, so the
 * allocator suits node based containers only, one node at a time.
 *
 * The allocator objects count themselves: when the last one of a type goes
 * away the kept blocks go back to the heap (shrink() does that at any time).
 *
 * Common.dll's object lists (CObject's, AnimDB's) use it. It is private to
 * the library: the lists of its public classes use the standard allocator.
 */

template <class T>
class AllocLite
{
public:
	typedef T value_type;

	AllocLite() noexcept
	{
		heap_ref++;
	}

	AllocLite(const AllocLite&) noexcept
	{
		heap_ref++;
	}

	template <class U>
	AllocLite(const AllocLite<U>&) noexcept
	{
		heap_ref++;
	}

	~AllocLite()
	{
		if (--heap_ref == 0)
		{
			shrink();
		}
	}

	AllocLite& operator=(const AllocLite&) noexcept
	{
		return *this;
	}

	// A kept block if there is one, else a new one.
	T* allocate(size_t count)
	{
		if (count == 1 && Head != nullptr)
		{
			NextOverlay* const block = Head;
			Head = block->next;
			free_count--;
			return reinterpret_cast<T*>(block);
		}

		return static_cast<T*>(::operator new(count * sizeof(T) < sizeof(NextOverlay) ? sizeof(NextOverlay) : count * sizeof(T)));
	}

	// The block is kept for the next allocation.
	void deallocate(T* block, size_t count) noexcept
	{
		if (count == 1 && free_count < INT_MAX)
		{
			NextOverlay* const kept = reinterpret_cast<NextOverlay*>(block);
			kept->next = Head;
			Head = kept;
			free_count++;
		}
		else
		{
			::operator delete(block);
		}
	}

	// Gives the kept blocks back to the heap.
	static void shrink()
	{
		NextOverlay* block = Head;
		while (block != nullptr)
		{
			NextOverlay* const next = block->next;
			::operator delete(block);
			block = next;
		}

		Head = nullptr;
		free_count = 0;
	}

	template <class U>
	bool operator==(const AllocLite<U>&) const noexcept
	{
		return true;
	}

	template <class U>
	bool operator!=(const AllocLite<U>&) const noexcept
	{
		return false;
	}

private:
	// A kept block is linked through its first pointer.
	struct NextOverlay
	{
		NextOverlay* next;
	};

	static inline NextOverlay* Head = nullptr;
	static inline int heap_ref = 0;
	static inline int free_count = 0;
};

#endif // ALLOCLITE_H
