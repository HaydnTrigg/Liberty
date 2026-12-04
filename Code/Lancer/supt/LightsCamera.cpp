#include <math.h>
#include <stdlib.h>

#include <list>

#include <Alchemy/IAlchemy.h>
#include <Common/Csys.h>
#include <Common/HardpointSummary.h>
#include <Common/Rect.h>
#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IHardpoint.h>
#include <RP9/RenderPipeline.h>
#include <Shading/ITextureLibrary.h>

#include "Config.h"
#include "cmn/CliArch.h"
#include "cmn/EngineLight.h"
#include "cmn/MiscUtil.h"
#include "cmn/OpenGL.h"
#include "cmn/QuadCache.h"
#include "cmn/RGBA.h"
#include "cmn/RenderMgr.h"
#include "cmn/VisEffectArch.h"
#include "space/SpaceMath.h"
#include "supt/BaseCamera.h"
#include "supt/HardpointLights.h"
#include "supt/LightBulb.h"
#include "supt/LightsCamera.h"

/*
 * supt/LightsCamera.cpp
 *
 * The bases' lights and camera:
 *
 * - the room's camera (supt/BaseCamera.h), made for the screen or a pane and
 *   set from the room data's and the scripts' cameras;
 * - the lights of the scripts' light entities (SceneLight) and the choice of
 *   the four that light a room object best;
 * - the Alchemy effects of the scripts' particle entities (AlchemyEffect);
 * - the blinking light bulbs of light equipment (LightBulb) and the bulbs of
 *   the light equipment mounted on a model (HardpointLights).
 */

namespace
{
	// The radius LightsCamera_LightInstance looks for lights in.
	const float LIGHT_REACH = 10000.0f;

	// The most lights SelectLights can return.
	const int MAX_FOUND_LIGHTS = 64;

	// The lights that light one instance.
	const int LIGHTS_PER_INSTANCE = 4;

	// The most bulbs HardpointLights draws.
	const int MAX_HARDPOINT_BULBS = 32;

	// The bulb and shine textures of fx\efx.txm.
	ITL_TEXTURE_ID bulbTexture = 0;
	ITL_TEXTURE_ID shineTexture = 0;

	// How strongly a light reaches a point; false if it has no range.
	// Directional lights 3; point lights 2 less the distance's share of the
	// range (squared); spot lights the cosine off their axis instead of 2
	// outside the cone. The radius is not used.
	bool LightStrength(const D3DLIGHT8& light, const Vector& position, const Vector& direction, const Vector& point,
		float radius, float* strength)
	{
		if (light.Type == D3DLIGHT_DIRECTIONAL)
		{
			*strength = 3.0f;
			return true;
		}

		const double range_sq = light.Range * light.Range;
		if (static_cast<float>(range_sq) == 0.0f)
		{
			*strength = 0.0f;
			return false;
		}

		const Vector d = point - position;
		const float dist_sq = d.magnitude_squared();
		float scale = 2.0f;
		if (light.Type != D3DLIGHT_POINT && dist_sq >= 0.00001)
		{
			const float cosine = dot_product(direction, d) / sqrt(dist_sq);
			if (cos(light.Phi * 0.5f) >= cosine)
			{
				scale = cosine;
			}
		}
		*strength = static_cast<float>(scale - dist_sq / range_sq);
		return true;
	}

	// The lights of the group that reach the point, the strongest first, at
	// most 'max'. On entry *found_count is the size of the arrays; when more
	// lights reach the point, the weakest are dropped.
	void SelectLights(SceneLight** lights, int count, const Vector& point, float radius, unsigned char group, int max,
		EngineLight** found, float* strengths, int* found_count)
	{
		const int size = *found_count;
		for (int i = 0; i < size; i++)
		{
			found[i] = nullptr;
			strengths[i] = 0.0f;
		}
		*found_count = 0;

		for (int i = 0; i < count; i++)
		{
			SceneLight* light = lights[i];
			if (light == nullptr || light->light == nullptr || light->group != group)
			{
				continue;
			}

			float strength;
			EngineLight* engine_light = light->light;
			if (!LightStrength(engine_light->light, engine_light->transform.get_position(),
				engine_light->get_direction(nullptr, nullptr), point, radius, &strength))
			{
				continue;
			}

			int j = 0;
			while (j < *found_count && strength < strengths[j])
			{
				j++;
			}
			if (j == size)
			{
				continue;
			}
			if (*found_count < size)
			{
				(*found_count)++;
			}
			for (int k = *found_count - 1; k > j; k--)
			{
				found[k] = found[k - 1];
				strengths[k] = strengths[k - 1];
			}
			found[j] = engine_light;
			strengths[j] = strength;
		}

		if (*found_count > max)
		{
			*found_count = max;
		}
	}

	// A quad of camera-facing corners around 'center' (inside glBegin(GL_QUADS)).
	void DrawBillboard(const Vector& center, const Vector& right, const Vector& up)
	{
		Vector v;
		glTexCoord2f(0.0f, 0.0f);
		v = center - right + up;
		glVertex3fv(v);
		glTexCoord2f(1.0f, 0.0f);
		v = center + right + up;
		glVertex3fv(v);
		glTexCoord2f(1.0f, 1.0f);
		v = center + right - up;
		glVertex3fv(v);
		glTexCoord2f(0.0f, 1.0f);
		v = center - right - up;
		glVertex3fv(v);
	}
}

// ---- The room's camera ------------------------------------------------------

BaseCamera* BaseCamera_Create(const Csys& frame, Rect rect, float fov, float znear, float zfar)
{
	const ViewRect pane = Rect_to_ViewRect(rect);
	BaseCamera* camera = new BaseCamera(&pane);
	camera->set_fovx(fov);
	camera->set_aspect(rect.width(), rect.height());
	camera->znear = znear;
	camera->update_fov();
	camera->zfar = zfar;
	camera->set_position(frame.pos);
	camera->set_orientation(frame.orient);
	return camera;
}

BaseCamera* BaseCamera_CreateDefault()
{
	Csys frame;
	frame.set_identity();
	return BaseCamera_Create(frame, Rect(0, 0, screenWidth, screenHeight), 35.0f, 0.25f, 1000000.0f);
}

void BaseCamera_Destroy(BaseCamera* camera)
{
	delete camera;
}

void BaseCamera_SetPosition(BaseCamera* camera, const Vector& position)
{
	camera->set_position(position);
}

void BaseCamera_SetOrientation(BaseCamera* camera, const Matrix& orientation)
{
	camera->set_orientation(orientation);
}

void BaseCamera_SetTransform(BaseCamera* camera, const Transform& transform)
{
	camera->set_transform(transform);
}

void BaseCamera_SetFov(BaseCamera* camera, float fov)
{
	const ViewRect* pane = camera->get_pane();
	camera->set_fov(fov, pane->x1 - pane->x0 + 1, pane->y1 - pane->y0 + 1);
}

void BaseCamera_SetZNear(BaseCamera* camera, float znear)
{
	camera->set_znear(znear);
}

void BaseCamera_SetZFar(BaseCamera* camera, float zfar)
{
	camera->set_zfar(zfar);
}

// ---- The scene's lights -----------------------------------------------------

void LightsCamera_SetAmbient(float r, float g, float b)
{
	RGB rgb;
	if (!GetConfigOption(CONFIG_LIGHTING))
	{
		rgb.r = 0xFF;
		rgb.g = 0xFF;
		rgb.b = 0xFF;
	}
	else
	{
		rgb.r = ColorByte(r);
		rgb.g = ColorByte(g);
		rgb.b = ColorByte(b);
	}
	EngineLight::set_ambient(rgb);
}

SceneLight* CreateSceneLight(const Csys& frame, const D3DLIGHT8& values, const Vector& direction, unsigned char group)
{
	SceneLight* light = new SceneLight;
	light->light = new EngineLight(EngineLight::INVALID);

	D3DLIGHT8 d3d = values;
	if (d3d.Type == D3DLIGHT_POINT)
	{
		d3d.Theta = PI;
		d3d.Phi = PI;
	}
	light->light->set_light(d3d);
	light->light->set_position(frame.pos);
	light->light->set_orientation(LookMatrixYup(frame.orient * direction));
	light->light->enable();
	light->group = group;
	return light;
}

void DestroySceneLight(SceneLight*& light)
{
	if (light)
	{
		delete light->light;
		delete light;
		light = nullptr;
	}
}

void LightsCamera_LightInstance(SceneLight** lights, int count, INSTANCE_INDEX instance, unsigned char group,
	ICamera* camera)
{
	EngineLight* found[MAX_FOUND_LIGHTS];
	float strengths[MAX_FOUND_LIGHTS];
	int found_count = MAX_FOUND_LIGHTS;
	const Vector& position = DALib::Engine->get_position(instance);
	SelectLights(lights, count, position, LIGHT_REACH, group, LIGHTS_PER_INSTANCE, found, strengths, &found_count);
	EngineLight::update_all(found, found_count, camera, nullptr);
}

void LightsCamera_LightsOff()
{
	EngineLight::disable_all();
}

// ---- Alchemy effects --------------------------------------------------------

bool AlchemyEffect::start(VisEffectArch* effect_arch)
{
	if (!DALib::Alchemy)
	{
		return false;
	}

	arch = effect_arch;
	arch->AddRef();

	COMPTR<IFxNode> node;
	DACOMDESC desc("FxNode");
	if (DALib::Dacom->CreateInstance(&desc, node) == GR_OK &&
		DALib::FxEffectLibrary->create_effect(node.ptr, arch->effect_crc, &effect) == GR_OK)
	{
		IFxNode* object;
		DALib::Alchemy->get_root(&object);
		DALib::Alchemy->add_node(object, node.ptr);
		object->Release();
		return true;
	}

	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: ParticleEffect could not create Alchemy effect (%s)\n",
		__FILE__, __LINE__, static_cast<const char*>(arch->nickname));
	arch->Release();
	arch = nullptr;
	return false;
}

void AlchemyEffect::stop()
{
	if (effect)
	{
		effect->remove_nodes(7);
		effect->Release();
		effect = nullptr;
		arch->Release();
		arch = nullptr;
	}
}

void AlchemyEffect::draw(ICamera* camera)
{
	if (effect && GetConfigOption(CONFIG_EFFECTS) && GetConfigOption(CONFIG_PARTICLES))
	{
		const Transform* transform;
		effect->get_transform(0, &transform);
		FxSphere bounds;
		if (effect->get_bounds(&bounds) >= GR_OK && IsVisible(camera, bounds.center, bounds.radius))
		{
			effect->draw(camera);
		}
	}
}

// ---- Light bulbs ------------------------------------------------------------

void LightsCamera_LoadBulbTextures()
{
	const int library = LoadTextureLibrary("fx\\efx.txm");
	CRCString name;
	name.pString = "bulb";
	name.CRC = DACOM_CRC::GetCRC32("bulb");
	DALib::TextureLib->get_texture_id2(&name, &bulbTexture);
	name.pString = "shine";
	name.CRC = DACOM_CRC::GetCRC32("shine");
	DALib::TextureLib->get_texture_id2(&name, &shineTexture);
	DALib::TextureLib->free_library(library);
}

void LightsCamera_ReleaseBulbTextures()
{
	if (bulbTexture)
	{
		DALib::TextureLib->release_texture_id(bulbTexture);
		bulbTexture = 0;
	}
	if (shineTexture)
	{
		DALib::TextureLib->release_texture_id(shineTexture);
		shineTexture = 0;
	}
}

LightBulb::LightBulb(const Vector& color, const Vector& min_color, float delay, float phase, float on_time,
	float bulb_size, float glow_size)
	: color(color), min_color(min_color), rate(0.0f), phase(phase), bulb_size(bulb_size), glow_size(glow_size),
	on_fraction(1.0f), cone_min(0.0f), cone_max(0.0f)
{
	if (delay > 0.0f)
	{
		rate = 1.0f / delay;
		on_fraction = rate * (on_time < delay ? on_time : delay);
	}
}

LightBulb::LightBulb(const Archetype::CliEQLight* arch)
	: color(arch->color), min_color(arch->minColor), rate(0.0f), bulb_size(arch->bulbSize),
	glow_size(arch->glowSize), on_fraction(1.0f), cone_min(arch->flareConeMin), cone_max(arch->flareConeMax)
{
	const float delay = RandRange(0.9f, 1.1f) * arch->avgDelay;
	if (delay > 0.0f)
	{
		rate = 1.0f / delay;
		on_fraction = rate * (arch->blinkDuration > delay ? delay : arch->blinkDuration);
	}
	phase = static_cast<float>(frand());
}

void LightBulb::set_frame(const Csys& frame)
{
	transform = frame.get_transform();
}

void LightBulb::update(float dt)
{
	bulb_color = color;
	glow_color = color;
	if (rate == 0.0)
	{
		return;
	}

	phase += dt * rate;
	if (phase >= 1.0)
	{
		phase = static_cast<float>(phase - floor(phase));
	}

	float t = phase;
	if (t > on_fraction)
	{
		t = 0.0f;
	}
	else
	{
		t *= 2.0f / on_fraction;
		if (t > 1.0f)
		{
			t = 2.0f - t;
		}
	}
	glow_color = color * t;
	bulb_color = min_color + (color - min_color) * t;
}

float LightBulb::get_flare_alpha(ICamera* camera) const
{
	if (cone_min <= cone_max)
	{
		return 1.0f;
	}

	Vector dir = transform.translation - camera->get_position();
	dir.fast_normalize();
	const float cosine = dot_product(dir, transform.get_k());
	if (cosine < cone_max)
	{
		return 0.0f;
	}
	if (cosine < cone_min)
	{
		return (cosine - cone_max) / (cone_min - cone_max);
	}
	return 1.0f;
}

void LightBulb::draw_shine(ICamera* camera)
{
	if (glow_color.x == 0.0 && glow_color.y == 0.0 && glow_color.z == 0.0)
	{
		return;
	}

	const Vector glow = glow_color * get_flare_alpha(camera);
	glColor3f(glow.x, glow.y, glow.z);
	const Matrix& orientation = camera->get_orientation();
	DrawBillboard(transform.translation, orientation.get_i() * glow_size, orientation.get_j() * glow_size);
}

void LightBulb::draw_bulb(ICamera* camera)
{
	if (bulb_color.x == 0.0 && bulb_color.y == 0.0 && bulb_color.z == 0.0)
	{
		return;
	}

	glColor3f(bulb_color.x, bulb_color.y, bulb_color.z);
	const Matrix& orientation = camera->get_orientation();
	DrawBillboard(transform.translation, orientation.get_i() * bulb_size, orientation.get_j() * bulb_size);
}

void DrawLightBulbs(LightBulb** bulbs, int count, ICamera* camera)
{
	if (!GetConfigOption(CONFIG_EFFECTS) || !GetConfigOption(CONFIG_FLASHLIGHTS) || !count)
	{
		return;
	}

	glViewportCamera(camera, __FILE__, __LINE__);
	glCamera(camera);
	glDisable(GL_CULL_FACE);
	glEnable(GL_BLEND);
	glBlendFunc(GL_ONE, GL_ONE);
	glDepthMask(0);
	glEnable(GL_DEPTH_TEST);
	glDepthFunc(D3DCMP_LESSEQUAL);
	glDisable(GL_FOG);

	ITL_TEXTUREFRAME_IRP shine;
	DALib::TextureLib->get_texture_frame(shineTexture, 0, &shine);
	glBindTexture(reinterpret_cast<IRP_TEXTUREHANDLE>(shine.rp_texture_id));
	glBegin(GL_QUADS);
	for (int i = 0; i < count; i++)
	{
		bulbs[i]->draw_shine(camera);
	}
	glEnd();

	ITL_TEXTUREFRAME_IRP bulb;
	DALib::TextureLib->get_texture_frame(bulbTexture, 0, &bulb);
	glBindTexture(reinterpret_cast<IRP_TEXTUREHANDLE>(bulb.rp_texture_id));
	glBegin(GL_QUADS);
	for (int i = 0; i < count; i++)
	{
		bulbs[i]->draw_bulb(camera);
	}
	glEnd();

	glDepthFunc(D3DCMP_LESS);
	glEnable(GL_DEPTH_TEST);
	glDepthMask(1);
	glEnable(GL_CULL_FACE);
	glEnable(GL_BLEND);
	glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
}

// ---- The bulbs of a model's light equipment ---------------------------------

// A light equipment's bulb at a hardpoint of the model.
struct HardpointLight
{
	HardpointLight(const Archetype::CliEQLight* arch, int hardpoint) : light(arch), hardpoint(hardpoint)
	{
		Csys frame;
		frame.set_identity();
		light.set_frame(frame);
	}

	LightBulb light;
	int hardpoint;						// the index in the model's HardpointSummary
};

HardpointLights::~HardpointLights()
{
	clear();
}

void HardpointLights::clear()
{
	for (HardpointLight* light : lights)
	{
		delete light;
	}
	lights.clear();
}

void HardpointLights::add(Archetype::CliEQLight* light, int hardpoint)
{
	lights.push_back(new HardpointLight(light, hardpoint));
}

void HardpointLights::update(const HardpointSummary* hardpoints, float dt)
{
	for (HardpointLight* light : lights)
	{
		const Csys instance = DALib_Engine_get_csys(hardpoints->get_instance(light->hardpoint));
		const HardpointInfo& info = hardpoints->get_info(light->hardpoint);
		Csys local;
		local.pos = info.point;
		local.orient = info.orientation;
		light->light.set_frame(instance.trans_from_frame(local));
		light->light.update(dt);
	}
}

void HardpointLights::draw(ICamera* camera)
{
	LightBulb* bulbs[MAX_HARDPOINT_BULBS];
	int count = 0;
	for (HardpointLight* light : lights)
	{
		if (count >= MAX_HARDPOINT_BULBS)
		{
			break;
		}
		bulbs[count++] = &light->light;
	}
	if (count > 0)
	{
		DrawLightBulbs(bulbs, count, camera);
	}
}
