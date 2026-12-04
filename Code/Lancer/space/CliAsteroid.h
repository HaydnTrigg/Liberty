#pragma once

#ifndef LANCER_SPACE_CLIASTEROID_H
#define LANCER_SPACE_CLIASTEROID_H

#include <list>
#include <map>
#include <vector>

#include <Common/CmnAsteroid.h>
#include <Common/Exclusion.h>
#include <Common/Universe.h>
#include <RP9/RenderPipeline.h>
#include <RP9/VertexBufferDesc.h>
#include <x86math/3dMath.h>

#include "cmn/ShapeDB.h"
#include "space/SpaceTerrainRenderComp.h"

/*
 * space/CliAsteroid.h
 *
 * The asteroid fields of the system on the client: a field's cubes of
 * asteroids around the camera (Common.dll's CAsteroidField decides where they
 * are; the near ones become objects, the mines among them), its band of
 * pieces, its billboard rocks and its dynamic asteroids, drawn by the camera
 * with the other things of space. StarSys makes a field for each
 * [Asteroids] section of the system and deletes them when it is left.
 */

struct DynamicAsteroidManager;
struct FieldVertex;
struct GameObject;
struct ICamera;
struct IMaterial;
struct INebula;

namespace CliAsteroid
{
	// A cube of a field: the objects of its asteroids that are near, by
	// asteroid (as Server.dll's SrvAsteroid::AsteroidCube).
	struct AsteroidCube
	{
		AsteroidCube();
		~AsteroidCube();

		void update(CmnAsteroid::asteroid_marker* marker);

		CmnAsteroid::CAsteroidCube* cmnCube;	// Common.dll's cube
		unsigned long id;						// its id (0)
		Matrix orient;							// Common.dll's cube's
		Vector pos;								// Common.dll's cube's
		int cubeSize;							// the field's (250)
		std::map<unsigned int, GameObject*> asteroids;	// by the asteroid's id
	};
}

struct AsteroidField
{
	AsteroidField();
	~AsteroidField();

	// Its file.
	void load(const char* file);

	void update(ICamera* camera, float dt);
	void draw(ICamera* camera);
	void set_lights(ICamera* camera, float distance);
	void draw_cube(ICamera* camera, int cube);
	void draw_cubes(ICamera* camera);
	void set_detail(float detail);

	// The zone, Common.dll's field's too.
	void set_zone(const Universe::IZone* z)
	{
		zone = z;
		if (cmnField)
		{
			cmnField->set_zone(z);
		}
	}

	int get_cube_count();
	Vector get_piece_pos(int piece);
	float get_piece_radius(int piece);

	bool testPlacement;						// test_asteroid_placement
	CmnAsteroid::CAsteroidField* cmnField;	// Common.dll's field (released by the destructor)
	std::map<unsigned long, CliAsteroid::AsteroidCube> cubes;	// by Common.dll's cube id
	const Universe::IZone* zone;			// its zone
	int cubeSize;							// cube_size (400)
	int fillDist;							// fill_dist (1200)
	float emptyFreq;						// empty_cube_frequency (Common.dll's field's)
	bool loaded;							// the file opened (set_detail then passes the detail on)
	VertexBufferDesc desc;					// the vertices'
	IMaterial* material;					// the first asteroid mesh's face group's (the destructor releases it)
	FieldVertex* vertices;					// the asteroids' meshes, placed in the cube
	unsigned short* indices;
	unsigned int indexCount;
	D3DPRIMITIVETYPE primitiveType;			// the meshes' face group's
	Vector diffuseColor;					// diffuse_color / 255, tint_field (1, 1, 1)
	Vector ambientColor;					// ambient_color / 255, tint_field (1, 1, 1)
	float maxAlpha;							// max_alpha (1)
	RGB ambientIncrease;					// ambient_increase (set_lights: added to the pipeline's ambient light)
	bool containsFog;						// contains_fog_zone (set_lights: the camera's nebula's fog)
	INebula* nebula;						// the nebula at the zone (or the camera's, with containsFog)
	float exclusionTimer;					// since the exclusions were sorted (100)
	Exclusion::AsteroidExclusionZoneMgr* exclusions;
	ShapeMap shapes;						// the destructor unloads it
	bool hasBand;							// [Band]
	PieceGroup pieces;						// the field's own pieces (numbered from 0)
	bool hasExclusionBands;					// [ExclusionBand]
	std::vector<PieceGroup*> groups;		// further pieces (the destructor deletes them)
	int groupPieces;						// the pieces of groups
	bool hasBillboards;
	AsteroidBillboards billboards;
	bool findNebula;						// the nebula is looked up at the next update
	std::vector<DynamicAsteroidManager*> managers;	// the destructor deletes them
	float scale;							// set_detail: from 0.65 to 1
	bool piecesEnabled;						// (true; never cleared) draw_cube draws nothing without it
};

// The fields of the system.
std::list<AsteroidField*>& Asteroid_GetFields();

// (An [Asteroids] section) a field of the system in the named zone, its
// file (false and an error: no such zone).
bool CliAsteroid_CreateField(const char* file, const char* zone);

// (The system left) the fields deleted.
bool CliAsteroid_DestroyFields();

// Each frame: the fields updated.
void CliAsteroid_Update(ICamera* camera, float dt);

// The fields drawn.
void CliAsteroid_Draw(ICamera* camera);

int CliAsteroid_GetFieldCount();

#endif // LANCER_SPACE_CLIASTEROID_H
