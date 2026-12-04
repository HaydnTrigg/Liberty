#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <FLMaterials/IFLAppearance.h>
#include <RendComp/IRenderer.h>
#include <RP9/RenderPipeline.h>
#include <Shading/IMaterial.h>
#include <x86math/Transform.h>

#include "Config.h"
#include "cmn/RGBA.h"
#include "cmn/Wireframe.h"

/*
 * cmn/Wireframe.cpp
 *
 * Instances drawn in one colour with the engine's appearance override
 * materials (kind 0 solid, kind 1 wire frame).
 */

// Passed down to the VMesh parts as their material render flag 0x80; the
// wire frame draws set it.
static const RenderFlags RF_WIREFRAME = 0x8000;

// A scale other than 1 is applied in the instance's own frame.
static const RenderFlags RF_LOCAL_SCALE = RF_TRANSLATE_FIRST | RF_TRANSFORM_LOCAL;

// The engine's appearance override material of a kind (false: none).
static bool GetAppearanceMaterial(int type, IMaterial** material)
{
	COMPTR<IFLAppearance> appearance;
	if (DALib::Engine->QueryInterface(IID_IFLAppearance, appearance) >= GR_OK)
	{
		return appearance->get_material(type, material) >= GR_OK;
	}
	return false;
}

static void SetColorOption(IMaterial* material, const RGBA* color)
{
	MATERIAL_OPTION_VALUE value;
	value.type = MOV_FLOAT4;
	value.v[0] = static_cast<float>(color->r * (1.0 / 255.0));
	value.v[1] = static_cast<float>(color->g * (1.0 / 255.0));
	value.v[2] = static_cast<float>(color->b * (1.0 / 255.0));
	value.v[3] = static_cast<float>(color->a * (1.0 / 255.0));
	material->set_material_option_value(0, &value);
}

// The depth states for a draw (tested without writes, or always passing with
// writes); the old ones are kept to be put back.
struct DepthStates
{
	explicit DepthStates(bool depth_test)
	{
		DALib::Pipeline->get_render_state(D3DRS_ZFUNC, &zfunc);
		DALib::Pipeline->get_render_state(D3DRS_ZWRITEENABLE, &zwrite);
		if (depth_test)
		{
			DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
			DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, FALSE);
		}
		else
		{
			DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_ALWAYS);
			DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, TRUE);
		}
	}

	~DepthStates()
	{
		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, zfunc);
		DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, zwrite);
	}

	U32 zfunc = 0;
	U32 zwrite = 0;
};

static int DrawScaled(ICamera* camera, INSTANCE_INDEX instance, float scale, int flags, IMaterial* material)
{
	if (scale != 1.0f)
	{
		Transform transform;
		transform.scale(scale);
		return DALib::Renderer->render_instance(camera, instance, 1.0f, flags | RF_LOCAL_SCALE, &transform, material);
	}
	return DALib::Renderer->render_instance(camera, instance, 1.0f, flags, nullptr, material);
}

int Wireframe_DrawSolid(ICamera* camera, INSTANCE_INDEX instance, bool children, const RGBA* color, bool depth_test, float scale,
	bool option10, int flags)
{
	if (instance == INVALID_INSTANCE_INDEX)
	{
		return 1;
	}

	IMaterial* material = nullptr;
	if (!GetAppearanceMaterial(0, &material))
	{
		return 1;
	}

	DepthStates states(depth_test);
	SetColorOption(material, color);

	MATERIAL_OPTION_VALUE option;
	option.type = MOV_U32;
	option.u = option10;
	material->set_material_option_value(10, &option);

	flags |= RF_DONT_CULL_FRUSTUM;
	if (!children)
	{
		flags |= RF_DONT_RENDER_CHILDREN;
	}
	return DrawScaled(camera, instance, scale, flags, material);
}

// The instance drawn with the appearance material of a kind in a colour
// (only with the wire frame option).
static void DrawAppearance(ICamera* camera, INSTANCE_INDEX instance, int type, int flags, const RGBA* color, bool depth_test,
	float scale)
{
	if (!GetConfigOption(11) || instance == INVALID_INSTANCE_INDEX)
	{
		return;
	}

	IMaterial* material = nullptr;
	if (!GetAppearanceMaterial(type, &material))
	{
		return;
	}

	DepthStates states(depth_test);
	SetColorOption(material, color);
	DrawScaled(camera, instance, scale, flags, material);
}

void Wireframe_Draw(ICamera* camera, INSTANCE_INDEX instance, bool children, const RGBA* color, bool depth_test, float scale,
	int flags)
{
	flags |= RF_WIREFRAME | RF_DONT_CULL_FACES;
	if (!children)
	{
		flags |= RF_DONT_RENDER_CHILDREN;
	}
	DrawAppearance(camera, instance, 1, flags, color, depth_test, scale);
}

void Wireframe_DrawHiddenLine(ICamera* camera, INSTANCE_INDEX instance, bool children, const RGBA* color, float scale, int flags)
{
	const RGBA black(0, 0, 0, 0);
	Wireframe_DrawSolid(camera, instance, children, &black, false, scale, false, flags);
	flags |= RF_WIREFRAME | RF_DONT_CULL_FRUSTUM;
	if (!children)
	{
		flags |= RF_DONT_RENDER_CHILDREN;
	}
	DrawAppearance(camera, instance, 1, flags, color, true, scale);
}
