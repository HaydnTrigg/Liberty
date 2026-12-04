#pragma once

#ifndef IMPFXRAMP_H
#define IMPFXRAMP_H

#include <vector>

#include "AlchemyInternal.h"

/*
 * ImpFxRamp.h
 *
 * What the curve units of ALIL share (private to ImpFxRamp.cpp,
 * ImpFxRampSingle.cpp and ImpFxRampColor.cpp): the key arrays, the leaf ramps
 * (keys {time, value} with a cached segment: FxRampSingle, FxRampColor) and
 * the ramps of curves (keys {parameter, curve}: FxRampSingleRamp,
 * FxRampColorRamp, FxAnimatedSingleRamp).
 */

// The easing between two keys (get_easing / set_easing).
enum FxEasing
{
	FXEASE_STEP				= 0,	// the value of the lower key
	FXEASE_LINEAR			= 1,
	FXEASE_IN				= 2,	// f * f
	FXEASE_OUT				= 3,	// 1 - (1 - f)^2
	FXEASE_SMOOTH			= 4,	// (3 - 2f) * f * f; the default
	FXEASE_IN_RISING		= 5,	// FXEASE_IN where the value rises, FXEASE_OUT elsewhere
	FXEASE_IN_FALLING		= 6		// FXEASE_IN where the value falls, FXEASE_OUT elsewhere
};

// The colour of a packed 0xRRGGBB a fraction of the way to another: each
// channel moves by (difference * (int) (fraction * 255)) >> 8.
inline U32 MixColors(U32 from, U32 to, float fraction)
{
	const int scaled = static_cast<int>(fraction * 255.0f);
	const int red0 = (from >> 16) & 0xFF;
	const int green0 = (from >> 8) & 0xFF;
	const int blue0 = from & 0xFF;
	const int red1 = (to >> 16) & 0xFF;
	const int green1 = (to >> 8) & 0xFF;
	const int blue1 = to & 0xFF;

	const int red = red0 + (((red1 - red0) * scaled) >> 8);
	const int green = green0 + (((green1 - green0) * scaled) >> 8);
	const int blue = blue0 + (((blue1 - blue0) * scaled) >> 8);

	return ((red << 16) & 0xFF0000) | ((green << 8) & 0xFF00) | (blue & 0xFF);
}

//--------------------------------------------------------------------------//
// Key arrays
//--------------------------------------------------------------------------//
//
// The keys are kept in the order of their time (a ramp of curves: of their
// parameter). Key is any type with a float member time.
//

// Puts the key behind the keys of the same or an earlier time; its index.
template <class Key>
int FxInsertKey(std::vector<Key>& keys, const Key& key)
{
	int index = 0;
	while (index < static_cast<int>(keys.size()) && !(key.time < keys[index].time))
	{
		index++;
	}
	keys.insert(keys.begin() + index, key);
	return index;
}

/*
 * Gives a key a new time; its new index. A key that stays between its
 * neighbours just takes the time. Otherwise it moves: forwards in front of the
 * first later key, backwards behind the first earlier one.
 */
template <class Key>
int FxMoveKey(std::vector<Key>& keys, int index, float time)
{
	const int count = static_cast<int>(keys.size());
	int moved = index;

	if (time > keys[index].time)
	{
		if (index + 1 == count || time <= keys[index + 1].time)
		{
			keys[index].time = time;
		}
		else
		{
			int next = index + 1;
			for (; next != count; next++, moved++)
			{
				if (keys[next].time > time)
				{
					break;
				}
			}

			Key key = keys[index];
			key.time = time;
			keys.erase(keys.begin() + index);
			keys.insert(keys.begin() + (next - 1), key);
		}
	}
	else if (time < keys[index].time)
	{
		if (index == 0 || time >= keys[index - 1].time)
		{
			keys[index].time = time;
		}
		else
		{
			int previous = index - 1;
			for (; previous != -1; previous--, moved--)
			{
				if (keys[previous].time < time)
				{
					break;
				}
			}

			Key key = keys[index];
			key.time = time;
			keys.erase(keys.begin() + index);
			keys.insert(keys.begin() + (previous + 1), key);
		}
	}
	return moved;
}

//--------------------------------------------------------------------------//
// Leaf ramps
//--------------------------------------------------------------------------//

/*
 * The keys {time, value} of FxRampSingle (a float) and FxRampColor (a packed
 * colour) and what the two have in common. A sample remembers the segment it
 * fell into and the inverse of its length; the next sample searches from
 * there.
 */
template <class Interface, class Value>
class ImpFxLeafRamp : public Interface
{
public:
	struct Key
	{
		float time;
		Value value;
	};

	GENRESULT DACOM_API clear() override
	{
		keys.clear();
		return GR_OK;
	}

	GENRESULT DACOM_API remove_key(int index) override
	{
		keys.erase(keys.begin() + index);
		reset_segment();
		return GR_OK;
	}

	GENRESULT DACOM_API get_key_time(int index, float* time) override
	{
		*time = keys[index].time;
		return GR_OK;
	}

	GENRESULT DACOM_API set_key_time(int index, float time, int* newIndex) override
	{
		const int moved = FxMoveKey(keys, index, time);
		reset_segment();
		*newIndex = moved;
		return GR_OK;
	}

	U32 DACOM_API get_easing() override
	{
		return easing;
	}

	GENRESULT DACOM_API set_easing(U32 value) override
	{
		easing = value;
		return GR_OK;
	}

	int DACOM_API get_key_count() override
	{
		return static_cast<int>(keys.size());
	}

	GENRESULT DACOM_API get_child_class_name(const char** name) override
	{
		return GR_NOT_IMPLEMENTED;
	}

protected:
	int add_value(float time, Value value)
	{
		const int index = FxInsertKey(keys, Key{ time, value });
		reset_segment();
		return index;
	}

	// The search starts over at the first segment.
	void reset_segment()
	{
		segment = 0;
		inverseLength = 0.0f;
		if (keys.size() > 1)
		{
			const float length = keys[1].time - keys[0].time;
			if (length != 0.0f)
			{
				inverseLength = 1.0f / length;
			}
		}
	}

	/*
	 * Finds the time: false with the value of the end key at or beyond the
	 * first or last key, otherwise true with the lower key of the segment and
	 * the fraction of the way to the next key.
	 */
	bool find(float time, const Key*& lower, float& fraction, Value& value)
	{
		const Key* k = keys.data();
		const int last = static_cast<int>(keys.size()) - 1;

		if (time <= k[0].time)
		{
			value = k[0].value;
			return false;
		}
		if (time >= k[last].time)
		{
			value = k[last].value;
			return false;
		}

		if (time < k[segment].time)
		{
			segment--;
			while (time < k[segment].time)
			{
				segment--;
			}
			update_length();
		}
		else if (k[segment + 1].time < time)
		{
			segment++;
			while (k[segment + 1].time < time)
			{
				segment++;
			}
			update_length();
		}

		lower = k + segment;
		fraction = (time - lower->time) * inverseLength;
		return true;
	}

	U32 easing = FXEASE_SMOOTH;
	std::vector<Key> keys;

private:
	void update_length()
	{
		const float length = keys[segment + 1].time - keys[segment].time;
		inverseLength = length != 0.0f ? 1.0f / length : 0.0f;
	}

	float inverseLength = 0.0f;	// of the segment of the last sample (0: of no length)
	int segment = 0;			// the lower key of the segment of the last sample
};

//--------------------------------------------------------------------------//
// Ramps of curves
//--------------------------------------------------------------------------//

/*
 * The keys {parameter, curve} of FxRampSingleRamp, FxRampColorRamp and
 * FxAnimatedSingleRamp. The keys hold references to their curves; copy_from
 * makes copies of the source's curves (made through DACOM by the class name
 * of the children).
 */
template <class Interface, class Curve>
class ImpFxCurveRamp : public Interface
{
public:
	struct Key
	{
		float time;				// the parameter
		COMPTR<Curve> curve;
	};

	// The factory's initialisation: no keys.
	GENRESULT init(const DACOMDESC* descriptor)
	{
		clear();
		return GR_OK;
	}

	GENRESULT DACOM_API clear() override
	{
		keys.clear();
		return GR_OK;
	}

	GENRESULT DACOM_API copy_from(Interface* source) override
	{
		clear();
		easing = source->get_easing();

		const int count = source->get_key_count();
		for (int i = 0; i < count; i++)
		{
			float parameter;
			COMPTR<Curve> curve;
			COMPTR<Curve> child;

			source->get_key_parameter(i, &parameter);
			source->get_key_curve(i, curve);
			create_child(child);
			child->copy_from(curve);
			add_key(parameter, child);
		}
		return GR_OK;
	}

	int DACOM_API add_key(float parameter, Curve* curve) override
	{
		return FxInsertKey(keys, Key{ parameter, COMPTR<Curve>(curve) });
	}

	GENRESULT DACOM_API remove_key(int index) override
	{
		keys.erase(keys.begin() + index);
		return GR_OK;
	}

	GENRESULT DACOM_API get_key_parameter(int index, float* parameter) override
	{
		*parameter = keys[index].time;
		return GR_OK;
	}

	GENRESULT DACOM_API get_key_curve(int index, Curve** curve) override
	{
		*curve = keys[index].curve;
		(*curve)->AddRef();
		return GR_OK;
	}

	GENRESULT DACOM_API set_key_parameter(int index, float parameter, int* newIndex) override
	{
		*newIndex = FxMoveKey(keys, index, parameter);
		return GR_OK;
	}

	GENRESULT DACOM_API set_key_curve(int index, Curve* curve) override
	{
		keys[index].curve = curve;
		return GR_OK;
	}

	U32 DACOM_API get_easing() override
	{
		return easing;
	}

	GENRESULT DACOM_API set_easing(U32 value) override
	{
		easing = value;
		return GR_OK;
	}

	int DACOM_API get_key_count() override
	{
		return static_cast<int>(keys.size());
	}

protected:
	// A new curve of the child class, through DACOM.
	GENRESULT create_child(Curve** curve)
	{
		const char* name;
		this->get_child_class_name(&name);

		DACOMDESC descriptor(name);
		return DACOM_Acquire()->CreateInstance(&descriptor, reinterpret_cast<void**>(curve));
	}

	/*
	 * The keys around the parameter: false with the key to sample alone (at
	 * or beyond the end keys, a single key, or no easing), otherwise true with
	 * the lower key of the two.
	 */
	bool find(float parameter, const Key*& lower) const
	{
		const Key* k = keys.data();
		const int last = static_cast<int>(keys.size()) - 1;

		if (parameter <= k[0].time || last == 0)
		{
			lower = k;
			return false;
		}
		if (parameter >= k[last].time)
		{
			lower = k + last;
			return false;
		}

		for (int i = 0; i < last; i++, k++)
		{
			if (parameter < k[1].time)
			{
				break;
			}
		}
		lower = k;
		return easing != FXEASE_STEP;
	}

	/*
	 * The weight of the upper key for the position between the two keys. The
	 * directional easings compare the samples of the two curves.
	 */
	float ease(float fraction, float lowerSample, float upperSample) const
	{
		switch (easing)
		{
		case FXEASE_IN:
			return fraction * fraction;

		case FXEASE_OUT:
			return 1.0f - (1.0f - fraction) * (1.0f - fraction);

		case FXEASE_SMOOTH:
			return fraction * ((3.0f - (fraction + fraction)) * fraction);

		// As shipped: the ramps of curves ease in where the samples fall for
		// FXEASE_IN_RISING and where they rise for FXEASE_IN_FALLING, the
		// other way round from the leaf ramps.
		case FXEASE_IN_RISING:
			if (upperSample < lowerSample)
			{
				return fraction * fraction;
			}
			return 1.0f - (1.0f - fraction) * (1.0f - fraction);

		case FXEASE_IN_FALLING:
			if (lowerSample < upperSample)
			{
				return fraction * fraction;
			}
			return 1.0f - (1.0f - fraction) * (1.0f - fraction);
		}
		return fraction;
	}

	U32 easing = FXEASE_SMOOTH;
	std::vector<Key> keys;
};

/*
 * The ramps of scalar curves (FxRampSingleRamp, FxAnimatedSingleRamp): the
 * two curves around the parameter sampled at the time and blended.
 */
template <class Interface, class Curve>
class ImpFxScalarCurveRamp : public ImpFxCurveRamp<Interface, Curve>
{
public:
	float DACOM_API sample(float parameter, float time) override
	{
		// A ramp without keys (shipped: a read of the missing first key) is 0.
		if (this->keys.empty())
		{
			return 0.0f;
		}

		const typename ImpFxCurveRamp<Interface, Curve>::Key* lower;
		if (!this->find(parameter, lower))
		{
			return lower->curve->sample(time);
		}

		const float upperSample = lower[1].curve->sample(time);
		const float lowerSample = lower[0].curve->sample(time);
		float weight = (parameter - lower[0].time) / (lower[1].time - lower[0].time);
		weight = this->ease(weight, lowerSample, upperSample);
		return upperSample * weight + lowerSample * (1.0f - weight);
	}
};

#endif // IMPFXRAMP_H
