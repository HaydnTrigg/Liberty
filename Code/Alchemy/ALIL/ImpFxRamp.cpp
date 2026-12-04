#include "ALIL/ImpFxRamp.h"
#include "ALIL/ImpFxCurves.h"

/*
 * ImpFxRamp.cpp
 *
 * The ramps of curves "FxRampSingleRamp", "FxAnimatedSingleRamp" and
 * "FxRampColorRamp" (ImpFxRamp.h), and the default ramps of the property sets
 * (ImpFxCurves.h).
 */

class FxRampSingleRamp : public ImpFxScalarCurveRamp<IRampSingleRamp, IRampSingle>
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxRampSingleRamp)
	DACOM_INTERFACE_ENTRY2(IID_IRampSingleRamp, IRampSingleRamp)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IDAComponent)
	END_DACOM_MAP()

	GENRESULT get_child_class_name(const char** name) override
	{
		*name = "FxRampSingle";
		return GR_OK;
	}
};

class FxAnimatedSingleRamp : public ImpFxScalarCurveRamp<IAnimatedSingleRamp, IAnimatedSingle>
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxAnimatedSingleRamp)
	DACOM_INTERFACE_ENTRY2(IID_IAnimatedSingleRamp, IAnimatedSingleRamp)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IDAComponent)
	END_DACOM_MAP()

	GENRESULT get_child_class_name(const char** name) override
	{
		*name = "FxAnimatedSingle";
		return GR_OK;
	}
};

/*
 * The ramp of colour curves: the colours of the two curves around the
 * parameter, blended.
 */
class FxRampColorRamp : public ImpFxCurveRamp<IRampColorRamp, IRampColor>
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxRampColorRamp)
	DACOM_INTERFACE_ENTRY2(IID_IRampColorRamp, IRampColorRamp)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IDAComponent)
	END_DACOM_MAP()

	// The directional easings compare the sums of the channels.
	float* DACOM_API sample(float* rgb, float parameter, float time) override
	{
		// A ramp without keys (shipped: a read of the missing first key) is
		// black.
		if (keys.empty())
		{
			rgb[0] = rgb[1] = rgb[2] = 0.0f;
			return rgb;
		}

		const Key* lower;
		if (!find(parameter, lower))
		{
			lower->curve->sample(rgb, time);
			return rgb;
		}

		Vector lowerColor;
		Vector upperColor;
		lower[1].curve->sample(&upperColor.x, time);
		lower[0].curve->sample(&lowerColor.x, time);

		float weight = (parameter - lower[0].time) / (lower[1].time - lower[0].time);
		weight = ease(weight, lowerColor.z + lowerColor.y + lowerColor.x, upperColor.z + upperColor.y + upperColor.x);

		const Vector color = upperColor * weight + lowerColor * (1.0f - weight);
		rgb[0] = color.x;
		rgb[1] = color.y;
		rgb[2] = color.z;
		return rgb;
	}

	// As sample, on the packed colours.
	U32 DACOM_API sample_packed(float parameter, float time) override
	{
		if (keys.empty())
		{
			return 0;
		}

		const Key* lower;
		if (!find(parameter, lower))
		{
			return lower->curve->sample_packed(time);
		}

		const U32 upperColor = lower[1].curve->sample_packed(time);
		const U32 lowerColor = lower[0].curve->sample_packed(time);
		const auto sum = [](U32 color)
		{
			return static_cast<float>(((color >> 16) & 0xFF) + ((color >> 8) & 0xFF) + (color & 0xFF));
		};

		float weight = (parameter - lower[0].time) / (lower[1].time - lower[0].time);
		weight = ease(weight, sum(lowerColor), sum(upperColor));
		return MixColors(lowerColor, upperColor, weight);
	}

	GENRESULT get_child_class_name(const char** name) override
	{
		*name = "FxRampColor";
		return GR_OK;
	}
};

//--------------------------------------------------------------------------//
// The default ramps
//--------------------------------------------------------------------------//

void CreateRampSingleRamp(float value, IRampSingleRamp** ramp)
{
	IRampSingleRamp* keys = new DAComponent<FxRampSingleRamp>;
	IRampSingle* curve = NewRampSingle();

	curve->set_easing(FXEASE_SMOOTH);
	curve->add_key(0.0f, &value);
	keys->add_key(0.0f, curve);
	curve->Release();
	*ramp = keys;
}

void CreateAnimatedSingleRamp(float value, IAnimatedSingleRamp** ramp)
{
	IAnimatedSingleRamp* keys = new DAComponent<FxAnimatedSingleRamp>;
	IAnimatedSingle* curve = NewAnimatedSingle();

	curve->set_default_value(value);
	keys->add_key(0.0f, curve);
	curve->Release();
	*ramp = keys;
}

void CreateRampColorRamp(const float* rgb, IRampColorRamp** ramp)
{
	IRampColorRamp* keys = new DAComponent<FxRampColorRamp>;
	IRampColor* curve = NewRampColor();

	curve->set_easing(FXEASE_SMOOTH);
	curve->add_key(0.0f, rgb);
	keys->add_key(0.0f, curve);
	curve->Release();
	*ramp = keys;
}

void CreateRampColorRamp(U32 color, IRampColorRamp** ramp)
{
	const float rgb[3] =
	{
		static_cast<float>((color >> 16) & 0xFF) / 255.0f,
		static_cast<float>((color >> 8) & 0xFF) / 255.0f,
		static_cast<float>(color & 0xFF) / 255.0f
	};
	CreateRampColorRamp(rgb, ramp);
}

//--------------------------------------------------------------------------//
// Class registration
//--------------------------------------------------------------------------//

void RegisterFxRampSingleRamp()
{
	FxRegisterClass<FxRampSingleRamp>("FxRampSingleRamp");
}

void RegisterFxRampColorRamp()
{
	FxRegisterClass<FxRampColorRamp>("FxRampColorRamp");
}

void RegisterFxAnimatedSingleRamp()
{
	FxRegisterClass<FxAnimatedSingleRamp>("FxAnimatedSingleRamp");
}
