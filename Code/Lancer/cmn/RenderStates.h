#pragma once

#ifndef LANCER_CMN_RENDERSTATES_H
#define LANCER_CMN_RENDERSTATES_H

#include <RP9/RenderPipeline.h>

/*
 * cmn/RenderStates.h
 *
 * Render state lists for the game's own drawing (the 2D overlays, the quad
 * cache, the OpenGL-like layer, the effects): lists of { state, value } pairs
 * ended by state 0, set one after another on the render pipeline, and a
 * render state that is put back when it goes out of scope.
 *
 * The pipeline is DALib::Pipeline, an IRenderPipeline (<RP9/RenderPipeline.h>,
 * the IRenderPipeline8B revision); the functions here take the 8B interface,
 * so either pointer can be passed. The pipeline's other components that DALib
 * publishes have their own headers: <RP9/VertexBufferManager.h>,
 * <RP9/RPIndexBuffer.h>, <RP9/RPDraw.h>.
 */

struct RenderStateValue
{
	U32 state;
	U32 value;
};

// Lit, no specular, no blending.
inline constexpr RenderStateValue lit_opaque_states[] =
{
	{ D3DRS_LIGHTING, TRUE },
	{ D3DRS_SPECULARENABLE, FALSE },
	{ D3DRS_ALPHABLENDENABLE, FALSE },
	{ 0, 0 }
};

// Lit, no specular, alpha blended.
inline constexpr RenderStateValue lit_translucent_states[] =
{
	{ D3DRS_LIGHTING, TRUE },
	{ D3DRS_SPECULARENABLE, FALSE },
	{ D3DRS_ALPHABLENDENABLE, TRUE },
	{ D3DRS_SRCBLEND, D3DBLEND_SRCALPHA },
	{ D3DRS_DESTBLEND, D3DBLEND_INVSRCALPHA },
	{ 0, 0 }
};

// Unlit, no specular, no blending.
inline constexpr RenderStateValue unlit_opaque_states[] =
{
	{ D3DRS_LIGHTING, FALSE },
	{ D3DRS_SPECULARENABLE, FALSE },
	{ D3DRS_ALPHABLENDENABLE, FALSE },
	{ 0, 0 }
};

// Unlit, no specular, alpha blended.
inline constexpr RenderStateValue unlit_translucent_states[] =
{
	{ D3DRS_LIGHTING, FALSE },
	{ D3DRS_SPECULARENABLE, FALSE },
	{ D3DRS_ALPHABLENDENABLE, TRUE },
	{ D3DRS_SRCBLEND, D3DBLEND_SRCALPHA },
	{ D3DRS_DESTBLEND, D3DBLEND_INVSRCALPHA },
	{ 0, 0 }
};

// The diffuse colour comes from the vertices.
inline constexpr RenderStateValue vertex_color_states[] =
{
	{ D3DRS_COLORVERTEX, TRUE },
	{ D3DRS_DIFFUSEMATERIALSOURCE, D3DMCS_COLOR1 },
	{ 0, 0 }
};

inline constexpr RenderStateValue no_vertex_color_states[] =
{
	{ D3DRS_COLORVERTEX, FALSE },
	{ 0, 0 }
};

// The interface's flat parts (scroll bars, tables) in their own plane: no
// depth test or write, no culling, unlit, alpha blended.
inline constexpr RenderStateValue flat_blend_states[] =
{
	{ D3DRS_ZENABLE, FALSE },
	{ D3DRS_ZWRITEENABLE, FALSE },
	{ D3DRS_CULLMODE, D3DCULL_NONE },
	{ D3DRS_LIGHTING, FALSE },
	{ D3DRS_SRCBLEND, D3DBLEND_SRCALPHA },
	{ D3DRS_DESTBLEND, D3DBLEND_INVSRCALPHA },
	{ D3DRS_ALPHABLENDENABLE, TRUE },
	{ 0, 0 }
};

// Texture stage: texture x diffuse.
inline constexpr RenderStateValue modulate_stage_states[] =
{
	{ D3DTSS_COLOROP, D3DTOP_MODULATE },
	{ D3DTSS_COLORARG1, D3DTA_TEXTURE },
	{ D3DTSS_COLORARG2, D3DTA_DIFFUSE },
	{ D3DTSS_ALPHAOP, D3DTOP_MODULATE },
	{ D3DTSS_ALPHAARG1, D3DTA_TEXTURE },
	{ D3DTSS_ALPHAARG2, D3DTA_DIFFUSE },
	{ 0, 0 }
};

// Texture stage: texture x the stage before, doubled (alpha: texture x the
// stage before) - a detail texture.
inline constexpr RenderStateValue modulate2x_stage_states[] =
{
	{ D3DTSS_COLOROP, D3DTOP_MODULATE2X },
	{ D3DTSS_COLORARG1, D3DTA_TEXTURE },
	{ D3DTSS_COLORARG2, D3DTA_CURRENT },
	{ D3DTSS_ALPHAOP, D3DTOP_MODULATE },
	{ D3DTSS_ALPHAARG1, D3DTA_TEXTURE },
	{ D3DTSS_ALPHAARG2, D3DTA_CURRENT },
	{ 0, 0 }
};

// Texture stage: off.
inline constexpr RenderStateValue disabled_stage_states[] =
{
	{ D3DTSS_COLOROP, D3DTOP_DISABLE },
	{ D3DTSS_COLORARG1, D3DTA_TEXTURE },
	{ D3DTSS_COLORARG2, D3DTA_CURRENT },
	{ D3DTSS_ALPHAOP, D3DTOP_DISABLE },
	{ D3DTSS_ALPHAARG1, D3DTA_TEXTURE },
	{ D3DTSS_ALPHAARG2, D3DTA_CURRENT },
	{ 0, 0 }
};

inline void set_render_states(IRenderPipeline8B* rp, const RenderStateValue* states)
{
	for (; states->state; states++)
		rp->set_render_state(static_cast<D3DRENDERSTATETYPE>(states->state), states->value);
}

inline void set_texture_stage_states(IRenderPipeline8B* rp, U32 stage, const RenderStateValue* states)
{
	for (; states->state; states++)
		rp->set_texture_stage_state(stage, static_cast<D3DTEXTURESTAGESTATETYPE>(states->state), states->value);
}

// Sets a render state; the previous value is put back when it goes out of
// scope.
struct ScopedRenderState
{
	ScopedRenderState(IRenderPipeline8B* rp, D3DRENDERSTATETYPE state, U32 value) : rp(rp), state(state)
	{
		rp->get_render_state(state, &old_value);
		rp->set_render_state(state, value);
	}

	~ScopedRenderState()
	{
		rp->set_render_state(state, old_value);
	}

	ScopedRenderState(const ScopedRenderState&) = delete;
	ScopedRenderState& operator=(const ScopedRenderState&) = delete;

	IRenderPipeline8B* rp;
	D3DRENDERSTATETYPE state;
	U32 old_value;
};

#endif // LANCER_CMN_RENDERSTATES_H
