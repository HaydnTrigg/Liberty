#include <xmmintrin.h>

#include "ALIL/ImpFxRamp.h"
#include "ALIL/ImpFxCurves.h"

/*
 * ImpFxRampColor.cpp
 *
 * "FxRampColor": a colour over time (IRampColor). The keys hold the colour
 * packed as 0xRRGGBB; the float forms of the interface convert.
 */

// A channel 0 .. 1 as a byte. Channels beyond 0 .. 1 are not clamped: a
// larger one spills into the channel above, a negative one wraps.
static U32 ChannelToByte(float channel)
{
	return static_cast<U32>(static_cast<long long>(channel * 255.0f));
}

static U32 PackColor(const float* rgb)
{
	return (ChannelToByte(rgb[0]) << 16) | (ChannelToByte(rgb[1]) << 8) | ChannelToByte(rgb[2]);
}

static void UnpackColor(U32 color, float* rgb)
{
	rgb[0] = static_cast<float>((color >> 16) & 0xFF) * 0.0039215689f;
	rgb[1] = static_cast<float>((color >> 8) & 0xFF) * 0.0039215689f;
	rgb[2] = static_cast<float>(color & 0xFF) * 0.0039215689f;
}

/*
 * The smooth easing of two packed colours: the eased fraction in 0 .. 255
 * (rounded), each channel from * (255 - f) / 256 + to * f / 256 with both
 * terms rounded down. (Unlike MixColors this darkens a colour mixed with
 * itself by up to one step.)
 */
static U32 MixColorsSmooth(U32 from, U32 to, float fraction)
{
	const float scaled = (fraction * -2.0f + 3.0f) * fraction * fraction * 255.0f;
	const U16 weight = static_cast<U16>(_mm_cvt_ss2si(_mm_set_ss(scaled)));
	const U16 inverse = static_cast<U16>(0xFF - weight);

	U32 result = 0;
	for (int shift = 0; shift <= 16; shift += 8)
	{
		const U32 a = (from >> shift) & 0xFF;
		const U32 b = (to >> shift) & 0xFF;
		U32 channel = (static_cast<U16>(b * weight) >> 8) + (static_cast<U16>(a * inverse) >> 8);
		if (channel > 0xFF)
		{
			channel = 0xFF;
		}
		result |= channel << shift;
	}
	return result;
}

class FxRampColor : public ImpFxLeafRamp<IRampColor, U32>
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxRampColor)
	DACOM_INTERFACE_ENTRY2(IID_IRampColor, IRampColor)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IDAComponent)
	END_DACOM_MAP()

	// The factory's initialisation: smooth easing and the one key grey 0.8 at
	// 0.
	GENRESULT init(const DACOMDESC* descriptor)
	{
		clear();
		set_easing(FXEASE_SMOOTH);
		const float grey[3] = { 0.8f, 0.8f, 0.8f };
		add_key(0.0f, grey);
		return GR_OK;
	}

	GENRESULT DACOM_API copy_from(IRampColor* source) override
	{
		clear();
		set_easing(source->get_easing());

		const int count = source->get_key_count();
		for (int i = 0; i < count; i++)
		{
			float time;
			float rgb[3];
			source->get_key_time(i, &time);
			source->get_key_color(i, rgb);
			add_key(time, rgb);
		}
		return GR_OK;
	}

	int DACOM_API add_key(float time, const float* rgb) override
	{
		return add_value(time, PackColor(rgb));
	}

	GENRESULT DACOM_API get_key_color(int index, float* rgb) override
	{
		UnpackColor(keys[index].value, rgb);
		return GR_OK;
	}

	GENRESULT DACOM_API set_key_color(int index, const float* rgb) override
	{
		keys[index].value = PackColor(rgb);
		return GR_OK;
	}

	float* DACOM_API sample(float* rgb, float time) override
	{
		UnpackColor(sample_packed(time), rgb);
		return rgb;
	}

	U32 DACOM_API sample_packed(float time) override
	{
		// A curve without keys (shipped: a read of the missing first key) is
		// black.
		if (keys.empty())
		{
			return 0;
		}

		const Key* lower;
		float fraction;
		U32 color;
		if (!find(time, lower, fraction, color))
		{
			return color;
		}
		return ease(lower[0].value, lower[1].value, fraction);
	}

private:
	// The colour a fraction of the way between two keys. The directional
	// easings compare the packed colours as numbers. (An easing beyond the
	// known ones is linear; shipped: a call through the word behind the
	// table of easing functions.)
	U32 ease(U32 from, U32 to, float fraction) const
	{
		switch (easing)
		{
		case FXEASE_STEP:
			return from;

		case FXEASE_IN:
			return MixColors(from, to, fraction * fraction);

		case FXEASE_OUT:
			return MixColors(from, to, 1.0f - (1.0f - fraction) * (1.0f - fraction));

		case FXEASE_SMOOTH:
			return MixColorsSmooth(from, to, fraction);

		case FXEASE_IN_RISING:
			if (from < to)
			{
				return MixColors(from, to, fraction * fraction);
			}
			return MixColors(from, to, 1.0f - (1.0f - fraction) * (1.0f - fraction));

		case FXEASE_IN_FALLING:
			if (to < from)
			{
				return MixColors(from, to, fraction * fraction);
			}
			return MixColors(from, to, 1.0f - (1.0f - fraction) * (1.0f - fraction));
		}
		return MixColors(from, to, fraction);
	}
};

IRampColor* NewRampColor()
{
	return new DAComponent<FxRampColor>;
}

void RegisterFxRampColor()
{
	FxRegisterClass<FxRampColor>("FxRampColor");
}
