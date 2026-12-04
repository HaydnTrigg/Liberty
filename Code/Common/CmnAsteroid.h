#pragma once

#ifndef CMNASTEROID_H
#define CMNASTEROID_H

#include <list>
#include <map>

#include <x86math/3dMath.h>

#include "Archetype.h"
#include "Common.h"
#include "ID_String.h"

/*
 * CmnAsteroid.h
 *
 * Common.dll's asteroid fields. A field fills the cubes around the ships in
 * it with asteroids (the arrangement of its [Cube] section, turned by one of
 * the field's rotations); a cube that no ship came near for 3 seconds
 * expires. A field lists the asteroids that came into or went out of range
 * (get_changes), so that the server makes or removes their objects. The
 * fields of a system are a CAsteroidSystem (Load / Find / Update).
 */

class INI_Reader;
struct CAsteroid;
struct IObjDB;

namespace Exclusion
{
	class AsteroidExclusionZoneMgr;
}

namespace Universe
{
	struct IZone;
}

namespace CmnAsteroid
{
	class CAsteroidField;

	// The state of a cube between two flush_changes.
	enum CubeState : int
	{
		CUBE_UNVISITED = 0,		// no ship came near since the last flush_changes
		CUBE_CREATED = 1,		// populated this frame (get_changes reports its asteroids as active)
		CUBE_ALIVE = 2,			// still in use
		CUBE_EXPIRED = 3,		// unvisited for 3 seconds: get_changes reports its asteroids gone, flush_changes erases it
	};

	// The rotations a cube's orientation is picked from ([Cube]
	// xaxis_rotation / yaxis_rotation / zaxis_rotation: four angles each, in
	// radians); by default 0, 90, 180 and 270 degrees about each axis.
	struct AxisRotations
	{
		AxisRotations()
		{
			x[1] = y[1] = z[1] = 1.5707964f;
			x[2] = y[2] = z[2] = 3.1415927f;
			x[0] = y[0] = z[0] = 0.0f;
			x[3] = y[3] = z[3] = 4.712389f;
		}

		float x[4];
		float y[4];
		float z[4];
	};

	// One asteroid of the cube arrangement ([Cube] asteroid = arch, x, y, z,
	// rx, ry, rz [, mine | instant_kill]). The archetype is loaded (a
	// reference) and released by the destructor.
	struct CubeAsteroid
	{
		CubeAsteroid()
		{
			pos.x = 0.0f;
			pos.y = 0.0f;
			pos.z = 0.0f;
			arch = 0;
			mine = false;
			orient.set_identity();
			instantKill = false;
		}

		~CubeAsteroid()
		{
			if (arch != nullptr)
			{
				arch->Release();
			}
		}

		Archetype::Asteroid* arch;
		Vector pos;						// -1 .. 1, times half the cube size
		Matrix orient;
		bool mine;
		bool instantKill;
	};

	// The asteroid arrangement of a field's cubes (the first member of
	// CAsteroidField; CAsteroidCube::init gets the field as one).
	struct AsteroidCubeArch
	{
		~AsteroidCubeArch()
		{
			asteroids.clear();
		}

		CubeAsteroid& add_asteroid()
		{
			asteroids.push_back(CubeAsteroid());
			return asteroids.back();
		}

		std::list<CubeAsteroid> asteroids;
		int cubeSize;					// CAsteroidField::set_cube_size
	};

	// One asteroid of a cube that was created or expired (get_changes lists
	// them; deleting the first deletes the list).
	struct asteroid_marker
	{
		asteroid_marker()
		{
			cube = 0;
			id = 0;
			object = 0;
			next = 0;
			active = false;
			mine = false;
			instantKill = false;
		}

		~asteroid_marker()
		{
			if (next != nullptr)
			{
				delete next;
			}
		}

		unsigned long cube;				// the cube's id
		unsigned int id;				// the asteroid within the field
		unsigned int object;			// the id of its object
		bool active;					// created (else gone)
		bool mine;
		bool instantKill;
		asteroid_marker* next;
	};

	// The loot a [LootableZone] section of the field file gives a zone
	// (IZone::set_lootable). load reads the asteroid_loot_* keys but does not
	// store them; their members keep the defaults.
	struct LootableZone
	{
		LootableZone() : asteroidLootCountMin(1), asteroidLootCountMax(1), dynamicLootCountMin(1),
			dynamicLootCountMax(1), asteroidLootDifficulty(100), dynamicLootDifficulty(1)
		{
		}

		ID_String asteroidLootContainer;
		ID_String dynamicLootContainer;			// dynamic_loot_container
		ID_String asteroidLootCommodity;
		ID_String dynamicLootCommodity;			// dynamic_loot_commodity
		int asteroidLootCountMin;
		int asteroidLootCountMax;
		int dynamicLootCountMin;				// dynamic_loot_count (1 ..)
		int dynamicLootCountMax;
		int asteroidLootDifficulty;
		int dynamicLootDifficulty;				// dynamic_loot_difficulty (1 .. 100)
	};

	// The centre coordinate of the cube a coordinate lies in.
	COMMON_DEC inline int closest_cube_coord(int coord, int cube_size, int half_size)
	{
		if (coord > 0)
		{
			return coord / cube_size * cube_size + half_size;
		}
		return coord / cube_size * cube_size - half_size;
	}

	class COMMON_DEC CAsteroidCube
	{
	public:
		CAsteroidCube(CAsteroidField* owner);
		~CAsteroidCube();

		asteroid_marker* get_changes();
		unsigned long get_id();

		Vector get_pos()
		{
			return pos;
		}

		Matrix get_orient()
		{
			return orient;
		}

		CubeState get_state();
		void init(const Vector& center, unsigned long cube_id, AsteroidCubeArch* arch, const AxisRotations& rotations,
			float empty_freq);
		void set_size(int cube_size);
		void set_state(CubeState cube_state);

		void set_system(unsigned int cube_system)
		{
			system = cube_system;
		}

	private:
		bool compute_asteroid_id(const Vector& position, unsigned long& asteroid_id);

	public:
		float time;						// seconds unvisited (CAsteroidField::update)
		CAsteroidField* field;
		unsigned long id;
		Matrix orient;
		Vector pos;
		int size;
		CubeState state;
		std::list<CAsteroid*> asteroids;	// their references are released by the destructor
		unsigned int system;
		bool empty;						// compute_cube_orientation chose no asteroids
	};

	COMMON_DEC unsigned long compute_cube_id(const Vector& position);

	class COMMON_DEC CAsteroidField
	{
		friend class CAsteroidSystem;	// its update calls the private update

	public:
		CAsteroidField();
		~CAsteroidField();

		int AddRef();
		int Release();

		Vector closest_cube_pos(const Vector& position);

		unsigned long create_cube_id(const Vector& position)
		{
			return compute_cube_id(closest_cube_pos(position));
		}

		CAsteroidCube* find_cube(unsigned long cube_id);
		void flush_changes();

		AxisRotations& get_axis_rotations()
		{
			return rotations;
		}

		asteroid_marker* get_changes();

		int get_cube_size()
		{
			return cubeSize;
		}

		Exclusion::AsteroidExclusionZoneMgr* get_exclusion_mgr()
		{
			return exclusionMgr;
		}

		// How deep a point is in the field's zone (1 without a zone).
		float get_immersion(const Vector& position);
		const Universe::IZone* get_lootable_zone(const Vector& position) const;
		void load(INI_Reader& ini, int size);
		bool near_field(const Vector& position);
		float near_field_fraction(const Vector& position, float range);
		void populate_asteroids(const Vector& position, const Vector& direction);

		void set_cube_size(int cube_size)
		{
			cubeSize = cube_size;
			cubeArch.cubeSize = cube_size;
		}

		void set_fill_dist(int distance)
		{
			fillDist = distance;
		}

		void set_empty_freq(float frequency)
		{
			emptyFreq = frequency;
		}

		void set_system(unsigned int field_system)
		{
			system = field_system;
		}

		void set_zone(const Universe::IZone* field_zone)
		{
			zone = field_zone;
		}

	private:
		void populate_asteroids_internal(const Vector& position, const Vector& cube_position, float max_distance_squared);
		void update(float delta);

	public:
		AsteroidCubeArch cubeArch;
		int refCount;
		std::map<unsigned long, CAsteroidCube> cubes;
		const Universe::IZone* zone;
		asteroid_marker* changes;					// get_changes' list until flush_changes
		Exclusion::AsteroidExclusionZoneMgr* exclusionMgr;	// [Exclusion Zones]
		std::list<Universe::IZone*> lootZones;		// [LootableZone] zone =
		unsigned int system;
		int cubeSize;								// 250
		int fillDist;								// 1000
		float emptyFreq;
		AxisRotations rotations;
	};

	// The asteroid fields of a system.
	class COMMON_DEC CAsteroidSystem
	{
	public:
		CAsteroidSystem();
		~CAsteroidSystem();

		int AddRef();
		int Release();

		// The fields, one after the other.
		CAsteroidField* FindFirst();
		CAsteroidField* FindNext();

		CAsteroidField* create_field();

		unsigned int get_sys_id()
		{
			return system;
		}

		void set_sys_id(unsigned int id)
		{
			system = id;
		}

		void update(IObjDB* database, float delta);

		int refCount;								// Load / Unload
		unsigned int system;
		std::list<CAsteroidField*> fields;
		std::list<CAsteroidField*>::iterator findIter;	// FindFirst / FindNext
	};

	// The asteroid systems by system id: Load counts a reference (and reads
	// the system's fields the first time), Unload releases one.
	COMMON_DEC CAsteroidField* CreateAsteroidField(unsigned int system);
	COMMON_DEC CAsteroidSystem* Find(unsigned int system);
	COMMON_DEC int Load(unsigned int system);
	COMMON_DEC int Unload(unsigned int system);
	COMMON_DEC void Update(IObjDB* database, float delta);

	COMMON_DEC bool compute_cube_orientation(unsigned long cube_id, Matrix* orientation, const AxisRotations& rotations,
		float empty_freq);
}

#endif // CMNASTEROID_H
