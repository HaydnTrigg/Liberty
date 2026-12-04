#include <Common/CacheString.h>
#include <Common/Common.h>
#include <Common/Universe.h>
#include <Core/TempStr.h>
#include <RendComp/ICamera.h>
#include <x86math/Transform.h>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/EffectArch.h"
#include "space/Effect.h"
#include "space/SpaceDust.h"

/*
 * space/SpaceDust.cpp
 *
 * The dust in front of the camera (StarSys: SpaceDust_SetSystem when a
 * system is entered, SpaceDust_Update each frame, SpaceDust_Shutdown when it
 * is left): particle effects placed at the camera - the system's own dust,
 * its strength between its two counts by the space_dust_detail option, and
 * the dust of the zone the camera is in (a zone with the dust property),
 * faded out over the zone left when the zone changes.
 */

// The zone property of the zones that have dust of their own.
static constexpr unsigned long ZONE_PROPERTY_DUST = 0x200000;

static float detail = 1.0f;				// space_dust_detail
static int distance = -60;				// the dust's place in front of the camera

static CacheString systemDust;			// the system's dust (an effect's nickname)
static CacheString zoneDust;			// the zone's
static int systemCountHigh = 0;			// the system's dust at the most detail
static int systemCountLow = 0;			// at the least
static int zoneCount = 0;
static int fadingCount = 0;				// the zone's left
static Effect* systemEffect = nullptr;
static Effect* zoneEffect = nullptr;
static Effect* fadingEffect = nullptr;	// the dust of the zone left

// A dust effect of that name.
static void CreateDust(Effect*& effect, const CacheString& name)
{
	effect = new ParticleEffect(0);
	EffectArch* arch = EffectArch_Find(CreateID(name.value));
	if (arch)
	{
		effect->start_effect(arch);
	}
	else
	{
		GENERAL_ERROR(TEMPSTR("no archetype found for effect named \"%s\" in space dust", name.value));
	}
}

static void ReleaseDust(Effect*& effect)
{
	if (effect)
	{
		effect->stop();
		effect->release();
		effect = nullptr;
	}
}

// The dust shown at the camera at a strength.
static void ShowDust(Effect* effect, const Transform& world, float count)
{
	effect->transform = world;
	effect->set_strength(count);
	effect->show();
}

static void ReleaseZoneDust()
{
	ReleaseDust(fadingEffect);
	ReleaseDust(zoneEffect);
	zoneDust.clear();
	zoneCount = 0;
	fadingCount = 0;
}

void SpaceDust_SetSystem(const CacheString& dust)
{
	systemDust = dust;
	systemCountHigh = 80;
	systemCountLow = 30;
	zoneDust.clear();
	zoneCount = 0;
	fadingCount = 0;
}

void SpaceDust_Shutdown()
{
	ReleaseZoneDust();
	ReleaseDust(systemEffect);
	systemDust.clear();
	systemCountHigh = 0;
}

void SpaceDust_Update(const Universe::ISystem* system, ICamera* camera)
{
	if (!GetConfigOption(25))
	{
		ReleaseZoneDust();
		ReleaseDust(systemEffect);
		return;
	}

	// The camera's frame moved out along its z axis.
	Transform local;
	local.translation = Vector(0.0f, 0.0f, static_cast<float>(distance));
	const Transform world = Transform(camera->get_orientation(), camera->get_position()).multiply(local);

	if (detail > 0.75f)
	{
		CacheString dust;
		int count = 0;
		float strength = 1.0f;
		if (system)
		{
			const Universe::IZone* zone = system->find_zone_with_properties(world.translation, ZONE_PROPERTY_DUST);
			if (zone)
			{
				if (!zone->get_spacedust(dust, count))
				{
					GENERAL_WARNING("zone flagged as PROP_DUST_ZONE but has no dust");
				}
				if (count == 0)
				{
					count = 50;
				}
				strength = zone->get_immersion(world.translation);
			}
		}

		// Another zone's dust: the old one fades out.
		if (dust.value != zoneDust.value)
		{
			zoneDust = dust;
			if (fadingEffect)
			{
				fadingEffect->stop();
				fadingEffect->release();
			}
			fadingEffect = zoneEffect;
			fadingCount = zoneCount;
			zoneEffect = nullptr;
			if (*dust.value)
			{
				CreateDust(zoneEffect, dust);
			}
		}

		zoneCount = count;
		if (fadingEffect)
		{
			const float fading = fadingCount * 0.002f * (1.0f - strength);
			if (fading <= 1e-5)
			{
				ReleaseDust(fadingEffect);
			}
			else
			{
				ShowDust(fadingEffect, world, fading);
			}
		}

		if (zoneEffect)
		{
			ShowDust(zoneEffect, world, zoneCount * 0.002f * strength);
		}
	}
	else
	{
		ReleaseZoneDust();
	}

	if (systemEffect)
	{
		ShowDust(systemEffect, world, static_cast<float>(((1.0 - detail) * systemCountLow + systemCountHigh * detail) * 0.002));
	}
	else if (*systemDust.value)
	{
		CreateDust(systemEffect, systemDust);
	}
}

// The option space_dust_detail.
namespace
{
	struct SpaceDustPerf : public PerfOptions::CallbackClass
	{
		SpaceDustPerf() : CallbackClass("space_dust_detail")
		{
			ids_name = 1402;
		}

		void apply(float v) override
		{
			detail = v;
		}
	};

	PerfOptions::Registrar spaceDustOption(new SpaceDustPerf);
}
