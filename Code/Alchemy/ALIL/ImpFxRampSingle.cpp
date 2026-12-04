#include "ALIL/ImpFxRamp.h"
#include "ALIL/ImpFxCurves.h"

/*
 * ImpFxRampSingle.cpp
 *
 * "FxRampSingle": a float over time, eased between its keys (IRampSingle).
 */

class FxRampSingle : public ImpFxLeafRamp<IRampSingle, float>
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxRampSingle)
	DACOM_INTERFACE_ENTRY2(IID_IRampSingle, IRampSingle)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IDAComponent)
	END_DACOM_MAP()

	// The factory's initialisation: smooth easing and the one key 0 at 0.
	GENRESULT init(const DACOMDESC* descriptor)
	{
		clear();
		set_easing(FXEASE_SMOOTH);
		const float zero = 0.0f;
		add_key(0.0f, &zero);
		return GR_OK;
	}

	GENRESULT DACOM_API copy_from(IRampSingle* source) override
	{
		clear();
		set_easing(source->get_easing());

		const int count = source->get_key_count();
		for (int i = 0; i < count; i++)
		{
			float time;
			float value;
			source->get_key_time(i, &time);
			source->get_key_value(i, &value);
			add_key(time, &value);
		}
		return GR_OK;
	}

	int DACOM_API add_key(float time, const float* value) override
	{
		return add_value(time, *value);
	}

	GENRESULT DACOM_API get_key_value(int index, float* value) override
	{
		*value = keys[index].value;
		return GR_OK;
	}

	GENRESULT DACOM_API set_key_value(int index, const float* value) override
	{
		keys[index].value = *value;
		return GR_OK;
	}

	float DACOM_API sample(float time) override
	{
		// A curve without keys (shipped: a read of the missing first key) is 0.
		if (keys.empty())
		{
			return 0.0f;
		}

		const Key* lower;
		float fraction;
		float value;
		if (!find(time, lower, fraction, value))
		{
			return value;
		}
		return ease(lower[0].value, lower[1].value, fraction);
	}

private:
	// The value a fraction of the way between two keys. (An easing beyond the
	// known ones is linear; shipped: a call through the word behind the
	// table of easing functions.)
	float ease(float from, float to, float fraction) const
	{
		float eased;
		switch (easing)
		{
		case FXEASE_STEP:
			return from;

		case FXEASE_IN:
			return (to - from) * (fraction * fraction) + from;

		case FXEASE_OUT:
			return (1.0f - (1.0f - fraction) * (1.0f - fraction)) * (to - from) + from;

		case FXEASE_SMOOTH:
			return (to - from) * ((fraction * -2.0f + 3.0f) * fraction * fraction) + from;

		case FXEASE_IN_RISING:
			if (from < to)
			{
				eased = fraction * fraction;
			}
			else
			{
				eased = 1.0f - (1.0f - fraction) * (1.0f - fraction);
			}
			return eased * (to - from) + from;

		case FXEASE_IN_FALLING:
			if (to < from)
			{
				eased = fraction * fraction;
			}
			else
			{
				eased = 1.0f - (1.0f - fraction) * (1.0f - fraction);
			}
			return eased * (to - from) + from;
		}
		return (to - from) * fraction + from;
	}
};

IRampSingle* NewRampSingle()
{
	return new DAComponent<FxRampSingle>;
}

void RegisterFxRampSingle()
{
	FxRegisterClass<FxRampSingle>("FxRampSingle");
}
