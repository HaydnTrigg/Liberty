#include <math.h>
#include <string.h>

#include <algorithm>
#include <list>
#include <vector>

#include <Common/CObject.h>
#include <Common/Common.h>
#include <Common/CSolar.h>
#include <Common/INI_Reader.h>
#include <Common/PhySys.h>
#include <Common/TString.h>
#include <Common/Universe.h>
#include <DALib/DALib.h>
#include <RendComp/ICamera.h>
#include <RendComp/View2D.h>
#include <RP9/RenderPipeline.h>

#include "Config.h"
#include "PerfOptions.h"
#include "PixelFormat.h"
#include "cmn/EngineCamera.h"
#include "cmn/OpenGL.h"
#include "cmn/ShapeDB.h"
#include "space/CliAsteroid.h"
#include "space/GameObject.h"
#include "space/Nebula.h"
#include "space/Solar.h"
#include "space/Space.h"
#include "space/StarEffects.h"
#include "space/StarSys.h"

/*
 * space/StarEffects.cpp
 *
 * The stars ([Star] of solar\StarArch.ini). A star has up to two parts (its
 * glow and its centre: quads facing the camera, drawn with the solar), and
 * three effects drawn on the screen by the camera's two passes:
 *   - the glow (lens_glow, StarSpines): a disc around the star's point on the
 *     screen, as a ring of thirteen entries (the centre and twelve points
 *     around it) and an inner ring of twelve. Each entry fades toward whether
 *     a ray from the camera through its point to the star is blocked by an
 *     object, so a ship passing in front of the star covers part of it; the
 *     star's size on the screen decides how many entries are tested;
 *   - the spines (StarSpineSet): rays from the star, each fading with the
 *     glow's entries in its direction;
 *   - the lens flare (StarLensFlare): beads along the line from the star
 *     through the screen's centre.
 * A star in or behind a nebula or asteroid field zone, or seen from a trade
 * lane, fades out. The option SunEffect sets how many levels of the glow's
 * detail are dropped.
 */

// A part of a star ([star_glow]): a square of its shape facing the camera.
struct StarPart
{
	// The part of that nickname of the file (0; 2: none, 1: no file).
	int load(const char* file, const char* nickname);

	// Facing the camera at the position: a fan of eight triangles over the
	// square (the radius by the size along the two axes) - the centre in the
	// inner colour, the corners and the edges' middles in the outer one.
	void draw(const Vector& position, float size, const Vector& up, const Vector& right, float alpha);

	TString<32> name;				// its shape's ([star_glow] shape)
	float radius = 1.0f;			// [star_glow] scale
	Vector innerColor = Vector(1.0f, 1.0f, 1.0f);
	Vector outerColor = Vector(1.0f, 1.0f, 1.0f);
	float alpha = 1.0f;
	Shape* shape = nullptr;			// looked up by its name once (Star::update)
	bool textureAlpha = false;		// its texture is compressed or has alpha: blended by alpha, else added
};

// An entry of the glow: a point of the disc (in units of the star's flare
// size) and how much of it is seen.
struct StarSpineKey
{
	// The value moved toward (1 - hidden) * scale - up by rise, down by fall,
	// not past it - and kept within 0 - 1.
	void update(float hidden, float rise, float fall, float scale);

	// Its vertex: the colour at spineAlpha by its value and the alpha, its
	// texture coordinates, its point by the size from the position.
	void draw(const Vector& position, float size, const Vector& color, float alpha);

	float x = 0.0f;
	float y = 0.0f;
	float u = 0.0f;					// its texture coordinates
	float v = 0.0f;
	float value = 1.0f;				// how much of it is seen (0 - 1)
	bool updated = false;			// update reached it this frame
};

// A star's glow ([lens_glow]).
struct StarSpines
{
	StarSpines();

	// The glow of that nickname of the file (0; 2: none, 1: no file); then
	// (found or not) its colour between the inner and outer ones.
	int load(const char* file, const char* nickname);

	// The two rings: the centre and twelve points 30 degrees apart, the inner
	// ring those points drawn toward the centre by interiorTween.
	void build();

	// How much of the glow is seen.
	float get_value() const;

	// The entries moved toward what can be seen of them.
	void update_visibility(ICamera* camera, StarEffects::Star* star, float dt);

	// All entries moved toward hidden over the time given.
	void fade(float dt);

	// Over the star's point on the screen.
	void draw(StarEffects::Star* star, float alpha);

	// How many levels of detail the option SunEffect shows: from all to none.
	void set_detail(float detail)
	{
		shown = static_cast<int>(count * (1.0f - detail) + 0.5f);
	}

	StarSpineKey ring[13];			// the centre, then the ring
	StarSpineKey inner[12];			// the inner ring
	int diagonals[12];				// each segment's diagonal: 0 inner[i + 1] - ring[i + 1], 1 inner[i] - ring[i + 2]
	Vector innerColor;
	Vector color;					// the inner and outer colours mixed by interiorTween
	Vector outerColor;
	float radiusScale;
	int detail;						// the level of detail of this frame (0 - 5)
	int count;						// max_LOD
	int shown;						// the levels the option SunEffect drops
	TString<32> name;				// its shape's
	Shape* shape;					// found by its name once
	bool textureAlpha;				// its texture is compressed or has alpha: added by alpha, else wholly
	float fadeIn;					// glow_fade_in_seconds
	float fadeOut;					// glow_fade_out_seconds
	float interiorTween;
	float interiorRayTween;
	int limits[5];					// the flare sizes of the levels of detail
};

// A bead of a star's lens flare.
struct StarFlareBead
{
	float position;					// along the line through the screen's centre
	float size;
	float r;
	float g;
	float b;
	float a;
};

// A star's lens flare ([lens_flare]).
struct StarLensFlare
{
	~StarLensFlare();

	// The lens flare of that nickname of the file (0; 2: none, 1: no file).
	int load(const char* file, const char* nickname);

	// Its beads along the line from the star's point on the screen through
	// the screen's centre.
	void draw(ICamera* camera, StarEffects::Star* star, float alpha);

	std::vector<StarFlareBead*> beads;
	TString<32> name;				// its shape's
	Shape* shape = nullptr;			// found by its name once
	float minSize = 5.0f;			// min_radius
	float maxSize = 800.0f;			// max_radius
};

// A spine of a star.
struct StarSpine
{
	float x;						// its direction (around the circle)
	float y;
	float length;					// by the star's size
	float width;
	Vector innerColor;				// at the star
	Vector outerColor;				// at its end
	float alpha;
};

// A star's spines ([spines]).
struct StarSpineSet
{
	// The spines of that nickname of the file (0; 2: none, 1: no file).
	int load(const char* file, const char* nickname);

	// From the star's point on the screen.
	void draw(StarEffects::Star* star, float alpha);

	// A spine's value from the glow's entries in its direction.
	float get_spine_value(int index, int count, StarEffects::Star* star) const;

	std::vector<StarSpine> spines;
	TString<32> name;				// its shape's
	Shape* shape = nullptr;			// found by its name once
	float minSize = 1.0f;			// min_radius
	float maxSize = 1000.0f;		// max_radius
};

static std::list<StarEffects::Star*> stars;

// The option SunEffect: the stars' detail (0 - 1).
static float sunDetail;

// The ray tests of this frame.
static int rayTests = 0;

// How the glow and spines are drawn.
static float spineAlpha = 0.5f;			// the glow's alpha by the entries' values
static int glowRing = 13;				// the ring's entries drawn (below detail 3)
static int glowFirst = 0;				// the segments drawn (from detail 3)
static int glowSegments = 12;
static int drawGlowCore = 1;			// the inner ring's fan (from detail 3)
static int glowCore = 12;
static bool glowSolid = false;			// the glow drawn without blending
static float spineBlend = 0.8f;			// the spines' alpha: their glow value by this, the star's visibility by the rest
static bool drawParts = true;
static bool drawSpines = true;
static bool drawGlow = true;
static bool drawLensFlare = true;

ShapeMap StarEffects::Star::shapes;

// Whether the texture of a shape is compressed or has alpha.
static bool HasTextureAlpha(Shape* shape)
{
	PixelFormatID format;
	if (shape && DALib::Pipeline->get_texture_format(shape->get_rp_handle(0), &format.pf) == GR_OK)
	{
		return format.is_compressed() || format.has_alpha();
	}
	return false;
}

std::list<StarEffects::Star*>* StarEffects_GetStars()
{
	return &stars;
}

StarEffects::Star* StarEffects_Create(Solar* solar)
{
	stars.push_back(new StarEffects::Star(solar));
	return stars.back();
}

void StarEffects_DestroyAll()
{
	for (StarEffects::Star* star : stars)
	{
		delete star;
	}
	stars.clear();
}

// Whether something on the ray hides the star: an object - not the star's
// own solar, nor (inside) the player, nor a shield part - that looks larger
// than 0.65 of the star's flare size at its depth before the camera.
static bool StarEffects_IsBlocked(StarEffects::Star* star, const Vector& from, const Vector& to, ICamera* camera)
{
	rayTests++;
	CSolar* solar = CSolar::cast(static_cast<GameObject*>(star->object));
	CObject* player = nullptr;
	if (Space_IsInside())
	{
		player = CObject::cast(Space_GetPlayer());
	}

	static PhySys::RayHit hits[6];
	const int count = PhySys::FindRayCollisions(StarSys_GetSystem(), from, to, hits, 6);
	const float limit = star->screenRadius * 0.65f;
	for (int i = 0; i < count; i++)
	{
		CObject* object = hits[i].object;
		if (object->is_shield_part(hits[i].part))
		{
			continue;
		}
		if (object == solar || object == player)
		{
			continue;
		}
		Vector view = camera->get_inverse_transform().rotate_translate(object->transform.translation);
		if (view.z > -0.1f)
		{
			view.z = -0.1f;
		}
		const float size = camera->get_hpc() * camera->get_znear() * (-1.0f / view.z) * object->radius;
		if (size > limit)
		{
			return true;
		}
	}
	return false;
}

// Reads the [section] of that nickname of an ini file: 'read' is called for
// each value after the nickname. 0; 2: no such section, 1: no file.
template <class Read>
static int ReadSection(const char* file, const char* section, const char* nickname, Read read)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return 1;
	}
	while (ini.read_header())
	{
		if (!ini.is_header(section))
		{
			continue;
		}
		while (ini.read_value())
		{
			if (!ini.is_value("nickname"))
			{
				continue;
			}
			if (_stricmp(nickname, ini.get_value_string()))
			{
				break;
			}
			while (ini.read_value())
			{
				read(ini);
			}
			return 0;
		}
	}
	return 2;
}

static Vector ReadColor(INI_Reader& ini, unsigned int first)
{
	return Vector(static_cast<float>(ini.value_num(first)), static_cast<float>(ini.value_num(first + 1)),
		static_cast<float>(ini.value_num(first + 2)));
}

// -- StarPart --

int StarPart::load(const char* file, const char* nickname)
{
	return ReadSection(file, "star_glow", nickname, [this](INI_Reader& ini)
	{
		if (ini.is_value("shape"))
		{
			name = ini.get_value_string();
		}
		else if (ini.is_value("scale"))
		{
			radius = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("inner_color"))
		{
			innerColor = ReadColor(ini, 0);
		}
		else if (ini.is_value("outer_color"))
		{
			outerColor = ReadColor(ini, 0);
		}
		else if (ini.is_value("alpha"))
		{
			alpha = static_cast<float>(ini.value_num(0));
		}
	});
}

void StarPart::draw(const Vector& position, float size, const Vector& up, const Vector& right, float alpha)
{
	if (!shape)
	{
		return;
	}
	glEnable(GL_BLEND);
	if (textureAlpha)
	{
		glBlendFunc(D3DBLEND_SRCALPHA, D3DBLEND_INVSRCALPHA);
	}
	else
	{
		glBlendFunc(D3DBLEND_ONE, D3DBLEND_INVSRCCOLOR);
	}
	glBindTexture(shape->get_rp_handle(0));

	const Vector x = right * size * radius;
	const Vector y = up * size * radius;
	const Vector topLeft = position - x + y;
	const Vector topRight = position + x + y;
	const Vector bottomRight = position + x - y;
	const Vector bottomLeft = position - x - y;
	const Vector middle = (topLeft + topRight + bottomRight + bottomLeft) * 0.25f;
	const Vector top = (topLeft + topRight) * 0.5f;
	const Vector side = (bottomRight + topRight) * 0.5f;
	const Vector bottom = (bottomLeft + bottomRight) * 0.5f;
	const Vector other = (bottomLeft + topLeft) * 0.5f;

	const float u0 = shape->u0;
	const float u1 = shape->u1;
	const float uMiddle = (u0 + u1) * 0.5f;
	const float v0 = shape->v0;
	const float v1 = shape->v1;
	const float vMiddle = (v0 + v1) * 0.5f;

	glBegin(GL_TRIANGLE_FAN);
	glColor4f(innerColor.x, innerColor.y, innerColor.z, alpha);
	glTexCoord2f(uMiddle, vMiddle);
	glVertex3fv(middle);
	glColor4f(outerColor.x, outerColor.y, outerColor.z, alpha);
	glTexCoord2f(u0, v0);
	glVertex3fv(topLeft);
	glTexCoord2f(uMiddle, v0);
	glVertex3fv(top);
	glTexCoord2f(u1, v0);
	glVertex3fv(topRight);
	glTexCoord2f(u1, vMiddle);
	glVertex3fv(side);
	glTexCoord2f(u1, v1);
	glVertex3fv(bottomRight);
	glTexCoord2f(uMiddle, v1);
	glVertex3fv(bottom);
	glTexCoord2f(u0, v1);
	glVertex3fv(bottomLeft);
	glTexCoord2f(u0, vMiddle);
	glVertex3fv(other);
	glTexCoord2f(u0, v0);
	glVertex3fv(topLeft);
	glEnd();
}

// -- StarSpineKey --

void StarSpineKey::update(float hidden, float rise, float fall, float scale)
{
	updated = true;
	const float target = (1.0f - hidden) * scale;
	if (target > value)
	{
		value += rise;
		if (value > target)
		{
			value = target;
		}
	}
	else if (target < value)
	{
		value -= fall;
		if (value < target)
		{
			value = target;
		}
	}
	if (value < 0.0f)
	{
		value = 0.0f;
	}
	if (value > 1.0f)
	{
		value = 1.0f;
	}
}

void StarSpineKey::draw(const Vector& position, float size, const Vector& color, float alpha)
{
	glColor4f(color.x, color.y, color.z, spineAlpha * value * alpha);
	glTexCoord2f(u, v);
	glVertex3f(size * x + position.x, size * y + position.y, 0.0f);
}

// -- StarSpines --

StarSpines::StarSpines()
{
	for (int& diagonal : diagonals)
	{
		diagonal = 1;
	}
	innerColor.set(1.0f, 1.0f, 1.0f);
	color.set(1.0f, 1.0f, 1.0f);
	outerColor.set(1.0f, 1.0f, 1.0f);
	interiorRayTween = 1.0f;
	fadeIn = 0.25f;
	fadeOut = 0.25f;
	textureAlpha = false;
	shape = nullptr;
	detail = 0;
	shown = 0;
	interiorTween = 0.5f;
	radiusScale = 2.0f;
	count = 5;
	limits[0] = 8;
	limits[1] = 15;
	limits[2] = 25;
	limits[3] = 40;
	limits[4] = 60;
}

int StarSpines::load(const char* file, const char* nickname)
{
	const int result = ReadSection(file, "lens_glow", nickname, [this](INI_Reader& ini)
	{
		if (ini.is_value("shape"))
		{
			name = ini.get_value_string();
		}
		else if (ini.is_value("radius_scale"))
		{
			radiusScale = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("inner_color"))
		{
			innerColor = ReadColor(ini, 0);
		}
		else if (ini.is_value("outer_color"))
		{
			outerColor = ReadColor(ini, 0);
		}
		else if (ini.is_value("glow_fade_in_seconds"))
		{
			fadeIn = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("glow_fade_out_seconds"))
		{
			fadeOut = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("interior_tween"))
		{
			interiorTween = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("interior_ray_tween"))
		{
			interiorRayTween = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("max_LOD"))
		{
			count = static_cast<int>(ini.value_num(0));
		}
	});
	color = innerColor * static_cast<float>(1.0 - interiorTween) + outerColor * interiorTween;
	return result;
}

void StarSpines::build()
{
	ring[0].u = 0.5f;
	ring[0].v = 0.5f;
	ring[0].x = 0.0f;
	ring[0].y = 0.0f;
	for (int i = 1; i < 13; i++)
	{
		const double angle = (i - 1) * (PI / 6.0);
		const float c = static_cast<float>(cos(angle));
		const float s = static_cast<float>(sin(angle));
		ring[i].x = c;
		ring[i].y = -s;
		ring[i].u = static_cast<float>((c + 1.0) * 0.5);
		ring[i].v = static_cast<float>(0.5 - s * 0.5);
	}

	const float centre = 1.0f - interiorTween;
	const float outside = interiorTween;
	for (int j = 0; j < 12; j++)
	{
		inner[j].x = outside * ring[j + 1].x + centre * ring[0].x;
		inner[j].y = outside * ring[j + 1].y + centre * ring[0].y;
		inner[j].u = outside * ring[j + 1].u + centre * ring[0].u;
		inner[j].v = outside * ring[j + 1].v + centre * ring[0].v;
	}
}

// 1 when the ray from the camera through the point of the screen, as far as
// the star, is blocked; else 0.
static float HiddenAt(StarEffects::Star* star, ICamera* camera, const Vector& from, float distance, const Vector& point)
{
	Vector direction;
	camera->screen_to_point(direction, point.x, point.y);
	direction.normalize();
	const Vector to = from + direction * distance;
	return StarEffects_IsBlocked(star, from, to, camera) ? 1.0f : 0.0f;
}

// The detail by the star's flare size (less the levels the option SunEffect
// drops, at most max_LOD); the centre, then (above detail 2) every
// step2-th entry of the inner ring (its points drawn in by
// interiorRayTween) and (above 0) every step-th of the ring - each moved
// toward being hidden or not when its point is on the screen (within the
// glow's size, at least 50), else toward hidden; the rings scaled by half of
// one more than the centre's value (the ring, above detail 2, by the inner
// ring's entry). Then the entries skipped filled in: at detail 0 from the
// centre, else halving the steps, each between its neighbours (0.3 of the
// larger, 0.7 of the smaller); at detail 2 the inner ring from the ring and
// the centre.
void StarSpines::update_visibility(ICamera* camera, StarEffects::Star* star, float dt)
{
	const float rise = dt / fadeIn;
	const float fall = dt / fadeOut;
	const ViewRect* pane = camera->get_pane();
	const int width = pane->x1 - pane->x0 + 1;
	const int height = pane->y1 - pane->y0 + 1;
	const Vector point = star->screenPoint;
	const float flare = star->screenRadius;

	for (int i = 0; i < 12; i++)
	{
		ring[i].updated = false;
		inner[i].updated = false;
	}
	ring[12].updated = false;

	detail = 5;
	for (int level = 0; level < 5; level++)
	{
		if (limits[level] > flare)
		{
			detail = level;
			break;
		}
	}
	detail = detail < shown ? 0 : detail - shown;
	if (detail > count)
	{
		detail = count;
	}

	float glowSize = flare * radiusScale;
	if (glowSize < 50.0f)
	{
		glowSize = 50.0f;
	}
	const Vector from = camera->get_position();
	const float distance = (star->object->get_position() - from).magnitude();

	// Moves an entry toward whether the ray through its point is blocked.
	auto update_key = [&](StarSpineKey& key, const Vector& p, float scale)
	{
		if (p.x > -glowSize && width + glowSize > p.x && p.y > -glowSize && height + glowSize > p.y)
		{
			key.update(HiddenAt(star, camera, from, distance, p), rise, fall, scale);
		}
		else
		{
			key.update(1.0f, rise, fall, scale);
		}
	};

	Vector p = point;
	p.x += flare * ring[0].x;
	p.y += flare * ring[0].y;
	update_key(ring[0], p, 1.0f);

	int step = 14;
	int step2 = 14;
	switch (detail)
	{
	case 1:
		step = 4;
		break;
	case 2:
		step = 2;
		break;
	case 3:
		step = 2;
		step2 = 2;
		break;
	case 4:
		step = 1;
		step2 = 2;
		break;
	case 5:
		step = 1;
		step2 = 1;
		break;
	}

	if (detail > 2)
	{
		const float scale = static_cast<float>((ring[0].value + 1.0) * 0.5);
		for (int i = 0; i < 12; i += step2)
		{
			p = point;
			p.x += flare * inner[i].x * interiorRayTween;
			p.y += flare * inner[i].y * interiorRayTween;
			update_key(inner[i], p, scale);
		}
	}
	if (detail > 0)
	{
		float scale = static_cast<float>((ring[0].value + 1.0) * 0.5);
		for (int i = 1; i < 13; i += step)
		{
			p = point;
			p.x += flare * ring[i].x;
			p.y += flare * ring[i].y;
			if (detail > 2)
			{
				scale = static_cast<float>((inner[i - 1].value + 1.0) * 0.5);
			}
			update_key(ring[i], p, scale);
		}
	}

	// An entry between two neighbours: 0.3 of the larger, 0.7 of the smaller.
	auto between = [](float a, float b)
	{
		return static_cast<float>(a > b ? b * 0.7 + a * 0.3 : b * 0.3 + a * 0.7);
	};

	switch (detail)
	{
	case 0:
		for (int i = 1; i < 13; i++)
		{
			ring[i].value = ring[0].value;
		}
		break;
	case 1:
	case 2:
	case 3:
	case 4:
		while (step > 1)
		{
			const int half = step / 2;
			for (int i = 1; i < 13; i += step)
			{
				int next = i + step;
				if (next > 12)
				{
					next -= 12;
				}
				ring[i + half].value = between(ring[i].value, ring[next].value);
			}
			step = half;
		}
		if (detail == 2)
		{
			for (int j = 0; j < 12; j += 2)
			{
				inner[j].value = static_cast<float>((ring[j + 1].value + ring[0].value) * 0.5);
			}
		}
		if (detail > 2)
		{
			while (step2 > 1)
			{
				const int half = step2 / 2;
				for (int j = 0; j < 12; j += step2)
				{
					int next = j + step2;
					if (next > 11)
					{
						next -= 12;
					}
					inner[j + half].value = between(inner[j].value, inner[next].value);
				}
				step2 = half;
			}
		}
		break;
	}
}

void StarSpines::fade(float dt)
{
	const float rise = dt / fadeIn;
	const float fall = dt / fadeOut;
	for (StarSpineKey& key : ring)
	{
		key.update(1.0f, rise, fall, 1.0f);
	}
	for (StarSpineKey& key : inner)
	{
		key.update(1.0f, rise, fall, 1.0f);
	}
}

// Whether a value decides a segment's diagonal: 1 full, -1 empty, 0 neither.
static int DiagonalState(float value)
{
	if (value > 0.999f)
	{
		return 1;
	}
	if (value < 0.001f)
	{
		return -1;
	}
	return 0;
}

// The diagonal of a segment by its entries' values: the inner pair's (c, d),
// else the outer pair's (a, b) - a full or empty one decides; kept when
// neither does.
static void ChooseDiagonal(int& diagonal, float a, float b, float c, float d)
{
	int first = DiagonalState(c);
	int second = DiagonalState(d);
	if (first == second)
	{
		first = DiagonalState(a);
		second = DiagonalState(b);
		if (first == second)
		{
			return;
		}
	}
	if (first == 1)
	{
		diagonal = 0;
	}
	else if (first == -1)
	{
		diagonal = 1;
	}
	else if (second == 1)
	{
		diagonal = 1;
	}
	else
	{
		diagonal = 0;
	}
}

// The glow's shape (blended by its alpha when its texture has alpha, else
// added wholly; without blending while glowSolid is set) at its radius scale
// by the star's flare size. Below detail 3 a fan of the ring (the centre in
// the inner colour, the ring in the outer); else each segment between the
// rings as two triangles, their diagonal chosen by the entries' values, then
// a fan of the inner ring in the glow's colour.
void StarSpines::draw(StarEffects::Star* star, float alpha)
{
	if (!shape)
	{
		shape = StarEffects::Star::shapes.find_shape(name);
		textureAlpha = HasTextureAlpha(shape);
	}
	if (!shape)
	{
		return;
	}

	if (textureAlpha)
	{
		glBlendFunc(D3DBLEND_SRCALPHA, D3DBLEND_ONE);
	}
	else
	{
		glBlendFunc(D3DBLEND_ONE, D3DBLEND_ONE);
	}
	if (glowSolid)
	{
		glDisable(GL_BLEND);
	}

	const Vector point = star->screenPoint;
	const float size = radiusScale * star->screenRadius;
	glBindTexture(shape->get_rp_handle(0));
	if (detail < 3)
	{
		glBegin(GL_TRIANGLE_FAN);
		ring[0].draw(point, size, innerColor, alpha);
		for (int i = 1; i < glowRing; i++)
		{
			ring[i].draw(point, size, outerColor, alpha);
		}
		ring[1].draw(point, size, outerColor, alpha);
		glEnd();
	}
	else
	{
		glBegin(GL_TRIANGLES);
		for (int i = glowFirst; i < glowSegments; i++)
		{
			int next = i + 1;
			if (next > 11)
			{
				next -= 12;
			}
			int first = i + 1;
			if (first > 12)
			{
				first -= 12;
			}
			int second = i + 2;
			if (second > 12)
			{
				second -= 12;
			}
			ChooseDiagonal(diagonals[i], ring[first].value, ring[second].value, inner[i].value, inner[next].value);
			if (diagonals[i] == 0)
			{
				inner[next].draw(point, size, color, alpha);
				inner[i].draw(point, size, color, alpha);
				ring[first].draw(point, size, outerColor, alpha);
				inner[next].draw(point, size, color, alpha);
				ring[first].draw(point, size, outerColor, alpha);
				ring[second].draw(point, size, outerColor, alpha);
			}
			else
			{
				inner[next].draw(point, size, color, alpha);
				inner[i].draw(point, size, color, alpha);
				ring[second].draw(point, size, outerColor, alpha);
				inner[i].draw(point, size, color, alpha);
				ring[first].draw(point, size, outerColor, alpha);
				ring[second].draw(point, size, outerColor, alpha);
			}
		}
		glEnd();
		if (drawGlowCore)
		{
			glBindTexture(shape->get_rp_handle(0));
			glBegin(GL_TRIANGLE_FAN);
			ring[0].draw(point, size, innerColor, alpha);
			for (int j = 0; j < glowCore; j++)
			{
				inner[j].draw(point, size, color, alpha);
			}
			inner[0].draw(point, size, color, alpha);
			glEnd();
		}
	}
	if (glowSolid)
	{
		glEnable(GL_BLEND);
	}
}

// The centre's value; above detail 0 blended with the mean of the ring
// (below detail 3: 0.8 of the mean) or of both rings (0.9).
float StarSpines::get_value() const
{
	if (detail == 0)
	{
		return ring[0].value;
	}
	const float centre = ring[0].value;
	float sum = 0.0f;
	for (int i = 1; i < 13; i++)
	{
		sum += ring[i].value;
	}
	if (detail < 3)
	{
		return static_cast<float>((sum / 12.0) * 0.8 + centre * 0.2);
	}
	for (int j = 0; j < 12; j++)
	{
		sum += inner[j].value;
	}
	return static_cast<float>((sum / 24.0) * 0.9 + centre * 0.1);
}

// -- StarLensFlare --

StarLensFlare::~StarLensFlare()
{
	for (StarFlareBead* bead : beads)
	{
		delete bead;
	}
}

int StarLensFlare::load(const char* file, const char* nickname)
{
	return ReadSection(file, "lens_flare", nickname, [this](INI_Reader& ini)
	{
		if (ini.is_value("bead"))
		{
			StarFlareBead* bead = new StarFlareBead;
			bead->position = ini.get_value_float(0);
			bead->size = ini.get_value_float(1);
			bead->r = ini.get_value_float(2);
			bead->g = ini.get_value_float(3);
			bead->b = ini.get_value_float(4);
			bead->a = ini.get_value_float(5);
			beads.push_back(bead);
		}
		else if (ini.is_value("min_radius"))
		{
			minSize = ini.get_value_float(0);
		}
		else if (ini.is_value("max_radius"))
		{
			maxSize = ini.get_value_float(0);
		}
		else if (ini.is_value("shape"))
		{
			name = ini.get_value_string();
		}
	});
}

// Each bead its shape's quad in its colour, three times as far along the line
// from the star's point through the screen's centre as its position, sized
// by the star's size (kept within the flare's limits), its visibility and the
// alpha; faded while the star is within a tenth of the screen's width of the
// centre.
void StarLensFlare::draw(ICamera* camera, StarEffects::Star* star, float alpha)
{
	if (!shape)
	{
		shape = StarEffects::Star::shapes.find_shape(name);
	}
	const ViewRect* pane = camera->get_pane();
	const Vector point = star->screenPoint;
	const Vector middle(static_cast<float>((pane->x0 + pane->x1) * 0.5), static_cast<float>((pane->y0 + pane->y1) * 0.5), 0.0f);
	const float visible = static_cast<float>(1.0 - (1.0 - star->visibility) * (1.0 - star->visibility));
	float size = star->screenRadius;
	if (size > maxSize)
	{
		size = maxSize;
	}
	else if (size < minSize)
	{
		size = minSize;
	}
	const int width = pane->x1 - pane->x0;
	const float scale = size * visible * alpha;
	const Vector d = middle - point;
	const float radius = static_cast<float>(width * 0.1);
	const float limit = radius * radius;
	const float distance = d.magnitude_squared();
	float fade = 1.0f;
	if (distance < limit)
	{
		fade = distance / limit;
	}
	const Vector axis = d * 3.0f;
	if (!shape)
	{
		return;
	}

	glBindTexture(shape->get_rp_handle(0));
	glBegin(GL_QUADS);
	for (const StarFlareBead* bead : beads)
	{
		glColor4f(bead->r, bead->g, bead->b, fade * bead->a);
		const Vector center = point + axis * bead->position;
		const float h = scale * bead->size;
		glTexCoord2f(0.0f, 0.0f);
		glVertex3f(center.x - h, center.y - h, 0.0f);
		glTexCoord2f(1.0f, 0.0f);
		glVertex3f(center.x + h, center.y - h, 0.0f);
		glTexCoord2f(1.0f, 1.0f);
		glVertex3f(center.x + h, center.y + h, 0.0f);
		glTexCoord2f(0.0f, 1.0f);
		glVertex3f(center.x - h, center.y + h, 0.0f);
	}
	glEnd();
}

// -- StarSpineSet --

// The spines spread evenly around the circle in the order read; then (found
// or not) each spine's length and width by the radius scale.
int StarSpineSet::load(const char* file, const char* nickname)
{
	float radiusScale = 1.0f;
	const int result = ReadSection(file, "spines", nickname, [&](INI_Reader& ini)
	{
		if (ini.is_value("radius_scale"))
		{
			radiusScale = ini.get_value_float(0);
		}
		else if (ini.is_value("shape"))
		{
			name = ini.get_value_string(0);
		}
		else if (ini.is_value("min_radius"))
		{
			minSize = ini.get_value_float(0);
		}
		else if (ini.is_value("max_radius"))
		{
			maxSize = ini.get_value_float(0);
		}
		else if (ini.is_value("spine"))
		{
			StarSpine spine;
			spine.x = 0.0f;
			spine.y = 0.0f;
			spine.length = ini.get_value_float(0);
			spine.width = ini.get_value_float(1);
			spine.innerColor = ReadColor(ini, 2);
			spine.outerColor = ReadColor(ini, 5);
			spine.alpha = ini.get_value_float(8);
			spines.push_back(spine);
		}
	});

	if (result == 0)
	{
		float angle = 0.0f;
		const int count = static_cast<int>(spines.size());
		const float step = 2.0f * PI / count;
		for (int i = 0; i < count; i++)
		{
			spines[i].x = cosf(angle);
			spines[i].y = sinf(angle);
			angle += step;
		}
	}

	for (StarSpine& spine : spines)
	{
		spine.length *= radiusScale;
		spine.width *= radiusScale;
	}
	return result;
}

// Added: the size the star's flare size within min_radius - max_radius; each
// spine three quads from the star's point on the screen along its direction,
// its length and half its width by the size - from the star to the glow's
// inner ring, to half way from there to the glow's radius, and to the
// spine's end. The texture across the shape, the colour from the inner to
// the outer one by the fraction of the length; the alpha 0 at the star, the
// spine's value blended with the star's visibility by spineBlend, by the
// spine's alpha and the alpha given - at the inner ring by the glow's centre
// as well.
void StarSpineSet::draw(StarEffects::Star* star, float alpha)
{
	glBlendFunc(D3DBLEND_SRCALPHA, D3DBLEND_ONE);
	if (!shape)
	{
		shape = StarEffects::Star::shapes.find_shape(name);
	}
	if (!shape)
	{
		return;
	}

	float size = star->screenRadius;
	if (size > maxSize)
	{
		size = maxSize;
	}
	else if (size < minSize)
	{
		size = minSize;
	}
	const Vector point = star->screenPoint;
	const StarSpines* glow = star->spines;
	const float tween = glow->interiorTween;
	const float inner = tween * glow->radiusScale * size;
	const float outer = static_cast<float>((tween + 1.0) * (size * glow->radiusScale) * 0.5);
	const float centre = glow->ring[0].value;
	const int count = static_cast<int>(spines.size());

	glBindTexture(shape->get_rp_handle(0));
	glBegin(GL_QUADS);
	for (int s = 0; s < count; s++)
	{
		const StarSpine& spine = spines[s];
		const float length = size * spine.length;
		const float width = static_cast<float>(size * spine.width * 0.5);
		const float x = spine.x;
		const float y = spine.y;

		// A point 'along' the spine and 'across' it from the star's.
		auto corner = [&](float along, float across)
		{
			return Vector(point.x + along * x + across * y, point.y + across * x - along * y, 0.0f);
		};

		const Vector p0 = corner(0.0f, -width);
		const Vector p1 = corner(inner, -width);
		const Vector p2 = corner(outer, -width);
		const Vector p3 = corner(length, -width);
		const Vector p4 = corner(0.0f, width);
		const Vector p5 = corner(inner, width);
		const Vector p6 = corner(outer, width);
		const Vector p7 = corner(length, width);

		const float t1 = inner / length;
		const float t2 = outer / length;
		const float spineValue = get_spine_value(s, count, star);
		const float value = static_cast<float>(((1.0 - spineBlend) * star->visibility + spineValue * spineBlend) * spine.alpha * alpha);
		const float u1 = shape->u0 * (1.0f - t1) + shape->u1 * t1;
		const float u2 = shape->u0 * (1.0f - t2) + shape->u1 * t2;
		const Vector c1 = (1.0f - t1) * spine.innerColor + t1 * spine.outerColor;
		const Vector c2 = (1.0f - t2) * spine.innerColor + t2 * spine.outerColor;

		glTexCoord2f(shape->u0, shape->v0);
		glColor4f(spine.innerColor.x, spine.innerColor.y, spine.innerColor.z, 0.0f);
		glVertex3fv(p0);
		glTexCoord2f(u1, shape->v0);
		glColor4f(c1.x, c1.y, c1.z, value * centre);
		glVertex3fv(p1);
		glTexCoord2f(u1, shape->v1);
		glColor4f(c1.x, c1.y, c1.z, value * centre);
		glVertex3fv(p5);
		glTexCoord2f(shape->u0, shape->v1);
		glColor4f(spine.innerColor.x, spine.innerColor.y, spine.innerColor.z, 0.0f);
		glVertex3fv(p4);

		glTexCoord2f(u1, shape->v0);
		glColor4f(c1.x, c1.y, c1.z, value * centre);
		glVertex3fv(p1);
		glTexCoord2f(u2, shape->v0);
		glColor4f(c2.x, c2.y, c2.z, value);
		glVertex3fv(p2);
		glTexCoord2f(u2, shape->v1);
		glColor4f(c2.x, c2.y, c2.z, value);
		glVertex3fv(p6);
		glTexCoord2f(u1, shape->v1);
		glColor4f(c1.x, c1.y, c1.z, value * centre);
		glVertex3fv(p5);

		glTexCoord2f(u2, shape->v0);
		glColor4f(c2.x, c2.y, c2.z, value);
		glVertex3fv(p2);
		glTexCoord2f(shape->u1, shape->v0);
		glColor4f(spine.outerColor.x, spine.outerColor.y, spine.outerColor.z, value);
		glVertex3fv(p3);
		glTexCoord2f(shape->u1, shape->v1);
		glColor4f(spine.outerColor.x, spine.outerColor.y, spine.outerColor.z, value);
		glVertex3fv(p7);
		glTexCoord2f(u2, shape->v1);
		glColor4f(c2.x, c2.y, c2.z, value);
		glVertex3fv(p6);
	}
	glEnd();
}

// By the number of spines: 12 - the spine's ring entry, averaged with the
// inner ring's above detail 2; 4 / 6 - around k (3 / 2 ring entries a spine)
// the ring's (1, 2, 1) over k .. k + 2, above detail 2 with the inner ring's
// (1, 3, 1) over k - 1 .. k + 1, by their weights; 2 - around k (6 a spine)
// the ring's (1, 2, 4, 2, 1), with the inner ring's (1, 3, 6, 3, 1) over
// k - 2 .. k + 2; any other number 0.
float StarSpineSet::get_spine_value(int index, int count, StarEffects::Star* star) const
{
	const StarSpines* glow = star->spines;
	float value = 0.0f;
	int weight;
	switch (count)
	{
	case 12:
	{
		int k = index + 1;
		if (k > 12)
		{
			k -= 12;
		}
		value = glow->ring[k].value;
		weight = 1;
		if (glow->detail > 2)
		{
			value += glow->inner[index].value;
			weight = 2;
		}
		value /= weight;
		break;
	}
	case 4:
	case 6:
	{
		const int k = count == 6 ? index * 2 : index * 3;
		const int a0 = (k + 11) % 12 + 1;
		int a1 = k + 1;
		if (a1 > 12)
		{
			a1 -= 12;
		}
		int a2 = k + 2;
		if (a2 > 12)
		{
			a2 -= 12;
		}
		value = static_cast<float>(glow->ring[a1].value * 2.0);
		value += glow->ring[a0].value;
		value += glow->ring[a2].value;
		weight = 4;
		if (glow->detail > 2)
		{
			int b0 = k - 1;
			if (b0 < 0)
			{
				b0 += 12;
			}
			int b2 = k + 1;
			if (b2 > 11)
			{
				b2 -= 12;
			}
			value += glow->inner[b0].value;
			value += static_cast<float>(glow->inner[k].value * 3.0);
			value += glow->inner[b2].value;
			weight = 9;
		}
		value /= weight;
		break;
	}
	case 2:
	{
		const int k = index * 6;
		int a0 = k - 1;
		if (a0 < 1)
		{
			a0 += 12;
		}
		int a2 = k + 1;
		if (a2 > 12)
		{
			a2 -= 12;
		}
		int a3 = k + 2;
		if (a3 > 12)
		{
			a3 -= 12;
		}
		value = glow->ring[a0].value;
		value += static_cast<float>(glow->ring[(k + 11) % 12 + 1].value * 2.0);
		value += static_cast<float>(glow->ring[a2].value * 4.0);
		value += static_cast<float>(glow->ring[a3].value * 2.0);
		value += glow->ring[k + 3].value;
		weight = 10;
		if (glow->detail > 2)
		{
			int b0 = k - 2;
			if (b0 < 0)
			{
				b0 += 12;
			}
			int b1 = k - 1;
			if (b1 < 0)
			{
				b1 += 12;
			}
			int b3 = k + 1;
			if (b3 > 11)
			{
				b3 -= 12;
			}
			int b4 = k + 2;
			if (b4 > 11)
			{
				b4 -= 12;
			}
			value += glow->inner[b0].value;
			value += static_cast<float>(glow->inner[b1].value * 3.0);
			value += static_cast<float>(glow->inner[k].value * 6.0);
			value += static_cast<float>(glow->inner[b3].value * 3.0);
			value += glow->inner[b4].value;
			weight = 24;
		}
		value /= weight;
		break;
	}
	}
	return value;
}

// -- StarEffects::Star --

// The option SunEffect: the stars' detail (the option by 4 / 3, at most 1)
// and each star's spines shown: from all of them (detail 0) to none.
static void StarEffects_SetDetail(float value)
{
	float detail = static_cast<float>(value * 1.33333);
	if (detail > 1.0)
	{
		detail = 1.0f;
	}
	sunDetail = detail;
	for (StarEffects::Star* star : stars)
	{
		star->spines->set_detail(detail);
	}
}

namespace
{
	PerfOptions::Registrar sunEffectOption(new PerfOptions::CallbackClass("SunEffect", StarEffects_SetDetail), 1482);
}

StarEffects::Star::Star(Solar* solar) : object(solar)
{
	scale = 1000.0f;
	spines = new StarSpines;
	lensFlare = new StarLensFlare;
	spineSet = new StarSpineSet;
	intensityFadeIn = 1.0f;
	intensityFadeOut = 1.0f;
	occlusionFadeIn = 2.0f;
	occlusionFadeOut = 2.0f;
	unknown30 = 3.14159265f;
	glowPart = new StarPart;
	centerPart = nullptr;
	glowHidden = 0.0f;
	alpha = 0.0f;
	visibility = 1.0f;
	spines->set_detail(sunDetail);
}

StarEffects::Star::~Star()
{
	delete glowPart;
	glowPart = nullptr;
	delete centerPart;
	centerPart = nullptr;
	delete spines;
	spines = nullptr;
	delete lensFlare;
	lensFlare = nullptr;
	delete spineSet;
	spineSet = nullptr;
}

void StarEffects_LoadShapes()
{
	char path[MAX_PATH];
	GetFileSysPath(path, "solar\\StarArch.ini", DALib::Data);
	if (DALib::Pipeline)
	{
		// 32-bit textures allowed meanwhile.
		U32 allow;
		DALib::Pipeline->get_pipeline_state(RP_TEXTURE_ALLOW_32BIT, &allow);
		DALib::Pipeline->set_pipeline_state(RP_TEXTURE_ALLOW_32BIT, TRUE);
		StarEffects::Star::shapes.load(path, nullptr);
		DALib::Pipeline->set_pipeline_state(RP_TEXTURE_ALLOW_32BIT, allow);
	}
}

void StarEffects_UnloadShapes()
{
	StarEffects::Star::shapes.unload();
}

// The [star] of that nickname: radius (the scale), star_glow (its part),
// star_center (a second part, kept only if found), lens_flare, lens_glow
// (the glow), spines - the first found of each - and the fade times, none 0;
// then (found or not) the glow's rings built.
int StarEffects::Star::load(const char* file, const char* name)
{
	bool lensFlareFound = false;
	bool lensGlowFound = false;
	bool spinesFound = false;
	bool starGlowFound = false;
	const int result = ReadSection(file, "star", name, [&](INI_Reader& ini)
	{
		if (ini.is_value("radius"))
		{
			scale = static_cast<float>(ini.value_num(0));
		}
		else if (!starGlowFound && ini.is_value("star_glow"))
		{
			starGlowFound = !glowPart->load(file, ini.get_value_string());
		}
		else if (ini.is_value("star_center"))
		{
			delete centerPart;
			centerPart = new StarPart;
			if (centerPart->load(file, ini.get_value_string()))
			{
				delete centerPart;
				centerPart = nullptr;
			}
		}
		else if (!lensFlareFound && ini.is_value("lens_flare"))
		{
			lensFlareFound = !lensFlare->load(file, ini.get_value_string());
		}
		else if (!lensGlowFound && ini.is_value("lens_glow"))
		{
			lensGlowFound = !spines->load(file, ini.get_value_string());
		}
		else if (!spinesFound && ini.is_value("spines"))
		{
			spinesFound = !spineSet->load(file, ini.get_value_string());
		}
		else if (ini.is_value("intensity_fade_in"))
		{
			intensityFadeIn = static_cast<float>(ini.value_num(0));
			if (intensityFadeIn == 0.0)
			{
				intensityFadeIn = 1e-7f;
			}
		}
		else if (ini.is_value("intensity_fade_out"))
		{
			intensityFadeOut = static_cast<float>(ini.value_num(0));
			if (intensityFadeOut == 0.0)
			{
				intensityFadeOut = 1e-7f;
			}
		}
		else if (ini.is_value("zone_occlusion_fade_in"))
		{
			occlusionFadeIn = static_cast<float>(ini.value_num(0));
			if (occlusionFadeIn == 0.0)
			{
				occlusionFadeIn = 1e-7f;
			}
		}
		else if (ini.is_value("zone_occlusion_fade_out"))
		{
			occlusionFadeOut = static_cast<float>(ini.value_num(0));
			if (occlusionFadeOut == 0.0)
			{
				occlusionFadeOut = 1e-7f;
			}
		}
	});
	spines->build();
	return result;
}

// A part's shape looked up by its name, with whether its texture is
// compressed or has alpha.
static void FindPartShape(StarPart* part)
{
	part->shape = StarEffects::Star::shapes.find_shape(part->name);
	part->textureAlpha = HasTextureAlpha(part->shape);
}

// The frame's time kept; the visibility moved toward 1 less the glow's
// hidden part - up over intensity_fade_in seconds, down over
// intensity_fade_out; each part's shape looked up once.
void StarEffects::Star::update(float dt)
{
	frameTime = dt;
	const float target = 1.0f - glowHidden;
	if (target > visibility)
	{
		visibility += dt / intensityFadeIn;
		if (visibility > target)
		{
			visibility = target;
		}
	}
	else if (target < visibility)
	{
		visibility -= dt / intensityFadeOut;
		if (visibility < target)
		{
			visibility = target;
		}
	}

	if (!glowPart->shape)
	{
		FindPartShape(glowPart);
	}
	if (centerPart && !centerPart->shape)
	{
		FindPartShape(centerPart);
	}
}

// Without culling, depth test or depth writes, the far clip out to the
// cameras' largest meanwhile: the glow part, alpha as given; the centre part
// (if any) at the same size, alpha squared.
void StarEffects::Star::draw_parts(ICamera* camera, float alpha, float size)
{
	if (!drawParts)
	{
		return;
	}
	glDisable(GL_CULL_FACE);
	glDisable(GL_DEPTH_TEST);
	glDepthMask(0);
	const float znear = camera->get_znear();
	const float zfar = camera->get_zfar();
	EngineCamera* engineCamera = static_cast<EngineCamera*>(camera);
	engineCamera->set_clip(znear, cameraMaxZFar);
	glCamera(camera);

	const Vector position = object->get_position();
	Vector view = position - camera->get_position();
	view.normalize();
	Vector right = cross_product(view, camera->get_orientation().get_j());
	right.normalize();
	const Vector up = cross_product(right, view);
	const float partSize = scale * size;
	glowPart->draw(position, partSize, up, right, alpha);
	if (centerPart)
	{
		centerPart->draw(position, partSize, up, right, alpha * alpha);
	}

	engineCamera->set_clip(znear, zfar);
	glCamera(camera);
	glDepthMask(1);
	glEnable(GL_DEPTH_TEST);
	glEnable(GL_CULL_FACE);
}

void StarEffects::Star::draw(ICamera* camera)
{
	draw_parts(camera, 1.0f, 1.0f);
}

// 1 when the star is hidden: the player's ship in a trade lane, or a
// nebula's or asteroid field's zone between the camera and the star.
float StarEffects::Star::get_occlusion(ICamera* camera)
{
	GameObject* player = Space_GetPlayer();
	if (player)
	{
		bool inLane;
		player->is_using_tradelane(&inLane);
		if (inLane)
		{
			return 1.0f;
		}
	}

	const Vector from = camera->get_position();
	const Vector to = object->get_position();
	Vector point;
	for (INebula* nebula : StarSys_GetNebulae())
	{
		if (nebula->get_zone()->intersect(from, to, point))
		{
			return 1.0f;
		}
	}
	for (AsteroidField* field : Asteroid_GetFields())
	{
		if (field->zone->intersect(from, to, point))
		{
			return 1.0f;
		}
	}
	return 0.0f;
}

// With the effects options and the SunEffect detail: the star's occlusion
// fade moved toward its occlusion (in over the zone's fade in, out over its
// fade out) and, while the star is not wholly hidden, its place in the view
// and on the screen (its depth at least 0.1), its flare size and the glow's
// hidden part. Off the screen the glow fades. On it, in a 2D pane: the glow
// and the longest spine tested against the screen - the glow's visibility
// worked out, or its entries faded (at the frame's time while the spines are
// in view, else at a fixed 5 a second, and then nothing drawn); then the
// spines and the glow drawn, blended, without culling or depth. The alpha
// given is not used.
void StarEffects::Star::draw_first(ICamera* camera, float)
{
	if (!GetConfigOption(0x25) || !GetConfigOption(0x24) || !GetConfigOption(0x28))
	{
		return;
	}
	if (sunDetail <= 0.0f)
	{
		return;
	}

	const float occlusion = get_occlusion(camera);
	if (occlusion > alpha)
	{
		alpha += frameTime / occlusionFadeOut;
		if (alpha > occlusion)
		{
			alpha = occlusion;
		}
	}
	else if (occlusion < alpha)
	{
		alpha -= frameTime / occlusionFadeIn;
		if (alpha < occlusion)
		{
			alpha = occlusion;
		}
	}
	if (alpha >= 1.0f)
	{
		return;
	}

	const Vector position = object->get_position();
	rayTests = 0;
	viewPosition = camera->get_inverse_transform() * position;
	glowHidden = 1.0f - spines->get_value();
	if (!camera->point_to_screen(screenPoint.x, screenPoint.y, screenDepth, position))
	{
		if (glowHidden < 1.0f)
		{
			spines->fade(frameTime);
		}
		return;
	}

	screenPoint.z = 0.0f;
	if (screenDepth < 0.1f)
	{
		screenDepth = 0.1f;
	}
	screenRadius = camera->get_hpc() * camera->get_znear() * (scale / screenDepth);
	const ViewRect* pane = camera->get_pane();
	const int width = pane->x1 - pane->x0 + 1;
	const int height = pane->y1 - pane->y0 + 1;
	if (viewPosition.z >= 0.0f)
	{
		return;
	}
	glOrtho(static_cast<float>(pane->x0), static_cast<float>(pane->x1), static_cast<float>(pane->y1), static_cast<float>(pane->y0), -1.0f, 0.0f);

	const Vector point = screenPoint;
	auto on_screen = [&](float margin)
	{
		return point.x > -margin && width + margin > point.x && point.y > -margin && height + margin > point.y;
	};

	float glowSize = spines->radiusScale * screenRadius * 2.0f;
	if (glowSize < 50.0f)
	{
		glowSize = 50.0f;
	}
	const bool glowVisible = on_screen(glowSize);

	float spineSize = 0.0f;
	for (const StarSpine& spine : spineSet->spines)
	{
		spineSize = (std::max)(spineSize, spine.length);
	}
	spineSize *= screenRadius;
	const bool spinesVisible = on_screen(spineSize);

	if (!spinesVisible && !glowVisible)
	{
		if (glowHidden < 1.0f)
		{
			spines->fade(5.0f);
		}
		return;
	}
	if (glowVisible)
	{
		spines->update_visibility(camera, this, frameTime);
	}
	else if (glowHidden < 1.0f)
	{
		spines->fade(frameTime);
	}

	glEnable(GL_BLEND);
	glDisable(GL_CULL_FACE);
	glDisable(GL_DEPTH_TEST);
	if (spinesVisible && drawSpines)
	{
		spineSet->draw(this, 1.0f - alpha);
	}
	if (glowVisible && drawGlow)
	{
		spines->draw(this, 1.0f - alpha);
	}
	glEnable(GL_DEPTH_TEST);
	glEnable(GL_CULL_FACE);
	glDisable(GL_BLEND);
	glCamera(camera);
}

// With the SunEffect detail, at the alpha left by the star's occlusion fade,
// while it can be seen and is in front of the camera: the lens flare over
// the camera's pane (2D, added, without culling or depth test).
void StarEffects::Star::draw_second(ICamera* camera, float alpha)
{
	if (sunDetail <= 0.0f)
	{
		return;
	}
	alpha *= 1.0f - this->alpha;
	if (alpha * visibility > 0.0f && viewPosition.z < 0.0f)
	{
		glEnable(GL_BLEND);
		glBlendFunc(D3DBLEND_SRCALPHA, D3DBLEND_ONE);
		glDisable(GL_CULL_FACE);
		glDisable(GL_DEPTH_TEST);
		const ViewRect* pane = camera->get_pane();
		glOrtho(static_cast<float>(pane->x0), static_cast<float>(pane->x1), static_cast<float>(pane->y1), static_cast<float>(pane->y0), -1.0f, 0.0f);
		if (drawLensFlare)
		{
			lensFlare->draw(camera, this, alpha);
		}
		glEnable(GL_DEPTH_TEST);
		glEnable(GL_CULL_FACE);
		glDisable(GL_BLEND);
		glCamera(camera);
	}
}

Vector StarEffects::Star::get_center()
{
	return object->get_position();
}

// The larger of its two parts' radii, by its scale.
float StarEffects::Star::get_radius()
{
	const float other = centerPart ? centerPart->radius : 0.0f;
	return (std::max)(other, glowPart->radius) * scale;
}
