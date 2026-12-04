#pragma once

#ifndef LANCER_SPACE_SPACETERRAINRENDERCOMP_H
#define LANCER_SPACE_SPACETERRAINRENDERCOMP_H

#include <Common/Exclusion.h>
#include <Common/Universe.h>
#include <x86math/3dMath.h>

#include "cmn/ShapeDB.h"

/*
 * space/SpaceTerrainRenderComp.h
 *
 * The terrain of space that is drawn rather than simulated: the bands of
 * pieces and the billboard rocks of the asteroid fields
 * (space/CliAsteroid.h's AsteroidField has them), the clouds of the planets'
 * rings and of the nebulae (a number of puffs scattered around the cloud)
 * and the nebulae's lightning.
 */

class INI_Reader;
struct CloudPuff;
struct FieldPiece;
struct GroupCell;
struct ICamera;
struct Shape;

// Whether a texture has alpha (compressed ones count): asked once, kept in
// the reference.
bool TextureHasAlpha(TextureRef* texture);

// A group of an asteroid field's pieces, numbered from first on: the
// field's band (the [Band] block).
struct PieceGroup
{
	PieceGroup();
	~PieceGroup();

	// The [Band] block.
	void load(INI_Reader& ini, ShapeMap& shapes);

	// The band's cells and pieces made (the zone set).
	void build();

	Vector get_piece_pos(int piece);
	float get_piece_radius(int piece);

	// The field's lighting times the colour shift.
	void set_lighting(const Vector& diffuse, const Vector& ambient);
	void set_color(const Vector& color);

	// The zone's colour from the system's ambient light and the lights near it.
	void light_zone();

	void update(const Vector& camera);

	// A piece drawn (the position is not used).
	void draw_piece(const Vector& camera, int piece);

	Shape* shape;					// shape
	const Universe::IZone* zone;	// the field's (or its ExclusionBand block's)
	float ambientIntensity;			// ambient_intensity (1)
	Vector diffuse;					// (1, 1, 1; set_lighting: the field's times the colour shift, at most 1)
	Vector ambient;					// (1, 1, 1; set_lighting: the field's times the colour shift, at most 1)
	Vector colorShift;				// color_shift (1, 1, 1)
	Vector color;					// the field's colour / 255
	GroupCell* cells;
	float textureAspect;			// texture_aspect times 1.15 (1)
	int cellCount;
	float height;					// height (1000)
	int vertIncrease;				// vert_increase, at least 1 (1)
	int cullMode;					// cull_mode
	float nearFraction;				// the field's near fraction for the further groups (1)
	int count;						// its pieces (render_parts, at least 1)
	int first;						// the number of its first piece
	FieldPiece* pieces;
	float fadeNearOut;				// "fade" 0: nearer than this not shown, times the height on build (1500)
	float fadeNearIn;				// "fade" 1: shown in full from here on, times the height (2500)
	float fadeFarIn;				// "fade" 2: shown in full up to here, times the height (100000)
	float fadeFarOut;				// "fade" 3: not shown beyond this, times the height (130000)
	bool offsetPercent;				// the offset a share (offset_percent) or a distance (offset_dist)
	float offset;					// offset_dist / offset_percent
	bool lit;						// light_zone has lit the cells
	int unlitFrames;				// the updates while not lit (light_zone from the second on)
};

// A billboard rock.
struct BillboardRock
{
	Vector position;
	float size;						// half of minSize - maxSize
	float alpha;					// its fade, 0 - 1 (the vertex alpha; below 0.02 not drawn)
	bool shown;						// placed where the zone and the exclusion zones allow it (true)
	bool flips[4];					// each at random
	float share;					// its index / the count
};

// An asteroid field's billboard rocks.
struct AsteroidBillboards
{
	AsteroidBillboards() : upAxis(0.0f, 1.0f, 0.0f), maxSuns(4), diffuse(1.0f, 1.0f, 1.0f), ambient(1.0f, 1.0f, 1.0f),
		colorShift(1.0f, 1.0f, 1.0f)
	{
		sphereRadius = 2500.0f;
		startDist = 1500.0f;
		sphereDistance = 4000.0f;
		rocks = nullptr;
		count = 100;
		rockCount = 100;
		zone = nullptr;
		fieldShare = 1.0f;
		shape = nullptr;
		minSize = 500.0f;
		maxSize = 100.0f;
		fadeDistance = 700.0f;
		fadePercent = 0.3f;
		maximum = 2000.0f;
		minimum = 1500.0f;
		ambientIntensity = 1.0f;
		density = 1.0f;
		distanceScale = 1.0f;
		loaded = false;
	}

	~AsteroidBillboards()
	{
		delete[] rocks;
	}

	// The rocks made again.
	void build();

	void draw(ICamera* camera, Exclusion::AsteroidExclusionZoneMgr* exclusions, int excludeType);
	void load(INI_Reader& ini, ShapeMap& shapes);
	void set_lighting(const Vector& diffuse, const Vector& ambient);
	void set_range(float a, float b);
	void set_intensity(float intensity);

	// The position within reach of the zone.
	bool in_range(const Vector& position);

	void light_corners(const Vector& position, const Vector& normal, const Vector& axisB, const Vector& axisA,
		Vector& center, Vector& colorA, Vector& colorNegA, Vector& colorB, Vector& colorNegB);
	void draw_rock(BillboardRock* rock, const Vector& right, const Vector& up, const Vector& color, const Vector& centerColor);

	float sphereRadius;				// the radius of the sphere the rocks lie in (from start_dist seen at the view angle; 2500)
	float sphereDistance;			// how far ahead of the camera the sphere's centre lies (4000)
	float startDist;				// start_dist (1500)
	BillboardRock* rocks;
	int count;						// count (100)
	int rockCount;					// count by the density (100)
	const Universe::IZone* zone;	// null: everywhere
	float fieldShare;				// the share of the rocks shown outside exclusion zones: the field's own count over the count raised to the exclusion zones' (1)
	Shape* shape;					// shape (null when not a texture)
	float minSize;					// size: the smaller (500)
	float maxSize;					// (100)
	float fadeDistance;				// sphereRadius by fade_dist_percent: the band at the sphere's edge the rocks fade in (700)
	float fadePercent;				// fade_dist_percent: 0 - 1 (0.3)
	Vector upAxis;					// the rocks' second axis, kept square to the view (0, 1, 0)
	float maximum;					// (2000)
	float minimum;					// (1500)
	int maxSuns;					// the suns light_corners takes, at most (4)
	Vector diffuse;					// set_lighting: the field's times the ambient intensity, at most 1
	Vector ambient;					// set_lighting: the field's, at most 1
	Vector colorShift;				// color_shift
	float ambientIntensity;			// ambient_intensity (1)
	float density;					// set_intensity: from a quarter to all (1)
	float distanceScale;			// set_intensity: the start distance's scale, from 0.75 to 1 (1)
	bool loaded;					// load has run (build makes no rocks without it)
};

// The clouds of a planet ring's [Clouds] block or of a nebula.
struct RingClouds
{
	RingClouds();
	~RingClouds();

	// The [Clouds] block (the owner's shapes).
	void load(INI_Reader& ini, ShapeMap& shapes);

	// The puffs made again (when loaded).
	void build();

	void release_puffs();

	// The puffs moved on for the fog amount (exclusions: a nebula's exclusion
	// zones; a ring passes none).
	void update(ICamera* camera, float dt, float fogAmount, Exclusion::NebulaExclusionZoneMgr* exclusions);

	void place_puffs(Exclusion::NebulaExclusionZoneMgr* exclusions);
	void draw(ICamera* camera, Exclusion::NebulaExclusionZoneMgr* exclusions);
	void set_intensity(float intensity);
	void apply_intensity(float intensity);

	// The puffs let go, none loaded.
	void unload()
	{
		if (loaded)
		{
			release_puffs();
			puffCount = 0;
			loaded = false;
		}
	}

	CloudPuff** puffs;
	int puffCount;					// the puffs at full density (puff_count)
	float density;					// (1)
	int count;						// the puffs made: puffCount * density
	int showCount;					// the puffs to show for the fog amount (count at full fog)
	int shownCount;					// the puffs shown (update; draw draws nothing without any)
	Shape* lightningShapes[4];		// lightning_shape
	Shape* puffShapes[8];			// puff_shape, at most eight
	float weights[8];				// the shapes' weights (puff_weights; 1 each, then a sum of 1)
	int shapeCount;
	Vector upAxis;					// the quads' up, kept square to the view's direction ((1, 1, 0) normalised)
	Vector colors[2];				// a puff's colour lies between these two (puff_colora / puff_colorb / 255)
	Vector lightningColor;			// lightning_color / 255
	float lightningGap;				// lightning_gap (a puff's wait: times a random -0.8 .. -1.5)
	float lightningDuration;		// lightning_duration (above 0: the puffs flash)
	float lightningSize;			// lightning_size (1)
	float puffRadius;				// puff_radius (50)
	float radiusScale;				// (1)
	float puffDrift;				// puff_drift: a puff drifts toward a random place within it
	float puffMaxAlpha;				// puff_max_alpha (0.75)
	float centerDistance;			// how far ahead of the camera the cloud's centre lies (edgeDistance + the spread)
	float edgeDistance;				// how far ahead of the camera the spread's sphere begins (from near_fade_distance seen at the view angle, at least 0)
	float maxDistance;				// max_distance (1500)
	const Universe::IZoneImmersion* owner;	// the ring, or the nebula's zone: puffs show where it does
	float lightRange;				// llight_range (0)
	Vector lightColor;				// llight_color / 255
	unsigned char unknownD8[4];
	float lightningIntensity;		// lightning_intensity (1)
	float fogFade;					// how far the fog has come, 0 - 1 (the fog amount over fadeFull)
	float nearFade[2];				// near_fade_distance, the nearer first (50, 100)
	bool loaded;
	int unknownF0;					// (0)
	Vector center;					// the cloud's centre in space (centerDistance ahead of the camera)
	float spread;					// the puffs lie within it (max_distance / 2 + puff_radius)
	float fadeFull;					// the fog amount at which the clouds show in full (0.1)
	float fadeCount;				// the fog amount of the full number of puffs (0.3)
	float fadeSpawn;				// below this fog amount puffs show only where the owner does (0.3)
	int noCloudBlend;				// no_cloud_blend
	int zwriteClouds;				// zwrite_clouds
	int disableClouds;				// disable_clouds
	int disableWisps;				// disable_wisps
	int disableLightningBolts;		// disable_lightning_bolts
	int disableLightningFlash;		// disable_lightning_flash
	int disableBatcher;				// disable_batcher (not used)
};

// A bolt of a nebula's lightning.
struct LightningBolt
{
	Vector start;
	Vector end;
	Shape* shape;					// its texture coordinates
};

// The lightning of a nebula: bolts drawn additively at random (the nebula's
// light flashes with it).
struct NebulaLightning
{
	NebulaLightning() : active(false)
	{
	}

	~NebulaLightning()
	{
		stop();
	}

	// The [Lightning] block; started.
	void load(INI_Reader& ini);

	// A bolt as a quad facing the camera.
	void draw_bolt(LightningBolt* bolt, const Vector& camera);

	void stop();
	void draw(ICamera* camera);

	float timer;					// below 0: not drawn (load: -0.8 to -1.5 gaps)
	unsigned char unknown004[0x10];
	float intensity;				// the colour's scale
	float unknown018;
	Vector color;					// color / 255
	float gap;						// gap
	float size;						// size
	float duration;					// duration
	unsigned char unknown034[4];
	Shape* shapes[4];				// draw binds the first's texture
	LightningBolt bolts[8];
	int states[8];					// below 3: drawn
	const Universe::IZone* zone;	// the nebula's (load clears it)
	bool active;
};

#endif // LANCER_SPACE_SPACETERRAINRENDERCOMP_H
