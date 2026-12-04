#include <bit>
#include <cmath>
#include <xmmintrin.h>

#include "AlchemyInternal.h"
#include "ALIL/ImpFxUtil.h"

/*
 * ImpFxUtil.cpp
 *
 * The random numbers, the cone spread, the sine / cosine pair and the default
 * render state of the particle code (ImpFxUtil.h).
 */

// The generator's state and the count of numbers drawn (both start at 0).
static U32 randomState = 0;
static U32 randomSequence = 0;

float FxRandom()
{
	const U32 mixed = (((randomState & 0xFF) << 8) ^ (randomState & 0xFF00)) | ((randomState ^ randomSequence) & 0xFF);
	const U32 feedback = ((randomState >> 14) & 1) ^ (randomState & 1);

	randomState = feedback + mixed * 2;
	randomSequence++;
	return static_cast<float>(((randomState >> 8) & 0xFF) ^ (randomState & 0xFF)) * 0.0039215689f;
}

float FxCone(float a, float b, float c)
{
	const float h = std::sqrt(b * b + c * c);
	const float bound = a * 0.70710677f;	// a / sqrt(2)

	if (h < bound)
	{
		return std::sqrt(a * a - h * h);
	}
	return bound / h * bound;
}

/*
 * The angle is measured in quarter turns: each result is a polynomial of the
 * fraction of its quarter, sin(pi / 2 * x) ~ x * (c0 + x^2 * (c1 + x^2 * (c2 +
 * x^2 * c3))), with the sign of its quadrant. The cosine is the sine a quarter
 * turn on.
 */
static float QuarterTurnSine(float x, U32 sign)
{
	const float x2 = x * x;
	const float p = ((x2 * -0.0046817539f + 0.079692625f) * x2 + -0.64596409f) * x2 + 1.5707964f;
	return p * std::bit_cast<float>(std::bit_cast<U32>(x) | sign);
}

float* FxSinCos(float angle, float* out)
{
	const U32 angleSign = std::bit_cast<U32>(angle) & 0x80000000;
	const float quarters = std::fabs(angle) * 0.63661975f;	// 2 / pi

	const float cosQuarters = quarters + 1.0f;
	const int cosTurns = _mm_cvtt_ss2si(_mm_set_ss(cosQuarters));
	const int sinTurns = _mm_cvtt_ss2si(_mm_set_ss(quarters));

	// Bit 1 of the quarter count is the sign of the half turn.
	const U32 cosSign = (static_cast<U32>(cosTurns) << 30) & 0x80000000;
	const U32 sinSign = ((static_cast<U32>(sinTurns) << 30) & 0x80000000) ^ angleSign;

	// The odd quarters run backwards.
	float cosFraction = cosQuarters - static_cast<float>(cosTurns);
	if ((cosTurns & 1) != 0)
	{
		cosFraction = 1.0f - cosFraction;
	}
	float sinFraction = quarters - static_cast<float>(sinTurns);
	if ((sinTurns & 1) != 0)
	{
		sinFraction = 1.0f - sinFraction;
	}

	out[0] = QuarterTurnSine(cosFraction, cosSign);
	out[1] = QuarterTurnSine(sinFraction, sinSign);
	return out;
}

void FxSetDefaultRenderState()
{
	g_fxPipeline->set_render_state(D3DRS_LIGHTING, 0);
	g_fxPipeline->set_render_state(D3DRS_ZWRITEENABLE, 0);
	g_fxPipeline->set_render_state(D3DRS_ALPHABLENDENABLE, 1);
	g_fxPipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_NONE);

	g_fxPipeline->set_texture_stage_state(0, D3DTSS_COLOROP, D3DTOP_MODULATE);
	g_fxPipeline->set_texture_stage_state(0, D3DTSS_COLORARG1, D3DTA_TEXTURE);
	g_fxPipeline->set_texture_stage_state(0, D3DTSS_COLORARG2, D3DTA_DIFFUSE);
	g_fxPipeline->set_texture_stage_state(0, D3DTSS_ALPHAOP, D3DTOP_MODULATE);
	g_fxPipeline->set_texture_stage_state(0, D3DTSS_ALPHAARG1, D3DTA_TEXTURE);
	g_fxPipeline->set_texture_stage_state(0, D3DTSS_ALPHAARG2, D3DTA_DIFFUSE);
	g_fxPipeline->set_texture_stage_state(0, D3DTSS_TEXCOORDINDEX, 0);
	g_fxPipeline->set_texture_stage_state(0, D3DTSS_ADDRESSU, D3DTADDRESS_CLAMP);
	g_fxPipeline->set_texture_stage_state(0, D3DTSS_ADDRESSV, D3DTADDRESS_CLAMP);
	g_fxPipeline->set_texture_stage_state(1, D3DTSS_COLOROP, D3DTOP_DISABLE);
	g_fxPipeline->set_texture_stage_state(1, D3DTSS_ALPHAOP, D3DTOP_DISABLE);
	g_fxPipeline->set_texture_stage_texture(1, nullptr);
}
