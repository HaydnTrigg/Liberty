#include <bit>
#include <cmath>
#include <vector>

#include "AlchemyInternal.h"
#include "ALIL/ImpFxCurves.h"

/*
 * ImpFxAnimatedSingle.cpp
 *
 * "FxAnimatedSingle": a float over time as a curve of cubic Hermite segments
 * (IAnimatedSingle), with a default value that answers until the first key is
 * added.
 *
 * The curve is the library's own HermiteCurve: a sibling of THORN's
 * (ParamCurve), with the extend modes that say what the curve does before its
 * first and behind its last key.
 */

//--------------------------------------------------------------------------//
// HermiteCurve
//--------------------------------------------------------------------------//

// The shapes apply_tangent_preset gives every segment of a curve.
enum HermiteCurveType
{
	HCT_STEP = 0,
	HCT_LINEAR,
	HCT_RAMP_UP,
	HCT_RAMP_DOWN,
	HCT_SMOOTH,
	HCT_BUMP_OUT,
	HCT_BUMP_IN
};

// What a curve does outside of its keys, before the first (the low nibble of
// HermiteCurve::extend) and behind the last one (the high nibble).
enum HermiteExtend
{
	HEX_CONSTANT = 0,			// the value of the first / last key
	HEX_REPEAT,					// the curve starts over
	HEX_OFFSET,					// the curve starts over, shifted by the height of the whole curve
	HEX_OSCILLATE,				// the curve runs back and forth
	HEX_LINEAR,					// the tangent of the first / last key goes on

	HEX_PRE_MASK = 0x0F,
	HEX_POST_MASK = 0xF0
};

#define MIN_KEY_DISTANCE	0.0001f

// The out slope of a key that holds its value until the next key (the bits of
// the integer -1).
static const U32 HERMITE_STEP = 0xFFFFFFFF;

struct HermiteKey
{
	float value;
	float time;
	float in;		// the slope of the segment that ends here
	float out;		// the slope of the segment that starts here (HERMITE_STEP: none)

	bool is_step() const
	{
		return std::bit_cast<U32>(out) == HERMITE_STEP;
	}
};

/*
 * A float to an integer by truncation, the way the curve has always converted:
 * through a 64-bit integer, of which the low word is kept; a value beyond the
 * 64-bit range (or NaN) gives 0.
 */
static int TruncateToInt(float value)
{
	if (!(value > -9.2e18f && value < 9.2e18f))
	{
		return 0;
	}
	return static_cast<int>(static_cast<long long>(value));
}

struct HermiteCurve
{
	void set_tangents(int type);
	int move_key(int index, float time);
	int add_key(const HermiteKey& key);
	float evaluate(float t) const;

	int extend = HEX_CONSTANT;
	std::vector<HermiteKey> keys;
};

// Gives every segment of the curve the tangents of one of the fixed shapes.
void HermiteCurve::set_tangents(int type)
{
	// As shipped: the extend modes are cleared as well.
	extend = HEX_CONSTANT;

	for (size_t i = 1; i < keys.size(); i++)
	{
		HermiteKey& p0 = keys[i - 1];
		HermiteKey& p1 = keys[i];

		float dt = p1.time - p0.time;
		const float dv = p1.value - p0.value;
		if (dt < MIN_KEY_DISTANCE)
		{
			dt = MIN_KEY_DISTANCE;
		}

		switch (type)
		{
		case HCT_STEP:
			p0.out = std::bit_cast<float>(HERMITE_STEP);
			break;

		case HCT_LINEAR:
			p0.out = p1.in = dv / dt;
			break;

		case HCT_SMOOTH:
			p0.out = 0.0f;
			p1.in = 0.0f;
			break;

		case HCT_BUMP_OUT:
			if (p0.value > p1.value)
			{
				p0.out = 0.0f;
				p1.in = dv / (dt * 0.5f);
			}
			else
			{
				p0.out = dv / (dt * 0.5f);
				p1.in = 0.0f;
			}
			break;

		case HCT_BUMP_IN:
			if (!(p0.value < p1.value))
			{
				p0.out = dv / (dt * 0.5f);
				p1.in = 0.0f;
				break;
			}
			// a rising segment: as HCT_RAMP_UP
			[[fallthrough]];

		case HCT_RAMP_UP:
			p0.out = 0.0f;
			p1.in = dv / (dt * 0.5f);
			break;

		case HCT_RAMP_DOWN:
			p0.out = dv / (dt * 0.5f);
			p1.in = 0.0f;
			break;
		}
	}
}

/*
 * Gives a key a new time; its new index. The key keeps its place when the
 * first other key at or before the new time is the one behind it; otherwise
 * it is taken out and added again.
 */
int HermiteCurve::move_key(int index, float time)
{
	const int count = static_cast<int>(keys.size());
	int i = 0;
	for (; i < count; i++)
	{
		if (time >= keys[i].time && i != index)
		{
			break;
		}
	}

	if (i == index + 1)
	{
		keys[index].time = time;
		return index;
	}

	HermiteKey key = keys[index];
	key.time = time;
	keys.erase(keys.begin() + index);
	return add_key(key);
}

// Puts the key in front of the keys of the same or a later time; its index.
int HermiteCurve::add_key(const HermiteKey& key)
{
	int i = 0;
	while (i < static_cast<int>(keys.size()) && !(key.time <= keys[i].time))
	{
		i++;
	}
	keys.insert(keys.begin() + i, key);
	return i;
}

// The cubic Hermite interpolant between two keys.
static float CalculateHermite(const HermiteKey* p0, const HermiteKey* p1, float t)
{
	if (p0->time == t)
	{
		return p0->value;
	}
	if (p1->time == t)
	{
		return p1->value;
	}

	const float dt = p1->time - p0->time;
	t = (t - p0->time) / dt;

	if (p0->is_step())
	{
		return p0->value;
	}

	const float t2 = t * t;
	const float t3 = t * t2;

	// the Hermite basis functions
	const float h00 = 2.0f * t3 - 3.0f * t2 + 1.0f;
	const float h01 = 3.0f * t2 - 2.0f * t3;
	const float h10 = t3 - 2.0f * t2 + t;
	const float h11 = t3 - t2;

	float result = h10 * p0->out * dt;
	result += h11 * p1->in * dt;
	result += h00 * p0->value;
	result += h01 * p1->value;
	return result;
}

// The value of the curve at t; outside of the keys the extend modes decide.
// The curve has at least one key.
float HermiteCurve::evaluate(float t) const
{
	const HermiteKey* firstKey = keys.data();

	if (keys.size() == 1)
	{
		if (t == firstKey->time || (t < firstKey->time && (extend & HEX_LINEAR) == 0))
		{
			return firstKey->value;
		}
		if (t > firstKey->time && (extend & (HEX_LINEAR << 4)) == 0)
		{
			return firstKey->value;
		}
	}

	const int segments = static_cast<int>(keys.size()) - 1;
	const HermiteKey* lastKey = firstKey + segments;
	const float firstTime = firstKey->time;
	const float lastTime = lastKey->time;
	const float firstValue = firstKey->value;
	const float lastValue = lastKey->value;
	const float length = lastTime - firstTime;
	float offset = 0.0f;

	if (t < firstTime || t > lastTime)
	{
		const bool before = t < firstTime;
		const int mode = before ? (extend & HEX_PRE_MASK) : ((extend & HEX_POST_MASK) >> 4);
		if (mode == HEX_CONSTANT)
		{
			return before ? firstValue : lastValue;
		}

		// How far beyond the first key (rest), and how many whole curve
		// lengths that are (rounded down).
		const float rest = std::fmod(t - firstTime, length);
		float turns = (t - firstTime) / length;
		if (turns < 0.0f)
		{
			turns = turns - 1.0f;
		}
		const float cycles = static_cast<float>(TruncateToInt(turns));

		switch (mode)
		{
		case HEX_REPEAT:
			t = before ? rest + lastTime : rest + firstTime;
			break;

		case HEX_OFFSET:
			t = before ? rest + lastTime : rest + firstTime;
			offset = (lastValue - firstValue) * cycles;
			break;

		case HEX_OSCILLATE:
			if (before)
			{
				t = (TruncateToInt(cycles) & 1) != 0 ? firstTime - rest : rest + lastTime;
			}
			else
			{
				t = (TruncateToInt(cycles) & 1) != 0 ? lastTime - rest : rest + firstTime;
			}
			break;

		case HEX_LINEAR:
			if (before)
			{
				return firstKey->value - (firstKey->time - t) * firstKey->in;
			}
			return lastKey->value - (lastKey->time - t) * lastKey->out;
		}
	}

	// Guess the segment, then search from there. (An extend mode beyond the
	// known ones leaves the time outside the keys: the guess is kept to the
	// keys; shipped: a read outside them.)
	int guess = TruncateToInt((t - firstTime) / length * static_cast<float>(segments));
	if (guess < 0)
	{
		guess = 0;
	}
	else if (guess > segments)
	{
		guess = segments;
	}
	const HermiteKey* key = firstKey + guess;
	const HermiteKey* p0;
	const HermiteKey* p1;

	if (key->time > t)
	{
		while (key > firstKey)
		{
			if (key->time < t)
			{
				break;
			}
			key--;
		}
		p0 = key;
		p1 = key + 1;
	}
	else
	{
		while (key <= lastKey)
		{
			if (key->time > t)
			{
				break;
			}
			key++;
		}
		p1 = key;
		p0 = key - 1;

		// A time that wrapped to just beyond the last key (rounding) has no
		// key behind it (shipped: a read past the keys).
		if (p1 > lastKey && p0->time != t)
		{
			return p0->value + offset;
		}
	}

	return CalculateHermite(p0, p1, t) + offset;
}

//--------------------------------------------------------------------------//
// FxAnimatedSingle
//--------------------------------------------------------------------------//

class FxAnimatedSingle : public IAnimatedSingle
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxAnimatedSingle)
	DACOM_INTERFACE_ENTRY2(IID_IAnimatedSingle, IAnimatedSingle)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IDAComponent)
	END_DACOM_MAP()

	virtual ~FxAnimatedSingle()
	{
		delete curve;
	}

	// The factory's initialisation: no keys.
	GENRESULT init(const DACOMDESC* descriptor)
	{
		return clear();
	}

	// The keys go; the curve (and its extend modes) stays.
	GENRESULT DACOM_API clear() override
	{
		if (curve != nullptr)
		{
			curve->keys.clear();
		}
		return GR_OK;
	}

	GENRESULT DACOM_API copy_from(IAnimatedSingle* source) override
	{
		clear();

		const int count = source->get_key_count();
		for (int i = 0; i < count; i++)
		{
			float time;
			FxAnimatedKey key = { 0.0f, 0.0f, 0.0f };
			source->get_key_time(i, &time);
			source->get_key(i, &key);
			add_key(time, &key);
		}

		U32 extrapolation;
		source->get_extrapolation(&extrapolation);
		set_extrapolation(extrapolation);

		float value;
		source->get_default_value(&value);
		set_default_value(value);
		return GR_OK;
	}

	int DACOM_API get_key_count() override
	{
		return curve != nullptr ? static_cast<int>(curve->keys.size()) : 0;
	}

	GENRESULT DACOM_API set_default_value(float value) override
	{
		defaultValue = value;
		return GR_OK;
	}

	GENRESULT DACOM_API get_default_value(float* value) override
	{
		*value = defaultValue;
		return GR_OK;
	}

	int DACOM_API add_key(float time, const FxAnimatedKey* key) override
	{
		if (curve == nullptr)
		{
			curve = new HermiteCurve;
		}
		return curve->add_key(HermiteKey{ key->value, time, key->slopeIn, key->slopeOut });
	}

	GENRESULT DACOM_API remove_key(int index) override
	{
		curve->keys.erase(curve->keys.begin() + index);
		return GR_OK;
	}

	// The default value answers while the curve has no keys. (Shipped: only
	// before the first key was added; a curve emptied again by clear or
	// remove_key read its missing keys.)
	float DACOM_API sample(float time) override
	{
		if (curve != nullptr && !curve->keys.empty())
		{
			return curve->evaluate(time);
		}
		return defaultValue;
	}

	GENRESULT DACOM_API get_key_time(int index, float* time) override
	{
		*time = curve != nullptr ? curve->keys[index].time : 0.0f;
		return GR_OK;
	}

	GENRESULT DACOM_API get_key(int index, FxAnimatedKey* key) override
	{
		FxAnimatedKey result = { 0.0f, 0.0f, 0.0f };
		if (curve != nullptr)
		{
			const HermiteKey& hermite = curve->keys[index];
			result.slopeIn = hermite.in;
			result.slopeOut = hermite.out;
			result.value = hermite.value;
		}
		*key = result;
		return GR_OK;
	}

	GENRESULT DACOM_API set_key_time(int index, float time, int* newIndex) override
	{
		if (curve == nullptr)
		{
			return GR_GENERIC;
		}
		*newIndex = curve->move_key(index, time);
		return GR_OK;
	}

	GENRESULT DACOM_API set_key(int index, const FxAnimatedKey* key) override
	{
		if (curve == nullptr)
		{
			return GR_GENERIC;
		}
		HermiteKey& hermite = curve->keys[index];
		hermite.in = key->slopeIn;
		hermite.out = key->slopeOut;
		hermite.value = key->value;
		return GR_OK;
	}

	GENRESULT DACOM_API set_extrapolation(U32 flags) override
	{
		if (curve == nullptr)
		{
			return GR_GENERIC;
		}
		curve->extend = static_cast<int>(flags);
		return GR_OK;
	}

	GENRESULT DACOM_API get_extrapolation(U32* flags) override
	{
		*flags = curve != nullptr ? static_cast<U32>(curve->extend) : 0;
		return GR_OK;
	}

	GENRESULT DACOM_API apply_tangent_preset(U32 preset) override
	{
		if (curve == nullptr)
		{
			return GR_GENERIC;
		}
		curve->set_tangents(static_cast<int>(preset));
		return GR_OK;
	}

private:
	float defaultValue = 1.0f;
	HermiteCurve* curve = nullptr;		// made by the first add_key
};

IAnimatedSingle* NewAnimatedSingle()
{
	return new DAComponent<FxAnimatedSingle>;
}

void RegisterFxAnimatedSingle()
{
	FxRegisterClass<FxAnimatedSingle>("FxAnimatedSingle");
}
