#include <math.h>

#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RendComp/ICamera.h>
#include <RP9/RenderPipeline.h>
#include <Shading/ITextureLibrary.h>

#include "Config.h"
#include "cmn/CliArch.h"
#include "cmn/QuadCache.h"
#include "cmn/RGBA.h"
#include "cmn/ShapeDB.h"
#include "space/EffectTypes.h"
#include "space/FlashLight.h"
#include "space/SpaceMath.h"

/*
 * space/FlashLight.cpp
 *
 * The blinking lights of light equipment: a flare of the effect shape
 * "shine" drawn through the quad cache, blinking with a random period around
 * avg_delay, and for a headlight a real light source that follows the flare
 * (real light sources do not blink: the warning). space/Equip.cpp makes them.
 */

FlashLight::FlashLight(bool headlight) : Effect(EFT_FLASHLIGHT), headlight(headlight), light(nullptr)
{
}

FlashLight::~FlashLight()
{
	if (light)
	{
		light->disable();
		light->release();
		light = nullptr;
	}
}

// The light source of the equipment: its colour, range and cone; turned on
// (false: it could not be).
bool HeadLight::setup(const Archetype::CliEQLight* arch)
{
	RGB rgb;
	rgb.r = ColorByte(arch->color.x);
	rgb.g = ColorByte(arch->color.y);
	rgb.b = ColorByte(arch->color.z);
	set_color(rgb);
	set_falloff(arch->intensity);
	if (arch->lightsourceCone < 180.0f)
	{
		set_type(EngineLight::SPOT, true);
		set_cone(arch->lightsourceCone);
	}
	else
	{
		set_type(EngineLight::POINT, true);
	}
	return enable();
}

// The blinking: a period of 0.9 - 1.1 times avg_delay, lit for
// blink_duration of it, from a random phase.
bool FlashLight::init(const Archetype::CliEQLight* equipment)
{
	arch = equipment;
	rate = 0.0f;
	onFraction = 1.0f;

	const float delay = arch->avgDelay * RandRange(0.9f, 1.1f);
	if (delay > 0.0f)
	{
		rate = 1.0f / delay;
		onFraction = rate * (delay < arch->blinkDuration ? delay : arch->blinkDuration);
	}

	phase = static_cast<float>(frand());
	intensity = 1.0f;

	// Without the shape "shine" (find_shape reports it) the image stays empty.
	image = {};
	Shape* shape = effectShapes.find_shape("shine");
	if (shape)
	{
		ITL_TEXTUREFRAME_IRP frame;
		DALib::TextureLib->get_texture_frame(shape->texture, 0, &frame);
		image = ToQuadImage(frame);
	}

	if (arch->intensity > 0.0f)
	{
		if (rate != 0.0f)
		{
			GENERAL_WARNING("CliEquipLight: real light sources so no longer blink");
		}

		if (headlight)
		{
			light = new HeadLight(this);
			if (!light->setup(arch))
			{
				light->release();
				light = nullptr;
			}
		}
	}
	return true;
}

void HeadLight::update(float seconds)
{
	GameLight::update(seconds);
	Transform world;
	owner->get_world_transform(world);
	set_transform(world);
}

// Shown this frame (the flag cleared).
bool FlashLight::update_visibility(float seconds, ICamera* camera)
{
	const bool shown = thisFrame;
	thisFrame = false;
	return shown;
}

// Lit for the first onFraction of the period, the intensity rising to 1 and
// falling back to 0.
bool FlashLight::update(float seconds, ICamera* camera)
{
	if (rate != 0.0f)
	{
		phase += seconds * rate;
		if (phase >= 1.0f)
		{
			phase = phase - floorf(phase);
		}

		float t = phase;
		if (t > onFraction)
		{
			t = 0.0f;
		}
		else
		{
			t *= 2.0f / onFraction;
			if (t > 1.0f)
			{
				t = 2.0f - t;
			}
		}
		intensity = t;
	}
	return true;
}

// The flare, fading out between the two flare_cone angles off the light's
// axis.
bool FlashLight::draw_flare(ICamera* camera)
{
	Transform world;
	get_world_transform(world);
	QuadCache::GetBatch(image, 1, true);

	float alpha = 1.0f;
	if (arch->flareConeMin > arch->flareConeMax)
	{
		Vector dir = world.get_position() - camera->get_position();
		dir.fast_normalize();
		const float cosine = dot_product(dir, world.get_k());
		if (cosine < arch->flareConeMax)
		{
			alpha = 0.0f;
		}
		else if (cosine < arch->flareConeMin)
		{
			alpha = (cosine - arch->flareConeMax) / (arch->flareConeMin - arch->flareConeMax);
		}
	}

	Vector glow = arch->glowColor * intensity;
	Vector color = arch->minColor + (arch->color - arch->minColor) * intensity;
	glow *= alpha;
	QuadCache::AddFlare(camera, world.get_position(), &color.x, &glow.x, arch->bulbSize, arch->glowSize);
	return true;
}

// Config option flashlights: 0 nothing, 1 the flares.
bool FlashLight::draw(ICamera* camera)
{
	if (!GetConfigOption(CONFIG_FLASHLIGHTS))
	{
		return false;
	}
	if (intensity < 0.0f)
	{
		return false;
	}
	if (GetConfigOption(CONFIG_FLASHLIGHTS) == 1)
	{
		return draw_flare(camera);
	}
	return true;
}

float FlashLight::get_sphere(Vector& center)
{
	Transform world;
	get_world_transform(world);
	center = world.get_position();
	return arch->glowSize > arch->bulbSize ? arch->glowSize : arch->bulbSize;
}
