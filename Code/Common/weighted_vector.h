#pragma once

#ifndef WEIGHTED_VECTOR_H
#define WEIGHTED_VECTOR_H

#include <stdlib.h>

#include <vector>

#include "Common.h"

/*
 * weighted_vector.h
 *
 * A vector of (value, weight) pairs with a weighted random pick: a zone's
 * population of encounters (Universe::IZone::get_population,
 * pub::Zone::GetPopulation). The members are inline; Common.dll exports those
 * of weighted_vector<unsigned int>. A plain vector of values becomes one with
 * the weight 1 for every value.
 */

template <class T>
class weighted_vector : public std::vector<std::pair<T, float>>
{
public:
	typedef std::vector<std::pair<T, float>> base;

	weighted_vector()
	{
	}

	weighted_vector(const std::vector<T>& values)
	{
		*this = values;
	}

	~weighted_vector()
	{
	}

	const weighted_vector& operator=(const std::vector<T>& values)
	{
		this->clear();
		this->reserve(values.size());
		for (typename std::vector<T>::const_iterator it = values.begin(); it != values.end(); ++it)
		{
			this->push_back(std::pair<T, float>(*it, 1.0f));
		}
		return *this;
	}

	const weighted_vector& operator=(const weighted_vector& other)
	{
		this->clear();
		this->reserve(other.size());
		for (typename base::const_iterator it = other.begin(); it != other.end(); ++it)
		{
			this->push_back(*it);
		}
		return *this;
	}

	float GetSumOfWeights() const
	{
		float sum = 0.0f;
		for (typename base::const_iterator it = this->begin(); it != this->end(); ++it)
		{
			sum += it->second;
		}
		return sum;
	}

	// A value picked at random by weight; end() when all weights are 0.
	typename base::iterator Pick()
	{
		return this->begin() + (static_cast<const weighted_vector*>(this)->Pick() - this->cbegin());
	}

	typename base::const_iterator Pick() const
	{
		const typename base::const_iterator last = this->end();
		const float sum = GetSumOfWeights();
		if (sum == 0.0f)
		{
			return last;
		}

		const float pick = rand() * (1.0f / 32768.0f) * sum;
		float total = 0.0f;
		for (typename base::const_iterator it = this->begin(); it != last; ++it)
		{
			total += it->second;
			if (pick <= total)
			{
				return it;
			}
		}
		return last;
	}
};

#endif // WEIGHTED_VECTOR_H
