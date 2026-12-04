#include <math.h>
#include <stdlib.h>
#include <windows.h>

#include <list>
#include <map>

#include <Common/Common.h>
#include <Common/Exclusion.h>
#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <Common/Universe.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <RendComp/ICamera.h>
#include <RendComp/IRenderer.h>
#include <RP9/Pixel.h>
#include <RP9/RenderPipeline.h>
#include <Shading/IMaterialBatcher.h>
#include <Shading/ITextureLibrary.h>
#include <x86math/3dMath.h>

#include "PerfOptions.h"
#include "cmn/EngineCamera.h"
#include "cmn/EngineLight.h"
#include "cmn/ObjectHandle.h"
#include "cmn/OpenGL.h"
#include "cmn/RGBA.h"
#include "cmn/ShapeDB.h"
#include "space/Effect.h"
#include "space/GameLit.h"
#include "space/Nebula.h"
#include "space/PlanetRing.h"
#include "space/Space.h"
#include "space/SpaceMath.h"
#include "space/SpaceTerrainRenderComp.h"
#include "space/StarSys.h"

/*
 * space/Nebula.cpp
 *
 * The nebulae of a system (StarSys makes one for each [Nebula] section) and
 * the option Nebula, their detail. A nebula reads its file: [Exterior] (the
 * puffs seen from outside: rings of them from pole to pole on the zone's
 * edge, plus a billboard of the fill shape along each axis), [Clouds] (the
 * clouds inside it, space/SpaceTerrainRenderComp.h's RingClouds), [Fog],
 * [TexturePanels] (its shapes), [Lightning] (the bolts),
 * [BackgroundLightning] (the fog's flashes), [DynamicLightning] (a light that
 * flashes with them), [NebulaLight] (its ambient colour, the sun's burn
 * through) and [Exclusion Zones] (the holes in it with their fog and zone
 * shells - a model each, shared by name).
 */

namespace
{
	// A puff of the exterior: its place relative to the zone's centre and the
	// way its quad's up points.
	struct NebulaPuff
	{
		Vector position;
		float radius;					// the bit radius by a random variation
		Shape* shape;					// a shape of [Exterior] by their weights
		Vector up;						// kept away from the camera's direction (turn_puffs)
	};

	// A model of a zone shell (an engine instance; the engine's user data of
	// the instance points at its colour, which the zone shell's material
	// reads).
	struct NebulaModel
	{
		NebulaModel()
		{
			color.x = color.y = color.z = unknown1C = 1.0f;
			alpha = 1.0f;
			scale = 1.0f;
			baseAlpha = 1.0f;
		}

		~NebulaModel()
		{
			handle.release();
		}

		ObjectHandle handle;
		Vector color;					// baseColor when drawn
		float unknown1C;
		float alpha;					// baseAlpha by the camera's immersion in the exclusion zone
		float scale;					// shell_scalar: of the zone's radius, in thousandths (at least 1)
		float baseAlpha;				// max_alpha (at most 1)
		Vector baseColor;				// exclusion_tint / 255 (at most 1)
	};

	// The exclusion zone the camera is in (its fog end, the far clip) and its
	// zone shell.
	struct ZoneShell
	{
		ZoneShell()
		{
			clear();
		}

		// Out of it.
		void clear()
		{
			zone = nullptr;
			fade = 0.0f;
			active = false;
			model = nullptr;
		}

		Exclusion::NebulaExclusionZone* zone;
		float fade;						// the camera's immersion in it (the shell drawn from 0.2, fully from 1)
		bool active;					// the zone has a shell model to draw
		NebulaModel* model;
	};

	// The option Nebula (0 - 1).
	float nebulaDetail = 1.0f;

	// The exterior's puffs at the lowest detail: the shares of their radius,
	// their number and their opacity.
	constexpr float LOW_DETAIL_RADIUS = 0.707f;
	constexpr float LOW_DETAIL_BITS = 0.35f;
	constexpr float LOW_DETAIL_ALPHA = 0.5f;

	// A colour's components clipped to 1.
	void ClipColor(Vector& color)
	{
		color.x = color.x < 1.0f ? color.x : 1.0f;
		color.y = color.y < 1.0f ? color.y : 1.0f;
		color.z = color.z < 1.0f ? color.z : 1.0f;
	}

	// The light turned off if it is on.
	void LightOff(GameLight* light)
	{
		if (light->on)
		{
			light->disable();
		}
	}

	// Both sides drawn, blended, without depth.
	void glBlendedNoDepth()
	{
		glDisable(GL_CULL_FACE);
		glDepthMask(0);
		glDisable(GL_DEPTH_TEST);
		glEnable(GL_BLEND);
	}

	// The states glBlendedNoDepth changed set back.
	void glRestoreDepth()
	{
		glEnable(GL_DEPTH_TEST);
		glDepthMask(1);
		glDisable(GL_BLEND);
		glEnable(GL_CULL_FACE);
	}
}

namespace Nebulae
{
	struct Nebula : public INebula
	{
		Nebula();
		~Nebula() override;

		void load(const char* file, const char* zone) override;
		void unload() override;
		void update(ICamera* camera, float dt) override;
		void draw_fog(ICamera* camera) override;
		void draw_exterior(ICamera* camera) override;
		void draw_interior(ICamera* camera) override;
		void draw_zone_shell(ICamera* camera) override;
		void draw_clouds(ICamera* camera) override;
		float get_immersion(const Vector& position) override;
		float get_fog_amount() override;

		float get_sun_burnthrough_intensity() override
		{
			return sunBurnthroughIntensity;
		}

		float get_sun_burnthrough_scaler() override
		{
			return sunBurnthroughScaler;
		}

		Vector get_color() override;
		Vector get_fog_color() override;
		float get_fog_start() override;
		float get_fog_end(const Vector& position) override;
		float get_fade_distance() override;
		float get_far_clip(float farClip) override;
		const RGB* get_ambient() override;
		const Universe::IZone* get_zone() override;
		float get_sphere(Vector& center) override;
		void set_detail(float detail) override;

		// The exterior's puffs made again for the detail.
		void make_puffs();

		// The fill shape's two billboards seen from the position.
		void draw_billboards(const Vector& position);

		// The exterior's puffs seen from inside.
		void draw_puffs(ICamera* camera);

		// The flashing light at the position.
		void update_lightning(const Vector& position);

		// Each puff's up turned square to the camera's direction where the two
		// lie close.
		void turn_puffs(const Vector& position);

		ShapeMap shapes;
		float dt;						// the frame's time (update)
		const Universe::IZone* zone;
		ZoneShell zoneShell;
		Exclusion::NebulaExclusionZoneMgr* exclusions;
		std::map<unsigned int, NebulaModel*> models;	// the zone shells' models by name
		bool cloudsChanged;				// the clouds' reach to be measured again
		float age;						// the time since it was made (0.1 at first)
		float sortTimer;				// the time since the puffs were sorted
		float turnTimer;				// the time since the puffs were turned to the camera
		Shape* exteriorShape;			// fill_shape
		Shape* puffShapes[8];			// [Exterior] shape
		float weights[8];				// shape_weights (normalised by make_puffs)
		int shapeCount;
		float bitRadius;				// bit_radius (the puffs' size)
		Vector exteriorColor;			// color
		float opacity;					// opacity
		float alpha;					// the opacity by the detail
		int planeSlices;				// plane_slices (the rings of puffs)
		int minBits;					// min_bits (on the outer rings)
		int maxBits;					// max_bits (on the middle ring)
		float radiusMin;				// 1 - bit_radius_random_variation
		float radiusMax;				// 1 + bit_radius_random_variation
		float equatorBias;				// 1 - equator_bias
		float moveBitPercent;			// move_bit_percent (a puff's way in from the edge)
		int edgeFade;					// the puffs fade towards the edge seen from the centre (always 1)
		int puffCount;
		NebulaPuff* puffs;
		EffectInstance effect;			// (nothing makes it; stopped by unload, set by draw_puffs)
		std::list<RingClouds*> clouds;	// the [Clouds] blocks (the detail is their intensity)
		NebulaLightning lightning;
		float lightningGap;				// the fog's next flash in up to this much
		float lightningDuration;		// 0: no flashes
		float lightningTimer;			// counts up; a flash while above 0
		Vector lightningTint;
		float lightningIntensity;
		bool lightningFlash;			// the fog flashes this frame
		GameLight* lightningLight;		// the light that flashes (null: none)
		float lightGap;
		float lightDuration;			// 0: the light does not flash
		float lightTimer;				// counts up; the light on while above 0
		Vector lightColor;
		float lightIntensity;			// ambient_intensity
		float lightFlashBonus;			// intensity_increase: added while the fog flashes
		float fogAmount;				// the camera's depth in it: 0 outside, 1 deeper than the fog's range
		float fogDistance;				// [Fog] distance
		float fogNear;					// [Fog] near
		Vector color;					// [Fog] color
		float fogStart;
		float fadeDistance;
		float cloudReach;				// the clouds' farthest reach
		bool fogDrawnFull;				// the fog over the screen was drawn at full
		float minFarClip;
		bool loaded;
		float sunBurnthroughIntensity;	// sun_burnthrough_intensity
		float sunBurnthroughScaler;		// sun_burnthrough_scaler
		bool hasAmbient;
		RGB ambient;					// [NebulaLight] ambient
	};
}

using Nebulae::Nebula;

Nebula::Nebula()
{
	shapeCount = 0;
	puffCount = 0;
	puffs = nullptr;
	zone = nullptr;
	loaded = false;
	hasAmbient = false;
	minBits = 4;
	maxBits = 8;
	equatorBias = 0.0f;
	radiusMin = 1.0f;
	radiusMax = 1.0f;
	moveBitPercent = 0.75f;
	edgeFade = 1;
	fogAmount = 0.0f;
	sunBurnthroughIntensity = 0.5f;
	sunBurnthroughScaler = 1.75f;
	minFarClip = 5000.0f;
	cloudReach = 0.0f;
	exteriorShape = nullptr;
	exclusions = nullptr;
	age = 0.1f;
	turnTimer = 0.2f;
	sortTimer = 10.0f;
	lightningGap = 10.0f;
	lightningTimer = -1.0f;
	lightningDuration = 0.5f;
	lightningTint.set(0.25f, 0.25f, 0.25f);
	lightningIntensity = 1.0f;
	lightningFlash = false;
	lightningLight = nullptr;
	lightTimer = -1.0f;
	lightGap = 3.0f;
	lightDuration = 0.5f;
	lightColor.set(1.0f, 1.0f, 1.0f);
	lightIntensity = 0.25f;
	dt = 0.0f;
	lightFlashBonus = 0.75f;
}

Nebula::~Nebula()
{
	unload();
}

void Nebula::load(const char* file, const char* zoneName)
{
	if (loaded)
	{
		unload();
	}
	cloudsChanged = true;
	const unsigned int system = StarSys_GetSystem();
	zone = Universe::get_zone(system, zoneName);
	if (!zone)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Nebula linked to missing Zone (%s)", __FILE__, __LINE__,
			zoneName);
		return;
	}
	zone->get_shape();

	alpha = 0.75f;
	opacity = 0.75f;
	shapeCount = 0;
	for (float& weight : weights)
	{
		weight = 1.0f;
	}
	fogDistance = 10000.0f;
	fogNear = 0.0f;
	zoneShell.clear();
	lightningTimer = -1.0f;
	planeSlices = 1;

	INI_Reader ini;
	char path[MAX_PATH];
	GetFileSysPath(path, file, DALib::Data);
	if (ini.open(path, false))
	{
		while (ini.read_header())
		{
			if (ini.is_header("Exterior"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("bit_radius"))
					{
						bitRadius = ini.get_value_float(0);
					}
					else if (ini.is_value("color"))
					{
						exteriorColor = ini.get_vector() / 255.0f;
					}
					else if (ini.is_value("shape"))
					{
						if (shapeCount < 8)
						{
							puffShapes[shapeCount] = shapes.find_shape(ini.get_value_string());
							shapeCount++;
						}
					}
					else if (ini.is_value("shape_weights"))
					{
						for (int i = 0; i < shapeCount; i++)
						{
							weights[i] = ini.get_value_float(i);
						}
					}
					else if (ini.is_value("fill_shape"))
					{
						exteriorShape = shapes.find_shape(ini.get_value_string());
					}
					else if (ini.is_value("plane_slices"))
					{
						planeSlices = static_cast<int>(ini.get_value_float(0));
					}
					else if (ini.is_value("min_bits"))
					{
						minBits = static_cast<int>(ini.get_value_float(0));
					}
					else if (ini.is_value("max_bits"))
					{
						maxBits = static_cast<int>(ini.get_value_float(0));
					}
					else if (ini.is_value("bit_radius_random_variation"))
					{
						float variation = ini.get_value_float(0);
						if (variation > 0.9999f)
						{
							variation = 0.9999f;
						}
						if (variation < 0.0f)
						{
							variation = 0.0f;
						}
						radiusMin = 1.0f - variation;
						radiusMax = variation + 1.0f;
					}
					else if (ini.is_value("equator_bias"))
					{
						equatorBias = 1.0f - ini.get_value_float(0);
					}
					else if (ini.is_value("move_bit_percent"))
					{
						moveBitPercent = ini.get_value_float(0);
					}
					else if (ini.is_value("opacity"))
					{
						alpha = opacity = ini.get_value_float(0);
					}
				}
			}
			else if (ini.is_header("Clouds"))
			{
				RingClouds* cloud = new RingClouds;
				cloud->apply_intensity(nebulaDetail);
				cloud->load(ini, shapes);
				cloud->owner = zone;
				clouds.push_back(cloud);
			}
			else if (ini.is_header("ObjectFog"))
			{
				// Not used by the client.
			}
			else if (ini.is_header("Fog"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("distance"))
					{
						fogDistance = ini.get_value_float(0);
					}
					else if (ini.is_value("near"))
					{
						fogNear = ini.get_value_float(0);
					}
					else if (ini.is_value("color"))
					{
						color = ini.get_vector() / 255.0f;
						ClipColor(color);
					}
				}
			}
			else if (ini.is_header("TexturePanels"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("file"))
					{
						shapes.load(GetFullFilename(ini.get_value_string()), nullptr);
					}
				}
			}
			else if (ini.is_header("Lightning"))
			{
				lightning.load(ini);
				lightning.zone = zone;
			}
			else if (ini.is_header("BackgroundLightning"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("gap"))
					{
						lightningGap = ini.get_value_float(0);
						lightningTimer = -lightningGap;
					}
					else if (ini.is_value("duration"))
					{
						lightningDuration = ini.get_value_float(0);
					}
					else if (ini.is_value("color"))
					{
						lightningTint = ini.get_vector() / 255.0f;
					}
					else if (ini.is_value("intensity"))
					{
						lightningIntensity = ini.get_value_float(0);
					}
				}
			}
			else if (ini.is_header("DynamicLightning"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("gap"))
					{
						lightGap = ini.get_value_float(0);
					}
					else if (ini.is_value("duration"))
					{
						lightDuration = ini.get_value_float(0);
					}
					else if (ini.is_value("color"))
					{
						lightColor = ini.get_vector() / 255.0f;
					}
					else if (ini.is_value("ambient_intensity"))
					{
						lightIntensity = ini.get_value_float(0);
					}
					else if (ini.is_value("intensity_increase"))
					{
						lightFlashBonus = ini.get_value_float(0);
					}
				}
			}
			else if (ini.is_header("NebulaLight"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("ambient"))
					{
						hasAmbient = true;
						ambient.r = static_cast<BYTE>(static_cast<int>(ini.get_value_float(0)));
						ambient.g = static_cast<BYTE>(static_cast<int>(ini.get_value_float(1)));
						ambient.b = static_cast<BYTE>(static_cast<int>(ini.get_value_float(2)));
					}
					else if (ini.is_value("sun_burnthrough_intensity"))
					{
						sunBurnthroughIntensity = ini.get_value_float(0);
					}
					else if (ini.is_value("sun_burnthrough_scaler"))
					{
						sunBurnthroughScaler = ini.get_value_float(0);
					}
				}
			}
			else if (ini.is_header("Exclusion Zones"))
			{
				if (!exclusions)
				{
					exclusions = new Exclusion::NebulaExclusionZoneMgr;
				}

				// The values after an exclusion belong to it; a model to the
				// last zone_shell.
				NebulaModel* model = nullptr;
				int count = 0;
				while (ini.read_value())
				{
					if (ini.is_value("exclusion"))
					{
						const char* name = ini.get_value_string();
						const Universe::IZone* excluded = Universe::get_zone(system, name);
						if (!excluded)
						{
							// (The asteroid fields' message.)
							(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: AsteroidField linked to missing Exclusion Zone (%s)",
								__FILE__, __LINE__, name);
						}
						else
						{
							exclusions->push_back(excluded, zone);
							count++;
						}
					}
					else if (ini.is_value("fog_far"))
					{
						if (count)
						{
							exclusions->back()->fogFar = ini.get_value_float(0);
						}
					}
					else if (ini.is_value("zone_shell"))
					{
						model = nullptr;
						if (count)
						{
							Exclusion::NebulaExclusionZone* last = exclusions->back();
							const char* shell = ini.get_value_string();
							last->set_zone_shell_name(shell);
							auto found = models.find(CreateID(shell));
							if (found != models.end())
							{
								model = found->second;
							}
							else
							{
								model = new NebulaModel;
								if (!model->handle.load(shell, nullptr))
								{
									delete model;
									model = nullptr;
								}
								else
								{
									// The engine keeps the colour's address as its user data.
									DALib::Engine->set_user_data(model->handle.instance, reinterpret_cast<intptr_t>(&model->color));
									model->color.set(1.0f, 1.0f, 1.0f);
									models.insert(std::make_pair(last->get_zone_shell_name().id, model));
								}
							}
						}
					}
					else if (ini.is_value("shell_scalar"))
					{
						if (count && model)
						{
							const float scale = ini.get_value_float(0);
							model->scale = scale < 1.0f ? 1.0f : scale;
						}
					}
					else if (ini.is_value("max_alpha"))
					{
						if (count && model)
						{
							const float maxAlpha = ini.get_value_float(0);
							model->baseAlpha = maxAlpha > 1.0f ? 1.0f : maxAlpha;
						}
					}
					else if (ini.is_value("exclusion_tint"))
					{
						if (count && model)
						{
							Vector tint = ini.get_vector() / 255.0f;
							ClipColor(tint);
							model->baseColor = tint;
						}
					}
				}
			}
		}
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: unable to open nebula file %s", __FILE__, __LINE__, path);
	}

	make_puffs();
	if (lightDuration > 0.0f)
	{
		lightningLight = new GameLight;
		lightningLight->set_type(EngineLight::DIRECTIONAL, false);
		lightningLight->set_position(Vector(0.0f, 0.0f, 0.0f));
		const RGB white = { 255, 255, 255 };
		lightningLight->set_color(white);
		const float range = 500000.0f;
		lightningLight->set_range(range);
		if (!lightningLight->enable())
		{
			lightningLight->release();
			lightningLight = nullptr;
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Could not create nebula light of range %g", __FILE__,
				__LINE__, static_cast<double>(range));
		}
		else
		{
			LightOff(lightningLight);
		}
	}
	loaded = true;
}

// The exterior's puffs for the detail (none below 0.05): their radius, number
// and opacity scaled down towards the low-detail shares. plane_slices rings
// from pole to pole (bunched towards the equator by equator_bias) of min_bits
// at the outer rings up to max_bits at the middle one (the rings past it
// turned by half a step), and a puff at each pole. Each puff has a random
// size, roll and shape (by the normalised weights) and is placed on the
// zone's edge towards its direction, moved in by move_bit_percent of the bit
// radius.
void Nebula::make_puffs()
{
	delete[] puffs;
	puffs = nullptr;
	puffCount = 0;
	if (nebulaDetail < 0.05f || !zone || shapeCount <= 0)
	{
		return;
	}

	const Vector center = zone->get_position();
	const float inverse = 1.0f - nebulaDetail;
	const float lod = 1.0f - inverse * inverse;
	const float radius = ((1.0f - lod) * LOW_DETAIL_RADIUS + lod) * bitRadius;
	const float bits = (1.0f - nebulaDetail) * LOW_DETAIL_BITS + nebulaDetail;
	alpha = ((1.0f - lod) * LOW_DETAIL_ALPHA + lod) * opacity;
	const int most = static_cast<int>(maxBits * bits + 0.5f);
	const int least = static_cast<int>(minBits * bits + 0.5f);
	if (planeSlices <= 0)
	{
		return;
	}

	float total = 0.0f;
	for (int i = 0; i < shapeCount; i++)
	{
		total += weights[i];
	}
	for (int i = 0; i < shapeCount && total > 0.0f; i++)
	{
		weights[i] *= 1.0f / total;
	}

	// The puffs of a ring: from least at the poles' rings to most at the
	// middle one.
	const float middle = (planeSlices - 1) * 0.5f;
	auto ringSize = [&](int slice)
	{
		const float s = static_cast<float>(slice);
		const float t = s > middle ? 1.0f - (s - middle) / middle : s / middle;
		return static_cast<int>(floor((1.0 - t) * least + most * t + 0.5));
	};

	int count = 0;
	if (planeSlices == 1)
	{
		count = most;
	}
	else
	{
		for (int slice = 0; slice < planeSlices; slice++)
		{
			count += ringSize(slice);
		}
	}

	puffCount = count + 2;
	puffs = new NebulaPuff[puffCount];
	for (int n = 0; n < puffCount; n++)
	{
		NebulaPuff& puff = puffs[n];
		puff.radius = RandRange(radiusMin, radiusMax) * radius;
		const float roll = static_cast<float>(frand() * (2.0 * PI));
		puff.up = Vector(static_cast<float>(sin(roll)), static_cast<float>(cos(roll)), 0.0f);
		const float pick = static_cast<float>(frand());
		puff.shape = puffShapes[shapeCount - 1];
		float sum = 0.0f;
		for (int k = 0; k < shapeCount; k++)
		{
			sum += weights[k];
			if (pick < sum)
			{
				puff.shape = puffShapes[k];
				break;
			}
		}
	}

	NebulaPuff* puff = puffs;
	float offset = 0.0f;
	for (int slice = 0; slice < planeSlices; slice++)
	{
		int ring;
		if (planeSlices == 1)
		{
			ring = most;
		}
		else
		{
			ring = ringSize(slice);
			if (slice > middle)
			{
				offset = PI / ring;
			}
		}
		const double latitude = acos(((slice + 1.0f) / (planeSlices + 1.0f) * 2.0f - 1.0f) * equatorBias);
		for (int j = 0; j < ring; j++, puff++)
		{
			const double angle = ((2.0 * PI * j) / ring) + offset;
			puff->position.x = static_cast<float>(cos(angle) * sin(latitude));
			puff->position.y = static_cast<float>(cos(latitude));
			puff->position.z = static_cast<float>(sin(angle) * sin(latitude));
			puff->position = zone->get_edge_point(center + puff->position) - center;
			puff->position.resize(puff->position.magnitude() - moveBitPercent * bitRadius);
		}
	}

	// The poles.
	puff->position = zone->get_edge_point(center + Vector(0.0f, 1.0f, 0.0f)) - center;
	puff->position.resize(puff->position.magnitude() - moveBitPercent * bitRadius);
	puff++;
	puff->position = zone->get_edge_point(center + Vector(0.0f, -1.0f, 0.0f)) - center;
	puff->position.resize(puff->position.magnitude() - moveBitPercent * bitRadius);
}

void Nebula::unload()
{
	if (!loaded)
	{
		return;
	}

	shapeCount = 0;
	delete[] puffs;
	puffs = nullptr;
	puffCount = 0;

	for (RingClouds* cloud : clouds)
	{
		delete cloud;
	}
	clouds.clear();

	delete exclusions;
	exclusions = nullptr;

	for (auto& model : models)
	{
		delete model.second;
	}
	models.clear();

	lightning.stop();
	effect.stop();
	if (lightningLight)
	{
		LightOff(lightningLight);
		lightningLight->release();
		lightningLight = nullptr;
	}
	shapes.unload();
	zone = nullptr;
	loaded = false;
}

// Each frame: the clouds' reach (when they changed), the fog amount from the
// camera's depth in the zone, the zone shell (an exclusion zone the camera is
// in: its fog end, its model), the clouds (within 300 of the zone), the
// lightning (deep inside), the timers.
void Nebula::update(ICamera* camera, float dt)
{
	this->dt = dt;
	if (cloudsChanged)
	{
		cloudReach = 0.0f;
		for (RingClouds* cloud : clouds)
		{
			const float reach = cloud->maxDistance * 0.5f + cloud->puffRadius;
			if (reach > cloudReach)
			{
				cloudReach = reach;
			}
		}
		if (exclusions)
		{
			exclusions->set_max_distance(cloudReach);
		}
		cloudsChanged = false;
	}

	Vector position = camera->get_position();
	const bool cut = static_cast<EngineCamera*>(camera)->cut;
	if (fogAmount < 1.0f && (turnTimer > 1.0f || cut))
	{
		turn_puffs(position);
		turnTimer = 0.0f;
	}
	if (fogAmount > 0.0f && (cut || (age > 0.25f && turnTimer != 0.0f)))
	{
		if (exclusions)
		{
			exclusions->sort(&position);
		}
	}

	Vector offset = position - zone->get_position();
	const float distance = offset.magnitude();
	const float depthRange = fogDistance + fogNear;
	offset *= 1.0f / distance;
	const float outside = distance - zone->get_edge_distance(offset);
	if (outside > 0.0f)
	{
		fogAmount = 0.0f;
	}
	else if (-outside > depthRange)
	{
		fogAmount = 1.0f;
	}
	else
	{
		fogAmount = -outside / depthRange;
	}

	if (fogAmount > 0.0f)
	{
		fadeDistance = fogDistance + fogNear;
		fogStart = fogNear;
		if (zoneShell.zone)
		{
			zoneShell.fade = zoneShell.zone->zone->get_immersion(position);
			if (zoneShell.fade < 0.0001f)
			{
				zoneShell.clear();
			}
		}
		if (!zoneShell.zone && exclusions)
		{
			exclusions->is_in_exclusion_zone(position, &zoneShell.zone, &zoneShell.fade, true);
			if (zoneShell.zone)
			{
				auto found = models.find(zoneShell.zone->get_zone_shell_name().id);
				if (found != models.end())
				{
					zoneShell.active = true;
					zoneShell.model = found->second;
				}
			}
		}
		if (zoneShell.zone && zoneShell.fade > 0.0f)
		{
			const float fogFar = zoneShell.zone->fogFar;
			if (fogFar > fogStart)
			{
				fadeDistance = (1.0f - zoneShell.fade) * fadeDistance + fogFar * zoneShell.fade;
			}
		}
	}
	else
	{
		fogStart = outside + fogNear;
		fadeDistance = fogStart + fogDistance;
		if (lightningLight)
		{
			LightOff(lightningLight);
		}
	}

	if (outside < 300.0f)
	{
		for (RingClouds* cloud : clouds)
		{
			cloud->update(camera, dt, fogAmount, exclusions);
		}
	}
	if (fogAmount >= 1.0f)
	{
		update_lightning(position);
	}
	turnTimer += dt;
	age += dt;
	sortTimer += dt;
}

// The side (direction x up) and the up again (side x direction), where the
// cosine between the camera's direction and the up is above 0.25.
void Nebula::turn_puffs(const Vector& position)
{
	const Vector camera = position - zone->get_position();
	for (int i = 0; i < puffCount; i++)
	{
		NebulaPuff& puff = puffs[i];
		Vector direction = camera - puff.position;
		direction.normalize();
		if (fabsf(dot_product(direction, puff.up)) > 0.25f)
		{
			Vector side = cross_product(direction, puff.up);
			side.normalize();
			puff.up = cross_product(side, direction);
		}
	}
}

// Two billboards of the fill shape through the centre, square to the
// direction from the position: one along the zone's longer horizontal axis
// (1.15 times the zone's size that way, and across it 1.15 times the zone's
// edge distance), one along its height (and across it the same). Each fades
// out as the view lines up with its axis; drawn in the fog's colour without
// lights, depth or culling.
void Nebula::draw_billboards(const Vector& position)
{
	if (!exteriorShape)
	{
		return;
	}
	const Vector size = zone->get_size();
	const Vector center = zone->get_position();
	const Matrix orientation = zone->get_orientation();
	const Vector i = orientation.get_i();
	Vector j = orientation.get_j();
	const Vector k = orientation.get_k();
	Vector axis;
	Vector other;
	float radius;
	if (size.x > size.z)
	{
		axis = i;
		radius = size.x;
		other = k;
	}
	else
	{
		axis = k;
		radius = size.z;
		other = i;
	}
	Vector direction = center - position;
	direction.fast_normalize();

	float alpha = 1.0f - fabsf(dot_product(direction, axis));
	alpha = (alpha - 0.0001f) / 0.0049f;
	alpha = alpha > 1.0f ? 1.0f : alpha < 0.0f ? 0.0f : alpha;
	Vector side = cross_product(direction, axis);
	side.fast_normalize();
	side.resize(zone->get_edge_distance(side) * 1.15f);
	axis *= radius * 1.15f;

	float alpha2 = 1.0f - fabsf(dot_product(j, direction));
	alpha2 = (alpha2 - 0.2f) * 5.0f;
	alpha2 = alpha2 > 1.0f ? 1.0f : alpha2 < 0.0f ? 0.0f : alpha2;
	if (alpha2 > 0.0f)
	{
		const float alpha3 = 1.0f - fabsf(dot_product(other, direction));
		alpha2 = (alpha3 - 0.2f) * alpha2 * 5.0f;
		if (alpha2 < 0.0f)
		{
			alpha2 = 0.0f;
		}
	}
	Vector up = cross_product(direction, j);
	up.fast_normalize();
	up.resize(zone->get_edge_distance(up) * 1.15f);
	j *= size.y * 1.15f;

	glDisable(GL_LIGHTING);
	glBlendedNoDepth();
	glBindTexture(exteriorShape->get_rp_handle(0));
	glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
	glBegin(GL_QUADS);
	if (alpha > 0.0f)
	{
		glColor4f(color.x, color.y, color.z, alpha);
		glTexCoord2f(exteriorShape->u0, exteriorShape->v0);
		glVertex3fv(center + side - axis);
		glTexCoord2f(exteriorShape->u1, exteriorShape->v0);
		glVertex3fv(center + side + axis);
		glTexCoord2f(exteriorShape->u1, exteriorShape->v1);
		glVertex3fv(center - side + axis);
		glTexCoord2f(exteriorShape->u0, exteriorShape->v1);
		glVertex3fv(center - side - axis);
	}
	if (alpha2 > 0.0f)
	{
		glColor4f(color.x, color.y, color.z, alpha2);
		glTexCoord2f(exteriorShape->u0, exteriorShape->v0);
		glVertex3fv(center + up - j);
		glTexCoord2f(exteriorShape->u1, exteriorShape->v0);
		glVertex3fv(center + up + j);
		glTexCoord2f(exteriorShape->u1, exteriorShape->v1);
		glVertex3fv(center - up + j);
		glTexCoord2f(exteriorShape->u0, exteriorShape->v1);
		glVertex3fv(center - up - j);
	}
	glEnd();
	glRestoreDepth();
}

// When the zone is at least partly in view and the fog not full: the puffs
// sorted from far to near now and then, then each a quad square to the
// camera's line to it (its radius long), in the exterior colour (by the
// alpha with an alpha texture, else scaled): faded near the camera, out by
// the fog and towards the edge seen from the centre; nothing at an intensity
// below 0.01. The effect at the fog's strength.
void Nebula::draw_puffs(ICamera* camera)
{
	if (puffCount <= 0 || !puffShapes[0] || !(fogAmount < 1.0f))
	{
		return;
	}

	const Transform view = reinterpret_cast<const Transform&>(camera->get_orientation());
	const Vector eye = view.translation;
	const Vector center = zone->get_position();
	const Vector local = view.inverse_rotate_translate(center);
	if (camera->object_visibility(local, zone->get_radius()) < VS_PARTIALLY_VISIBLE)
	{
		return;
	}

	// Neighbours more than 10 apart swapped until none is.
	if (sortTimer > 1.15f)
	{
		int swaps;
		do
		{
			swaps = 0;
			for (int i = 1; i < puffCount; i++)
			{
				const double previous = (center + puffs[i - 1].position - eye).magnitude_squared();
				const double distance = (center + puffs[i].position - eye).magnitude_squared();
				if (previous < distance && fabs(previous - distance) > 10.0)
				{
					swaps++;
					const NebulaPuff saved = puffs[i - 1];
					puffs[i - 1] = puffs[i];
					puffs[i] = saved;
				}
			}
		}
		while (swaps > 0);
		sortTimer = 0.0f;
	}

	glDisable(GL_LIGHTING);
	glBlendedNoDepth();
	glCamera(camera);
	Shape* shape = puffShapes[0];
	glBindTexture(shape->get_rp_handle(0));

	// The first shape's texture decides (once) whether the puffs are blended
	// by their alpha or added.
	const bool alphaTexture = TextureHasAlpha(shape);
	if (alphaTexture)
	{
		glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
	}
	else
	{
		glBlendFunc(GL_ONE, GL_ONE);
	}
	U32 alphaRef = 0;
	DALib::Pipeline->get_render_state(D3DRS_ALPHAREF, &alphaRef);
	DALib::Pipeline->set_render_state(D3DRS_ALPHAREF, 4);

	float puffAlpha = alpha;
	if (fogAmount > 0.5f)
	{
		puffAlpha *= 1.0f - (fogAmount - 0.5f) * 2.0f;
	}

	// Outside only: 0 up to a fog distance of 7000, rising to 1 at 10000.
	float fade = 0.0f;
	if (fogAmount <= 0.0f)
	{
		const float distance = fogStart - fogNear;
		if (!(distance < 7000.0f))
		{
			fade = distance < 10000.0f ? static_cast<float>(1.0 - (10000.0f - distance) / 3000.0f) : 1.0f;
		}
	}

	glBegin(GL_QUADS);
	Vector look = eye - center;
	look.normalize();
	for (int i = 0; i < puffCount; i++)
	{
		const NebulaPuff& puff = puffs[i];
		float intensity = puffAlpha;
		const Vector position = center + puff.position;
		const Vector offset = position - eye;
		const float depth = -view.inverse_rotate_translate(position).z;
		if (depth <= 0.0f)
		{
			continue;
		}
		if (edgeFade || fade < 1.0f)
		{
			Vector direction = puff.position;
			direction.normalize();
			const float cosine = dot_product(direction, look);
			if (edgeFade)
			{
				if (cosine < 0.0f)
				{
					continue;
				}
				if (cosine < 0.05f)
				{
					intensity = cosine * puffAlpha * 20.0f;
				}
			}
			else if (cosine < 0.1f)
			{
				intensity = fade * puffAlpha;
			}
		}
		const float radius = puff.radius;
		Vector side = cross_product(offset, puff.up);
		side.resize(radius);
		Vector up = cross_product(side, offset);
		up.resize(radius);
		if (depth < radius)
		{
			intensity = depth / radius * intensity;
		}
		const Shape* puffShape = puff.shape;
		if (intensity < 0.01f || !puffShape)
		{
			continue;
		}
		if (alphaTexture)
		{
			glColor4f(exteriorColor.x, exteriorColor.y, exteriorColor.z, intensity);
		}
		else
		{
			const Vector scaled = exteriorColor * intensity;
			glColor3f(scaled.x, scaled.y, scaled.z);
		}
		glTexCoord2f(puffShape->u0, puffShape->v0);
		glVertex3fv(position + side + up);
		glTexCoord2f(puffShape->u1, puffShape->v0);
		glVertex3fv(position + side - up);
		glTexCoord2f(puffShape->u1, puffShape->v1);
		glVertex3fv(position - side - up);
		glTexCoord2f(puffShape->u0, puffShape->v1);
		glVertex3fv(position - side + up);
	}
	glEnd();
	DALib::Pipeline->set_render_state(D3DRS_ALPHAREF, alphaRef);
	glRestoreDepth();
	effect.set_strength(1.0f - fogAmount);
}

// The fog over the screen - a quad of its colour, its fog amount as the alpha
// (at full once: then not again while it stays full) - and the lightning.
void Nebula::draw_fog(ICamera* camera)
{
	if (!loaded)
	{
		return;
	}

	if (fogAmount < 1.0f)
	{
		fogDrawnFull = false;
	}
	if ((fogAmount < 1.0f || !fogDrawnFull) && fogAmount > 0.0f)
	{
		if (fogAmount >= 1.0f)
		{
			fogDrawnFull = true;
		}
		glOrthoCamera(camera);
		glDisable(GL_LIGHTING);
		glDepthMask(0);
		glDisable(GL_DEPTH_TEST);
		glDisable(GL_TEXTURE_2D);
		glEnable(GL_BLEND);
		glDisable(GL_CULL_FACE);
		glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
		glBegin(GL_QUADS);
		glColor4f(color.x, color.y, color.z, fogAmount);
		const ViewRect* pane = camera->get_pane();
		const float width = static_cast<float>(pane->x1 - pane->x0);
		const float height = static_cast<float>(pane->y1 - pane->y0);
		glVertex3f(0.0f, 0.0f, 0.0f);
		glVertex3f(width, 0.0f, 0.0f);
		glVertex3f(width, height, 0.0f);
		glVertex3f(0.0f, height, 0.0f);
		glEnd();
		glDepthMask(1);
		glEnable(GL_DEPTH_TEST);
		glDisable(GL_BLEND);
		glEnable(GL_CULL_FACE);
		glPerspectiveCamera(camera);
	}
	if (fogAmount > 0.0f)
	{
		lightning.draw(camera);
	}
}

// (Outside it - its fog below 1) drawn at once from the camera's position: no
// depth writes, no depth test, no lights (white ambient).
void Nebula::draw_exterior(ICamera* camera)
{
	if (loaded && fogAmount < 1.0f)
	{
		DALib::MaterialBatcher->set_bin_priority(1, -1);
		DALib::Pipeline->set_render_state(D3DRS_LIGHTING, FALSE);
		glDepthMask(0);
		glDisable(GL_DEPTH_TEST);
		EngineLight::disable_all();
		DALib::Pipeline->set_render_state(D3DRS_AMBIENT, 0xFFFFFFFF);
		const Transform view = reinterpret_cast<const Transform&>(camera->get_orientation());
		glCamera(camera);
		draw_billboards(view.translation);
		DALib::MaterialBatcher->set_bin_priority(1, 1);
		DALib::Pipeline->set_render_state(D3DRS_LIGHTING, TRUE);
		glDepthMask(1);
		glEnable(GL_DEPTH_TEST);
	}
}

// (Inside it) its fog - from its start to beyond its depth - and its puffs
// drawn at once, as draw_exterior; the fog off after.
void Nebula::draw_interior(ICamera* camera)
{
	if (loaded)
	{
		float depth = (fogStart - fogNear) * 20.0f / fogDistance;
		if (depth < 0.0f)
		{
			depth = 0.0f;
		}
		glFog(&color.x, fogStart, (depth + 1.0f) * fogDistance + fogStart);
		DALib::MaterialBatcher->set_bin_priority(1, -1);
		DALib::Pipeline->set_render_state(D3DRS_LIGHTING, FALSE);
		glDepthMask(0);
		glDisable(GL_DEPTH_TEST);
		EngineLight::disable_all();
		DALib::Pipeline->set_render_state(D3DRS_AMBIENT, 0xFFFFFFFF);
		draw_puffs(camera);
		DALib::MaterialBatcher->set_bin_priority(1, 1);
		DALib::Pipeline->set_render_state(D3DRS_LIGHTING, TRUE);
		glDepthMask(1);
		glEnable(GL_DEPTH_TEST);
		glDisable(GL_FOG);
	}
}

// The zone shell (a model scaled to the exclusion zone, in its tint, faded in
// with the camera's immersion) drawn at once: no lights, white ambient, no
// depth writes, no fog.
void Nebula::draw_zone_shell(ICamera* camera)
{
	if (!loaded || !zoneShell.active)
	{
		return;
	}

	DALib::MaterialBatcher->set_bin_priority(1, -1);
	DALib::Pipeline->set_render_state(D3DRS_LIGHTING, FALSE);
	EngineLight::disable_all();
	U32 oldAmbient = 0;
	DALib::Pipeline->get_render_state(D3DRS_AMBIENT, &oldAmbient);
	DALib::Pipeline->set_render_state(D3DRS_AMBIENT, 0xFFFFFFFF);
	glDepthMask(0);
	glDisable(GL_FOG);

	float fade = (zoneShell.fade - 0.2f) * 1.25f;
	if (fade < 0.0f)
	{
		fade = 0.0f;
	}
	else if (fade > 1.0f)
	{
		fade = 1.0f;
	}
	NebulaModel* model = zoneShell.model;
	model->color = model->baseColor;
	model->alpha = fade * model->baseAlpha;

	const Universe::IZone* shellZone = zoneShell.zone->zone;
	Transform transform;
	const float scale = shellZone->get_radius() * model->scale * 0.001f;
	transform.d[0][0] = transform.d[1][1] = transform.d[2][2] = scale;
	transform = shellZone->get_transform().multiply(transform);
	DALib::Engine->set_transform(model->handle.instance, transform);
	if (model->handle.instance != INVALID_INSTANCE_INDEX)
	{
		DALib::Renderer->render_instance(camera, model->handle.instance, 1.0f, RF_DONT_CULL_FRUSTUM | RF_RELATIVE_LOD, nullptr,
			nullptr);
	}

	DALib::MaterialBatcher->set_bin_priority(1, 1);
	DALib::Pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_CW);
	DALib::Pipeline->set_render_state(D3DRS_LIGHTING, TRUE);
	DALib::Pipeline->set_render_state(D3DRS_AMBIENT, oldAmbient);
	glDepthMask(1);
}

// Its clouds drawn at once in its fog (to the fade distance): no lights,
// white ambient, no depth writes, no culling; the fog off after.
void Nebula::draw_clouds(ICamera* camera)
{
	if (!loaded)
	{
		return;
	}

	DALib::MaterialBatcher->set_bin_priority(1, -1);
	DALib::Pipeline->set_render_state(D3DRS_LIGHTING, FALSE);
	EngineLight::disable_all();
	U32 oldAmbient = 0;
	DALib::Pipeline->get_render_state(D3DRS_AMBIENT, &oldAmbient);
	DALib::Pipeline->set_render_state(D3DRS_AMBIENT, 0xFFFFFFFF);
	glDepthMask(0);
	glFog(&color.x, fogStart, fadeDistance);
	DALib::Pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_NONE);

	for (RingClouds* cloud : clouds)
	{
		cloud->draw(camera, exclusions);
	}

	DALib::MaterialBatcher->set_bin_priority(1, 1);
	DALib::Pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_CW);
	DALib::Pipeline->set_render_state(D3DRS_LIGHTING, TRUE);
	DALib::Pipeline->set_render_state(D3DRS_AMBIENT, oldAmbient);
	glDepthMask(1);
	glDisable(GL_FOG);
}

// 0 outside its zone's sphere or the zone, 1 at the centre (within 0.1) or
// deeper than the fog distance from the zone's edge along the direction from
// the centre, linear between.
float Nebula::get_immersion(const Vector& position)
{
	Vector offset = position - zone->get_position();
	const float radius = zone->get_radius();
	float distance = offset.magnitude_squared();
	if (distance > radius * radius)
	{
		return 0.0f;
	}
	if (distance < 0.1f)
	{
		return 1.0f;
	}
	distance = sqrtf(distance);
	offset *= 1.0f / distance;
	const float depth = zone->get_edge_distance(offset) - distance;
	if (depth < 0.0f)
	{
		return 0.0f;
	}
	if (depth > fogDistance)
	{
		return 1.0f;
	}
	return depth / fogDistance;
}

float Nebula::get_fog_amount()
{
	return fogAmount;
}

Vector Nebula::get_color()
{
	return color;
}

// While the fog flashes, a random part of the tint added (each at most 1).
// The flashes' timer runs here: StarSys asks once a frame.
Vector Nebula::get_fog_color()
{
	if (lightningDuration <= 0.0f)
	{
		return color;
	}

	lightningFlash = false;
	if (lightningTimer > 0.0f)
	{
		lightningTimer += dt;
		lightningFlash = true;
		if (lightningTimer > lightningDuration)
		{
			lightningTimer = static_cast<float>((frand() * 0.7f - 1.5) * lightningGap);
		}
	}
	else
	{
		lightningTimer += dt;
		if (lightningTimer > 0.0f)
		{
			lightningFlash = true;
		}
	}

	if (!lightningFlash)
	{
		return color;
	}

	const float random = rand() * (1.0f / 32768.0f);
	Vector flash = lightningTint * (rand() * lightningIntensity * random * (1.0f / 32768.0f)) + color;
	ClipColor(flash);
	return flash;
}

float Nebula::get_fog_start()
{
	return fogStart;
}

float Nebula::get_fade_distance()
{
	return fadeDistance;
}

// In a zone shell between the fog's own end and the fade distance by the
// immersion in the shell; else the fade distance over the square of the
// immersion (at least 0.0001) while not fully inside.
float Nebula::get_fog_end(const Vector& position)
{
	if (zoneShell.zone)
	{
		const float immersion = zoneShell.zone->zone->get_immersion(position);
		return (fogNear + fogDistance) * (1.0f - immersion) + immersion * fadeDistance;
	}
	const float immersion = get_immersion(position);
	if (immersion < 1.0f)
	{
		float square = immersion * immersion;
		if (square < 0.0001f)
		{
			square = 0.0001f;
		}
		return fadeDistance / square;
	}
	return fadeDistance;
}

// 500 beyond the fade distance, at least the minimum; in a zone shell at least
// 500 beyond the shell's diameter. (The far clip given is not used.)
float Nebula::get_far_clip(float farClip)
{
	float clip = get_fade_distance() + 500.0f;
	if (clip < minFarClip)
	{
		clip = minFarClip;
	}
	if (zoneShell.zone)
	{
		const float outer = zoneShell.zone->zone->get_radius() * 2.0f + 500.0f;
		return clip > outer ? clip : outer;
	}
	return clip;
}

const RGB* Nebula::get_ambient()
{
	return hasAmbient ? &ambient : nullptr;
}

const Universe::IZone* Nebula::get_zone()
{
	return zone;
}

float Nebula::get_sphere(Vector& center)
{
	center = zone->get_position();
	return zone->get_radius();
}

// Its timer runs with the frame's time; while above 0 the light flashes in a
// random part of its colour (more while the fog flashes); after its duration
// it goes off, points a random way and waits a random part of its gap.
void Nebula::update_lightning(const Vector& position)
{
	if (!lightningLight || lightDuration <= 0.0f)
	{
		return;
	}

	lightningLight->set_position(position);
	if (lightTimer > 0.0f)
	{
		lightTimer += dt;
		if (lightTimer > lightDuration)
		{
			lightTimer = static_cast<float>((frand() * 0.7f - 1.5) * lightGap);
			// (The random numbers drawn z, y, x.)
			const double z = frand();
			const double y = frand();
			const double x = frand();
			Vector direction(static_cast<float>(x * 2 - 1.0), static_cast<float>(y * 2 - 1.0), static_cast<float>(z * 2 - 1.0));
			direction.normalize();
			lightningLight->set_direction(direction);
			LightOff(lightningLight);
			return;
		}
	}
	else
	{
		lightTimer += dt;
		if (!(lightTimer > 0.0f))
		{
			return;
		}
	}

	float intensity = lightIntensity;
	if (lightningFlash)
	{
		intensity += lightFlashBonus;
	}
	const float random = rand() * (1.0f / 32768.0f);
	Vector flash = lightColor * (rand() * random * intensity * (1.0f / 32768.0f));
	ClipColor(flash);
	lightningLight->set_color(RGBA(flash * 255.0f));
	if (!lightningLight->on)
	{
		lightningLight->enable();
	}
}

void Nebula::set_detail(float detail)
{
	for (RingClouds* cloud : clouds)
	{
		cloud->set_intensity(detail);
	}
	make_puffs();
}

INebula* Nebula_Create()
{
	Nebula* nebula = new Nebula;
	nebula->set_detail(nebulaDetail);
	return nebula;
}

void Nebula_Destroy(INebula* nebula)
{
	delete nebula;
}

void Nebula_SetDetail(float value)
{
	Space_SetCameraCut();
	nebulaDetail = value;
	for (INebula* nebula : StarSys_GetNebulae())
	{
		nebula->set_detail(value);
	}
	PlanetRing_SetIntensity(value);
}

// The option Nebula.
static PerfOptions::Registrar nebulaOption(new PerfOptions::CallbackClass("Nebula", Nebula_SetDetail), 1405);
