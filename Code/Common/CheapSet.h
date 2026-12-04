#pragma once

#ifndef CHEAPSET_H
#define CHEAPSET_H

#include <utility>
#include <vector>

/*
 * CheapSet.h
 *
 * A small set kept in a vector: a linear search, new elements at the end,
 * the insert result of std::set. The comparison type is part of the name
 * (CheapSet<CObject *, std::less<CObject *>> is in exported signatures:
 * CObject::get_intruder_set_r, PhySys::PhyCollisionStateManager::
 * get_intruding_cobjs) and is not used.
 */

template <class T, class Compare>
struct CheapSet
{
	typedef typename std::vector<T>::iterator iterator;
	typedef typename std::vector<T>::const_iterator const_iterator;

	iterator begin()
	{
		return elems.begin();
	}

	iterator end()
	{
		return elems.end();
	}

	const_iterator begin() const
	{
		return elems.begin();
	}

	const_iterator end() const
	{
		return elems.end();
	}

	int size() const
	{
		return static_cast<int>(elems.size());
	}

	// The element that equals 'value'; end() when there is none.
	iterator find(const T& value)
	{
		for (iterator it = elems.begin(); it != elems.end(); ++it)
		{
			if (*it == value)
			{
				return it;
			}
		}
		return elems.end();
	}

	const_iterator find(const T& value) const
	{
		for (const_iterator it = elems.begin(); it != elems.end(); ++it)
		{
			if (*it == value)
			{
				return it;
			}
		}
		return elems.end();
	}

	bool contains(const T& value) const
	{
		return find(value) != end();
	}

	void clear()
	{
		elems.clear();
	}

	std::pair<iterator, bool> insert(const T& value)
	{
		iterator it = find(value);
		if (it == elems.end())
		{
			elems.push_back(value);
			return std::pair<iterator, bool>(find(value), true);
		}
		return std::pair<iterator, bool>(it, false);
	}

	std::vector<T> elems;
};

#endif // CHEAPSET_H
