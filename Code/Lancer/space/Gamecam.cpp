#include <stdlib.h>
#include <string.h>

#include <list>

#include <Common/CSolar.h>
#include <Common/FastInvSqrt.h>
#include <Common/IObjDB.h>
#include <Common/ISpatialPartition.h>
#include <Common/ObjectType.h>
#include <Common/Universe.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "cmn/EngineLight.h"
#include "cmn/Letterbox.h"
#include "cmn/OpenGL.h"
#include "cmn/Timing.h"
#include "space/ClientHandlers.h"
#include "space/CliAsteroid.h"
#include "space/Effect.h"
#include "space/EffectTypes.h"
#include "space/GameCamera.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/JumpEffect.h"
#include "space/Nebula.h"
#include "space/ObjDB.h"
#include "space/PlanetRing.h"
#include "space/Space.h"
#include "space/StarEffects.h"
#include "space/StarSys.h"
#include "space/ZItem.h"

/*
 * space/Gamecam.cpp
 *
 * The game's camera in space. It keeps its velocity, clears the background
 * to a colour and draws the scene: the nebulae, the asteroid fields' cubes,
 * the planet rings' pieces and the objects near the camera go to the sorted
 * draw lists of space/ZItem.cpp (the items of the nebulae, the fields and
 * the rings are made here), which draw them; then the system's background,
 * the effects and the stars. The background is cleared to the system's
 * colour, or to the fog's of the nebula the camera is in. In the jump
 * tunnel only the tunnel and the player's ship are drawn.
 */

INebula* cameraNebula = nullptr;
float cameraNebulaFadeSq = 0.0f;
int cameraNebulaState = 0;

namespace
{
	// What render draws (its flags; space draws everything).
	enum RenderFlags : unsigned int
	{
		RENDER_BACKGROUND = 0x0001,
		RENDER_SHIPS = 0x0020,
		RENDER_LARGE_OBJECTS = 0x0040,
		RENDER_PROJECTILES = 0x0080,		// the guided missiles, mines and countermeasures
		RENDER_EFFECTS = 0x0100,			// the effects and the stars
		RENDER_OBJECTS = 0x0400,			// the plain objects (debris ...)
		RENDER_LOOT = 0x0800,
	};

	// A nebula.
	struct ZItemNebula : public ZItem::Zitem
	{
		ZItemNebula(INebula* nebula, float distance) : nebula(nebula)
		{
			this->distance = distance;
		}

		void render(ICamera* camera) override
		{
			nebula->draw_exterior(camera);
			nebula->draw_interior(camera);
		}

		int get_type() override
		{
			return 2;
		}

		INebula* nebula;
	};

	// A cube of an asteroid field.
	struct ZItemAsteroidField : public ZItem::Zitem
	{
		ZItemAsteroidField(AsteroidField* field, float distance, int cube) : field(field), cube(cube)
		{
			this->distance = distance;
		}

		void render(ICamera* camera) override
		{
			field->draw_cube(camera, cube);
		}

		int get_type() override
		{
			return 2;
		}

		AsteroidField* field;
		int cube;
	};

	// A piece of a planet's ring.
	struct ZItemPlanetRing : public ZItem::Zitem
	{
		ZItemPlanetRing(IPlanetRing* ring, float distance, int piece) : ring(ring), piece(piece)
		{
			this->distance = distance;
		}

		void render(ICamera* camera) override
		{
			ring->draw_piece(camera, piece);
		}

		int get_type() override
		{
			return 2;
		}

		IPlanetRing* ring;
		int piece;
	};

	// The stars' effects are drawn at all.
	bool StarsShown()
	{
		return GetConfigOption(CONFIG_EFFECTS) && GetConfigOption(CONFIG_SUN) && GetConfigOption(CONFIG_SUN_EFFECTS);
	}

	// The square of the distance from a point to a zone's edge (0 inside it).
	float EdgeDistanceSquared(const Universe::IZone* zone, const Vector& from, float inside)
	{
		Vector direction = zone->get_position() - from;
		float length = fast_length(direction);
		direction /= length;
		float edge = zone->get_edge_distance(direction);
		if (length <= edge)
		{
			return inside;
		}
		float outside = length - edge;
		return outside * outside;
	}
}

GameCamera::GameCamera()
{
	unknownF0 = 0;
	unknownEC = 0;
	target = nullptr;
	clearColor = false;
	clearDepth = false;
	unknownF4 = false;
	unknownF5 = false;
	unknownF6 = false;
	fov = 35.0f;
	set_fovx(35.0f);
	velocity.zero();
	lastPosition.zero();
}

const char* GameCamera::get_name()
{
	return "GameCamera";
}

void GameCamera::set_target(IObjRW* object)
{
	target = object;
}

// The field of view the parameters set is kept (render restores it).
bool GameCamera::set_parameter(const char* name, const char* value)
{
	if (!EngineCamera::set_parameter(name, value))
	{
		return false;
	}
	if (_stricmp(name, "fovx") == 0 || _stricmp(name, "fovy") == 0)
	{
		fov = get_fovx();
	}
	return true;
}

bool GameCamera::activate(const ViewRect* pane)
{
	bool result = set_viewport(*pane);
	if (result)
	{
		set_view_pane(pane);
	}
	return result;
}

void GameCamera::deactivate()
{
}

void GameCamera::set_view_pane(const ViewRect* pane)
{
	set_pane(*pane, false);
	Letterbox_Refresh();
}

void GameCamera::setup()
{
	Letterbox_Update(this, static_cast<float>(Timing_GetDelta()));
	if (clearColor || clearDepth)
	{
		clear();
	}
	glViewportCamera(this, __FILE__, __LINE__);
	glCamera(this);
}

// With the letterbox on, the whole screen is cleared to black and the pane
// to the colour.
void GameCamera::clear()
{
	unsigned int mask = 0;
	bool letterbox = false;
	float red = 0.0f;
	float green = 0.0f;
	float blue = 0.0f;
	if (clearColor)
	{
		red = static_cast<float>(clearRed * (1.0 / 255.0));
		green = static_cast<float>(clearGreen * (1.0 / 255.0));
		blue = static_cast<float>(clearBlue * (1.0 / 255.0));
		if (Letterbox_IsOn())
		{
			letterbox = clearRed != 0 || clearGreen != 0 || clearBlue != 0;
		}
		if (letterbox)
		{
			glClearColor(0.0f, 0.0f, 0.0f, 1.0f);
		}
		else
		{
			glClearColor(red, green, blue, 1.0f);
		}
		mask = GL_COLOR_BUFFER_BIT;
	}
	if (clearDepth)
	{
		mask |= GL_DEPTH_BUFFER_BIT;
	}
	if (mask != 0)
	{
		glViewportCamera(nullptr, __FILE__, __LINE__);
		glClear(mask);
		if (clearColor && letterbox)
		{
			glViewportCamera(this, __FILE__, __LINE__);
			glClearColor(red, green, blue, 1.0f);
			glClear(GL_COLOR_BUFFER_BIT);
		}
	}
}

void GameCamera::update(float dt)
{
	const Vector& position = get_position();
	if (dt != 0.0f)
	{
		velocity = (position - lastPosition) / dt;
	}
	lastPosition = position;
}

Vector GameCamera::get_look_pos() const
{
	return velocity;
}

// The nebulae into the draw lists, but the one the camera is in (its fog),
// or else the nearest within the fade distance; inside a nebula nothing
// else is drawn.
void GameCamera::find_nebulae()
{
	float fadeDistanceSq = static_cast<float>(cameraFadeDistance * cameraFadeDistance);
	cameraNebula = nullptr;
	cameraNebulaState = NEBULA_NONE;
	cameraNebulaFadeSq = 0.0f;
	if (!GetConfigOption(CONFIG_EFFECTS) || !GetConfigOption(CONFIG_NEBULA))
	{
		return;
	}

	for (INebula* nebula : StarSys_GetNebulae())
	{
		float distance = EdgeDistanceSquared(nebula->get_zone(), get_position(), 0.0f);

		if (cameraNebulaState == NEBULA_NONE)
		{
			float immersion = nebula->get_immersion(get_position());
			if (immersion >= 1.0f)
			{
				cameraNebulaState = NEBULA_INSIDE;
				cameraNebula = nebula;
				float fade = nebula->get_fade_distance();
				cameraNebulaFadeSq = fade * fade;
				ZItem::zitemList.clear();
				return;
			}
			if (immersion > 0.0f)
			{
				if (cameraNebula != nullptr)
				{
					ZItem::zitemList.add_list2(new ZItemNebula(cameraNebula, fadeDistanceSq));
				}
				cameraNebulaState = NEBULA_NEAR;
				cameraNebula = nebula;
				float fade = nebula->get_fade_distance();
				cameraNebulaFadeSq = fade * fade;
				continue;
			}
		}
		if (cameraNebulaState == NEBULA_NONE && distance < fadeDistanceSq)
		{
			if (cameraNebula != nullptr)
			{
				ZItem::zitemList.add_list2(new ZItemNebula(cameraNebula, fadeDistanceSq));
			}
			fadeDistanceSq = distance;
			cameraNebula = nebula;
			continue;
		}
		ZItem::zitemList.add_list2(new ZItemNebula(nebula, distance));
	}
}

// The asteroid fields' visible cubes into the draw lists (a field of one
// cube: the field): within the fade distance into the near list (the
// nearest pushed back to a quarter of it), beyond it into the far list.
void GameCamera::find_asteroid_fields()
{
	float fadeSq = static_cast<float>(cameraFadeDistance * cameraFadeDistance);
	float nearSq = static_cast<float>((cameraFadeDistance * 0.25) * (cameraFadeDistance * 0.25));
	if (!GetConfigOption(CONFIG_EFFECTS) || !GetConfigOption(CONFIG_ASTEROID_EXT))
	{
		return;
	}

	for (AsteroidField* field : Asteroid_GetFields())
	{
		int count = field->get_cube_count();
		if (count == 1)
		{
			float distance = EdgeDistanceSquared(field->zone, get_position(), nearSq);
			if (distance < nearSq)
			{
				distance = nearSq;
			}
			if (distance < fadeSq)
			{
				ZItem::zitemList.add_list0(new ZItemAsteroidField(field, distance, 0));
			}
			else
			{
				ZItem::zitemList.add_list2(new ZItemAsteroidField(field, distance, 0));
			}
			continue;
		}

		const Vector& camera = get_position();
		const Transform& inverse = get_inverse_transform();
		for (int i = 0; i < count; i++)
		{
			const Vector position = field->get_piece_pos(i);
			if (object_visibility(inverse.rotate_translate(position), field->get_piece_radius(i)) < VS_PARTIALLY_VISIBLE)
			{
				continue;
			}
			double distance = (position - camera).magnitude_squared();
			if (fadeSq < distance)
			{
				ZItem::zitemList.add_list2(new ZItemAsteroidField(field, static_cast<float>(distance), i));
			}
			else
			{
				if (nearSq > distance)
				{
					distance = (nearSq - distance) * 0.05f + nearSq;
				}
				ZItem::zitemList.add_list0(new ZItemAsteroidField(field, static_cast<float>(distance), i));
			}
		}
	}
}

// The planet rings' visible pieces into the draw lists (a ring of one
// piece: the ring): within 5000 of the fade distance into the near list
// (by the distance to the piece's sphere), beyond it into the far list.
// A piece without a position is reported and skipped.
void GameCamera::find_planet_rings()
{
	float fadeSq = (cameraFadeDistance - 5000.0f) * (cameraFadeDistance - 5000.0f);
	if (!GetConfigOption(CONFIG_EFFECTS))
	{
		return;
	}

	for (IPlanetRing* ring : PlanetRing_GetRings())
	{
		int count = ring->get_piece_count();
		if (count == 1)
		{
			float distance = EdgeDistanceSquared(ring->get_zone(), get_position(), 1.0f);
			if (distance < 1.0f)
			{
				distance = 1.0f;
			}
			if (distance < fadeSq)
			{
				ZItem::zitemList.add_list0(new ZItemPlanetRing(ring, distance, 0));
			}
			else
			{
				ZItem::zitemList.add_list2(new ZItemPlanetRing(ring, distance, 0));
			}
			continue;
		}

		const Vector& camera = get_position();
		const Transform& inverse = get_inverse_transform();
		for (int i = 0; i < count; i++)
		{
			float radius = ring->get_piece_radius(i);
			const Vector* position = ring->get_piece_position(i);
			if (position == nullptr)
			{
				GENERAL_ERROR("ring piece returned null position pointer");
				continue;
			}
			if (object_visibility(inverse.rotate_translate(*position), radius) < VS_PARTIALLY_VISIBLE)
			{
				continue;
			}
			double distance = (*position - camera).magnitude_squared();
			if (distance > fadeSq)
			{
				ZItem::zitemList.add_list2(new ZItemPlanetRing(ring, static_cast<float>(distance), i));
			}
			else
			{
				float radiusSq = radius * radius;
				if (distance < radiusSq)
				{
					distance = 0.0;
				}
				else
				{
					distance -= radiusSq;
				}
				ZItem::zitemList.add_list0(new ZItemPlanetRing(ring, static_cast<float>(distance), i));
			}
		}
	}
}

void GameCamera::render(unsigned int flags, unsigned int unknown)
{
	Ship* player = static_cast<Ship*>(Space_GetPlayer());
	if (player != nullptr && (player->jumpState == 2 || player->jumpState == 3))
	{
		// In the jump tunnel: the tunnel, the player's ship and the jump's
		// effects, in the tunnel's colour.
		cameraNebula = nullptr;
		set_clip(get_znear(), cameraFarDistance);
		if (get_fovx() != fov)
		{
			set_fovx(fov);
		}
		player->jumpEffect->draw(this);
		player->draw(this, ObjectLod(VS_UNKNOWN, -1), nullptr, nullptr);
		if (GetConfigOption(CONFIG_EFFECTS))
		{
			Effect_DrawList(this, static_cast<float>(Timing_GetDelta()), EFT_JUMP_EFFECTS);
			Effect_DrawList(this, static_cast<float>(Timing_GetDelta()), EFT_ENGINE_FIRE);
		}
		const RGB* color = player->jumpEffect->get_color();
		if (color != nullptr)
		{
			set_clear_color(color->r, color->g, color->b);
		}
		cut = false;
		return;
	}

	ZItem::zitemList.clear();
	ZItem::zitemList.flags = flags;
	ZItem::zitemList.unknown04 = unknown;
	find_nebulae();
	if (cameraNebulaState != NEBULA_INSIDE)
	{
		set_clip(get_znear(), cameraMaxZFar);
		find_asteroid_fields();
		find_planet_rings();
		set_clip(get_znear(), cameraFarDistance);
	}

	float farClip;
	if (cameraNebulaState != NEBULA_INSIDE)
	{
		farClip = cameraFarDistance;
	}
	else
	{
		farClip = cameraNebula->get_far_clip(cameraFarDistance);
		if (farClip > cameraFarDistance)
		{
			farClip = cameraFarDistance;
		}
	}
	set_clip(get_znear(), farClip);
	ZItem::zitemList.farDistance = farClip;

	// The solars near the camera (but the large ones) and the HUD's objects.
	if (GetConfigOption(CONFIG_OBJECTS) && GetConfigOption(CONFIG_SOLAR))
	{
		ISpatialPartition* spatial = clientObjDB->get_spatial(OBJ_SOLARS);
		if (spatial != nullptr)
		{
			ISpatialPartition::Result<0x800> result;
			if (spatial->query(ISpatialPartition::Sphere(get_position(), objectRange), result) > 0)
			{
				for (unsigned int i = 0; i < result.count; i++)
				{
					GameObject* object = dynamic_cast<GameObject*>(result[i]);
					if (object != nullptr && !ObjDB_IsLargeObject(object))
					{
						ZItem::zitemList.add_object(object, this);
					}
				}
			}
		}
		int count = HUD_GetObjectCount();
		for (int i = 0; i < count; i++)
		{
			ZItem::zitemList.add_object(HUD_GetObject(i), this);
		}
	}
	if ((flags & RENDER_LARGE_OBJECTS) && GetConfigOption(CONFIG_SOLAR) && GetConfigOption(CONFIG_OBJECTS))
	{
		ObjDB_LargeObjects objects;
		for (GameObject* object = objects.first(); object != nullptr; object = objects.next())
		{
			if (GetConfigOption(CONFIG_PLANETS) || !CSolar::cast(object)->is_planetary())
			{
				ZItem::zitemList.add_object(object, this);
			}
		}
	}
	if (GetConfigOption(CONFIG_OBJECTS))
	{
		if ((flags & RENDER_SHIPS) && GetConfigOption(CONFIG_SHIPS))
		{
			ZItem::zitemList.add_objects(OBJDB_SHIP, this);
		}
		if ((flags & RENDER_PROJECTILES) && GetConfigOption(CONFIG_PROJECTILES))
		{
			ZItem::zitemList.add_objects(OBJDB_GUIDED, this);
			ZItem::zitemList.add_objects(OBJDB_MINE, this);
			ZItem::zitemList.add_objects(OBJDB_COUNTERMEASURE, this);
		}
		if ((flags & RENDER_LOOT) && GetConfigOption(CONFIG_DEBRIS))
		{
			ZItem::zitemList.add_objects(OBJDB_LOOT, this);
		}
		if ((flags & RENDER_OBJECTS) && GetConfigOption(CONFIG_DEBRIS))
		{
			ZItem::zitemList.add_objects(OBJDB_OBJECT, this);
		}
	}
	ZItem::zitemList.sort();

	DALib::Pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_CW);
	if (cameraNebulaState != NEBULA_INSIDE && GetConfigOption(CONFIG_BACKGROUND) && (flags & RENDER_BACKGROUND))
	{
		StarSys_DrawBackground(this);
	}
	ZItem::zitemList.draw_far(this);
	ZItem::zitemList.draw(this);

	if (flags & RENDER_EFFECTS)
	{
		EngineLight::disable_all();
		DALib::Pipeline->set_render_state(D3DRS_LIGHTING, FALSE);
		if (GetConfigOption(CONFIG_EFFECTS))
		{
			if (cameraNebulaState != NEBULA_NONE)
			{
				const float black[3] = { 0.0f, 0.0f, 0.0f };
				glFog(black, cameraNebula->get_fog_start(), cameraNebula->get_fog_end(get_position()));
			}
			else
			{
				glDisable(GL_FOG);
			}
			set_clip(get_znear(), farClip);
			Effect_DrawList(this, static_cast<float>(Timing_GetDelta()), -1);
			glDisable(GL_FOG);
		}
		draw_stars();
	}
	DALib::Pipeline->set_render_state(D3DRS_AMBIENT, 0xFFFFFFFF);

	// The background colour for the next frame: the system's, or the fog's of
	// a nebula that is all fog.
	RGB color = StarSys_GetBackgroundColor();
	if (cameraNebula != nullptr && cameraNebula->get_fog_amount() >= 1.0f)
	{
		Vector fog = cameraNebula->get_fog_color();
		color.r = static_cast<unsigned char>(fog.x * 255.0f);
		color.g = static_cast<unsigned char>(fog.y * 255.0f);
		color.b = static_cast<unsigned char>(fog.z * 255.0f);
	}
	set_clear_color(color.r, color.g, color.b);
	cut = false;
}

// Inside a nebula the stars are not drawn, their alpha only set.
void GameCamera::draw_stars()
{
	draw_stars_first();
	draw_stars_second();
}

void GameCamera::draw_stars_first()
{
	if (!StarsShown())
	{
		return;
	}
	for (StarEffects::Star* star : *StarEffects_GetStars())
	{
		if (cameraNebulaState != NEBULA_INSIDE)
		{
			star->draw_first(this, 1.0f);
		}
		else
		{
			star->alpha = 1.0f;
		}
	}
}

void GameCamera::draw_stars_second()
{
	if (!StarsShown())
	{
		return;
	}
	for (StarEffects::Star* star : *StarEffects_GetStars())
	{
		star->draw_second(this, 1.0f);
	}
}

int GameCamera::get_view_mode()
{
	return 1;
}
