#include "AlchemyInternal.h"
#include "ALIL/ImpFxCurves.h"

/*
 * ImpFxAnimatedTransform.cpp
 *
 * "FxAnimatedTransform": a transform over a parameter and time, made of nine
 * channels (IAnimatedTransform): translation x y z, rotation pitch yaw roll
 * (degrees), scale x y z, each a ramp of hermite curves.
 */

#define FX_CHANNELS			9
#define FX_ALL_CONSTANT		0x1FF	// every channel at its default
#define FX_TRANSLATION		0x007
#define FX_ROTATION			0x038
#define FX_SCALE			0x1C0

// The default value of each channel.
static const float defaultChannelValues[FX_CHANNELS] =
{
	0.0f, 0.0f, 0.0f,
	0.0f, 0.0f, 0.0f,
	1.0f, 1.0f, 1.0f
};

class FxAnimatedTransform : public IAnimatedTransform
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxAnimatedTransform)
	DACOM_INTERFACE_ENTRY2(IID_IAnimatedTransform, IAnimatedTransform)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IDAComponent)
	END_DACOM_MAP()

	FxAnimatedTransform()
	{
		for (int i = 0; i < FX_CHANNELS; i++)
		{
			CreateAnimatedSingleRamp(defaultChannelValues[i], channels[i]);
		}
		reset();
	}

	// The factory's initialisation: the constructor did it all.
	GENRESULT init(const DACOMDESC* descriptor)
	{
		return GR_OK;
	}

	// Every channel a constant curve of its default value.
	GENRESULT DACOM_API reset() override
	{
		for (int i = 0; i < FX_CHANNELS; i++)
		{
			channels[i]->clear();

			IAnimatedSingle* curve = NewAnimatedSingle();
			curve->set_default_value(defaultChannelValues[i]);
			channels[i]->add_key(0.0f, curve);
			curve->Release();
		}
		constantMask = FX_ALL_CONSTANT;
		return GR_OK;
	}

	GENRESULT DACOM_API copy_from(IAnimatedTransform* source) override
	{
		for (int i = 0; i < FX_CHANNELS; i++)
		{
			COMPTR<IAnimatedSingleRamp> channel;
			source->get_channel(i, channel);
			channels[i]->copy_from(channel);
		}

		int first;
		int second;
		int third;
		source->get_order(&first, &second, &third);
		set_order(first, second, third);
		source->get_constant_mask(&constantMask);
		return GR_OK;
	}

	GENRESULT DACOM_API get_channel(int index, IAnimatedSingleRamp** channel) override
	{
		*channel = channels[index];
		(*channel)->AddRef();
		return GR_OK;
	}

	/*
	 * A channel is constant when each of its keys holds a curve of no keys
	 * whose default is the channel's default, or of one key of that value.
	 */
	GENRESULT DACOM_API update_constant_mask() override
	{
		constantMask = 0;
		for (int i = 0; i < FX_CHANNELS; i++)
		{
			if (is_constant(i))
			{
				constantMask |= 1u << i;
			}
		}
		return GR_OK;
	}

	GENRESULT DACOM_API get_constant_mask(U32* mask) override
	{
		*mask = constantMask;
		return GR_OK;
	}

	bool DACOM_API is_identity() override
	{
		return constantMask == FX_ALL_CONSTANT;
	}

	// The order is kept as three nibbles; sample does not use it.
	GENRESULT DACOM_API set_order(int first, int second, int third) override
	{
		order = third | ((second | (first << 4)) << 4);
		return GR_OK;
	}

	GENRESULT DACOM_API get_order(int* first, int* second, int* third) override
	{
		*first = (order >> 8) & 0xF;
		*second = (order >> 4) & 0xF;
		*third = order & 0xF;
		return GR_OK;
	}

	/*
	 * The rotation (pitch, roll and yaw in degrees), then the scale applied
	 * in front of it, then the translation; the constant channel groups are
	 * left out.
	 */
	GENRESULT DACOM_API sample(float parameter, float time, Transform* out) override
	{
		out->set_identity();
		if (constantMask == FX_ALL_CONSTANT)
		{
			return GR_OK;
		}

		if ((constantMask & FX_ROTATION) != FX_ROTATION)
		{
			const float yaw = channels[4]->sample(parameter, time);
			const float roll = channels[5]->sample(parameter, time);
			const float pitch = channels[3]->sample(parameter, time);
			out->set_orientation(pitch, roll, yaw);
		}

		if ((constantMask & FX_SCALE) != FX_SCALE)
		{
			Transform scale;
			scale.set_i(Vector(channels[6]->sample(parameter, time), 0.0f, 0.0f));
			scale.set_j(Vector(0.0f, channels[7]->sample(parameter, time), 0.0f));
			scale.set_k(Vector(0.0f, 0.0f, channels[8]->sample(parameter, time)));
			*out = scale * (*out);
		}

		if ((constantMask & FX_TRANSLATION) != FX_TRANSLATION)
		{
			const float z = channels[2]->sample(parameter, time);
			const float y = channels[1]->sample(parameter, time);
			const float x = channels[0]->sample(parameter, time);
			out->set_position(x, y, z);
		}
		return GR_OK;
	}

private:
	bool is_constant(int index)
	{
		const int count = channels[index]->get_key_count();
		for (int k = 0; k < count; k++)
		{
			COMPTR<IAnimatedSingle> curve;
			channels[index]->get_key_curve(k, curve);

			float value;
			const int keys = curve->get_key_count();
			if (keys == 0)
			{
				curve->get_default_value(&value);
			}
			else if (keys == 1)
			{
				FxAnimatedKey key = { 0.0f, 0.0f, 0.0f };
				curve->get_key(0, &key);
				value = key.value;
			}
			else
			{
				return false;
			}

			if (value != defaultChannelValues[index])
			{
				return false;
			}
		}
		return true;
	}

	U32 order = 0x435;
	U32 constantMask = FX_ALL_CONSTANT;
	COMPTR<IAnimatedSingleRamp> channels[FX_CHANNELS];
};

IAnimatedTransform* NewAnimatedTransform()
{
	return new DAComponent<FxAnimatedTransform>;
}

void RegisterFxAnimatedTransform()
{
	FxRegisterClass<FxAnimatedTransform>("FxAnimatedTransform");
}
