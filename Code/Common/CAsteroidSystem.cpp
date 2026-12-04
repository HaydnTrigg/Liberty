#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <map>

#include <DACOM/DACOM.h>

#include "Archetype.h"
#include "CAsteroid.h"
#include "CFLIDMaker.h"
#include "CmnAsteroid.h"
#include "Common.h"
#include "Exclusion.h"
#include "INI_Reader.h"
#include "IObjDB.h"
#include "IObjRW.h"
#include "Universe.h"
#include "ObjectType.h"

/*
 * CAsteroidSystem.cpp
 *
 * The asteroid fields (CmnAsteroid): the systems that are loaded, the fields
 * of a system, the cubes a field fills around the ships in it and the
 * asteroids of a cube.
 */

using namespace CmnAsteroid;

namespace
{
	// The asteroid systems that are loaded, by system id.
	std::map<unsigned int, CAsteroidSystem> asteroid_systems;

	// The random sequence the cubes are made from: the CRT's rand() on a
	// seed of its own (compute_cube_orientation seeds it with the cube id, so
	// a cube always looks the same).
	struct CubeRandom
	{
		void set_seed(unsigned long new_seed)
		{
			seed = new_seed;
		}

		int rand()
		{
			seed = seed * 214013L + 2531011L;
			return (seed >> 16) & 0x7FFF;
		}

		unsigned long seed = 0;
	};

	CubeRandom cube_random;

	// The object types of what the fields are populated around.
	const unsigned int POPULATING_OBJECT_TYPES = OBJ_SHIPS;

	// A cube no ship came near for this long expires.
	const float CUBE_EXPIRY_TIME = 3.0f;

	// The test of AsteroidExclusionZoneMgr::is_excluded for these asteroids.
	const Exclusion::ExcludeObjectType EXCLUDE_CMN_ASTEROID = static_cast<Exclusion::ExcludeObjectType>(1);

	// The zone shapes exclude_dynamic_asteroids applies to.
	const int EXCLUSION_SHAPE_SPHERE = 1;
	const int EXCLUSION_SHAPE_ELLIPSOID = 2;

	// The index of one of the four angles of an axis.
	int clamp_rotation(int index)
	{
		if (index < 0)
		{
			return 0;
		}
		if (index > 3)
		{
			return 3;
		}
		return index;
	}

	// A coordinate rounded away from zero by a tenth, as an integer.
	int round_coord(float coord)
	{
		return static_cast<int>(coord > 0.0f ? coord + 0.1f : coord - 0.1f);
	}
}

// Counts a reference; 1 when the system was loaded now, 2 when it was.
int CmnAsteroid::Load(unsigned int system)
{
	const std::map<unsigned int, CAsteroidSystem>::iterator it = asteroid_systems.find(system);
	if (it != asteroid_systems.end())
	{
		it->second.AddRef();
		return 2;
	}
	CAsteroidSystem& added = asteroid_systems.try_emplace(system).first->second;
	added.AddRef();
	added.set_sys_id(system);
	return 1;
}

// Releases a reference; 1 when the system went, 2 when it is still used, 0
// for one that is not loaded.
int CmnAsteroid::Unload(unsigned int system)
{
	const std::map<unsigned int, CAsteroidSystem>::iterator it = asteroid_systems.find(system);
	if (it == asteroid_systems.end())
	{
		return 0;
	}
	if (it->second.Release() == 0)
	{
		asteroid_systems.erase(it);
		return 1;
	}
	return 2;
}

void CmnAsteroid::Update(IObjDB* database, float delta)
{
	const std::map<unsigned int, CAsteroidSystem>::iterator it = asteroid_systems.find(database->get_system()->get_id());
	if (it != asteroid_systems.end())
	{
		it->second.update(database, delta);
	}
}

// A new field of a loaded system. As shipped: for a system that is not
// loaded the system is loaded and no field made.
CAsteroidField* CmnAsteroid::CreateAsteroidField(unsigned int system)
{
	const std::map<unsigned int, CAsteroidSystem>::iterator it = asteroid_systems.find(system);
	if (it != asteroid_systems.end())
	{
		return it->second.create_field();
	}
	Load(system);
	return nullptr;
}

CAsteroidSystem* CmnAsteroid::Find(unsigned int system)
{
	const std::map<unsigned int, CAsteroidSystem>::iterator it = asteroid_systems.find(system);
	return it != asteroid_systems.end() ? &it->second : nullptr;
}

// The orientation of a cube from its id (false: the cube stays empty). The
// rotations turn the rows of the matrix about x, y and z by one of the four
// angles of each axis.
bool CmnAsteroid::compute_cube_orientation(unsigned long cube_id, Matrix* orientation, const AxisRotations& rotations,
	float empty_freq)
{
	cube_random.set_seed(cube_id);
	for (int skip = cube_random.rand() >> 13; skip > 0; skip--)
	{
		cube_random.rand();
	}
	if (empty_freq >= 0.0f && cube_random.rand() / 32768.0f < empty_freq)
	{
		return false;
	}

	const int x = static_cast<int>(cube_random.rand() / 8192.0f);
	const int y = static_cast<int>(cube_random.rand() / 8192.0f);
	const int z = static_cast<int>(cube_random.rand() / 8192.0f);

	float angle = rotations.x[clamp_rotation(x)];
	float c = cosf(angle);
	float s = sinf(angle);
	for (int i = 0; i < 3; i++)
	{
		const float t = orientation->d[1][i];
		orientation->d[1][i] = c * t - s * orientation->d[2][i];
		orientation->d[2][i] = c * orientation->d[2][i] + t * s;
	}

	angle = rotations.y[clamp_rotation(y)];
	c = cosf(angle);
	s = sinf(angle);
	for (int i = 0; i < 3; i++)
	{
		const float t = orientation->d[0][i];
		orientation->d[0][i] = c * t + s * orientation->d[2][i];
		orientation->d[2][i] = c * orientation->d[2][i] - t * s;
	}

	angle = rotations.z[clamp_rotation(z)];
	c = cosf(angle);
	s = sinf(angle);
	for (int i = 0; i < 3; i++)
	{
		const float t = orientation->d[0][i];
		orientation->d[0][i] = c * t - s * orientation->d[1][i];
		orientation->d[1][i] = c * orientation->d[1][i] + t * s;
	}
	return true;
}

// A cube's id from its centre: the cube coordinates (units of 128) packed as
// x: 11 bits (sign 0x400) at 21, z: 11 bits at 10, y: 10 bits (sign 0x200)
// at 0; 0 outside that range.
unsigned long CmnAsteroid::compute_cube_id(const Vector& position)
{
	const int x = round_coord(position.x);
	const int y = round_coord(position.y);
	const int z = round_coord(position.z);
	unsigned long cx = abs(x) >> 7;
	unsigned long cy = abs(y) >> 7;
	unsigned long cz = abs(z) >> 7;
	if (cx > 0x3FF || cy > 0x1FF || cz > 0x3FF)
	{
		return 0;
	}
	if (x < 0)
	{
		cx |= 0x400;
	}
	if (z < 0)
	{
		cz |= 0x400;
	}
	if (y < 0)
	{
		cy |= 0x200;
	}
	return (cx << 21) | (cz << 10) | cy;
}

CAsteroidSystem::CAsteroidSystem()
{
	system = 0;
	refCount = 0;
}

// The fields are released.
CAsteroidSystem::~CAsteroidSystem()
{
	system = 0;
	for (CAsteroidField* field : fields)
	{
		field->Release();
	}
	fields.clear();
}

CAsteroidField* CAsteroidSystem::create_field()
{
	fields.push_back(new CAsteroidField);
	CAsteroidField* const field = fields.back();
	field->AddRef();
	field->set_system(system);
	return field;
}

// Flushes the fields' changes, populates the fields near the objects of the
// system (each object at most two fields, the cubes ahead of it), then ages
// the cubes.
void CAsteroidSystem::update(IObjDB* database, float delta)
{
	for (CAsteroidField* field : fields)
	{
		field->flush_changes();
	}

	IObjDB::Iterator objects;
	objects.list = nullptr;
	objects.node = nullptr;
	objects.types = POPULATING_OBJECT_TYPES;
	while (IObjRW* const object = database->traverse(objects))
	{
		bool in_lane;
		object->is_using_tradelane(&in_lane);
		if (in_lane)
		{
			continue;
		}
		const Vector position = object->get_position();
		const Vector direction = -object->get_orientation().get_k();
		int count = 0;
		for (CAsteroidField* field : fields)
		{
			if (field->near_field(position))
			{
				count++;
				field->populate_asteroids(position, direction);
				if (count >= 2)
				{
					break;
				}
			}
		}
	}

	for (CAsteroidField* field : fields)
	{
		field->update(delta);
	}
}

int CAsteroidSystem::AddRef()
{
	return ++refCount;
}

int CAsteroidSystem::Release()
{
	return --refCount;
}

CAsteroidField* CAsteroidSystem::FindFirst()
{
	findIter = fields.begin();
	if (findIter == fields.end())
	{
		return nullptr;
	}
	return *findIter;
}

CAsteroidField* CAsteroidSystem::FindNext()
{
	if (findIter == fields.end())
	{
		return nullptr;
	}
	++findIter;
	if (findIter == fields.end())
	{
		return nullptr;
	}
	return *findIter;
}

CAsteroidField::CAsteroidField()
{
	zone = nullptr;
	cubeSize = 250;
	fillDist = 1000;
	emptyFreq = 0.0f;
	refCount = 0;
	exclusionMgr = nullptr;
	changes = nullptr;
}

CAsteroidField::~CAsteroidField()
{
	cubes.clear();
	lootZones.clear();
	flush_changes();
	delete exclusionMgr;
}

int CAsteroidField::AddRef()
{
	return ++refCount;
}

// Deletes the field when the count reaches 0.
int CAsteroidField::Release()
{
	const unsigned int count = --refCount;
	if (count == 0)
	{
		delete this;
	}
	return count;
}

// The field file. [Cube]: the axis rotations (degrees) and the asteroids of
// the cube arrangement; [Exclusion Zones]: the zones without asteroids;
// [LootableZone]: the loot of the field's zone or of a zone of the system.
// An unknown asteroid archetype and an exclusion setting before the first
// exclusion are ignored.
void CAsteroidField::load(INI_Reader& ini, int size)
{
	set_cube_size(size);
	while (ini.read_header())
	{
		if (ini.is_header("Cube"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("xaxis_rotation"))
				{
					for (int i = 0; i < 4; i++)
					{
						rotations.x[i] = ini.get_value_float(i) * MUL_DEG_TO_RAD;
					}
				}
				else if (ini.is_value("yaxis_rotation"))
				{
					for (int i = 0; i < 4; i++)
					{
						rotations.y[i] = ini.get_value_float(i) * MUL_DEG_TO_RAD;
					}
				}
				else if (ini.is_value("zaxis_rotation"))
				{
					for (int i = 0; i < 4; i++)
					{
						rotations.z[i] = ini.get_value_float(i) * MUL_DEG_TO_RAD;
					}
				}
				else if (ini.is_value("asteroid"))
				{
					Archetype::Asteroid* const arch = Archetype::GetAsteroid(Archetype::GetSolarID(ID_String(ini.get_value_string(0))));
					if (arch == nullptr)
					{
						continue;
					}
					arch->load();
					if (arch->cliObj != nullptr)
					{
						arch->cliObj->load(false);
					}

					CubeAsteroid& asteroid = cubeArch.add_asteroid();
					asteroid.arch = arch;

					float x = ini.value_num(1);
					float y = ini.value_num(2);
					float z = ini.value_num(3);
					x = x < -1.0f ? -1.0f : (x > 1.0f ? 1.0f : x);
					y = y < -1.0f ? -1.0f : (y > 1.0f ? 1.0f : y);
					z = z < -1.0f ? -1.0f : (z > 1.0f ? 1.0f : z);
					asteroid.pos = Vector(x, y, z);
					asteroid.pos *= cubeArch.cubeSize * 0.5;

					Vector rotation;
					if (ini.is_value_empty(4) || ini.is_value_empty(5) || ini.is_value_empty(6))
					{
						(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
							"invalid rotation specified for an asteroid");
						rotation = Vector(0.0f, 0.0f, 0.0f);
					}
					else
					{
						rotation = Vector(ini.value_num(4), ini.value_num(5), ini.value_num(6));
					}
					asteroid.orient.set_identity();
					asteroid.orient.x_rotate_left(rotation.x * MUL_DEG_TO_RAD);
					asteroid.orient.y_rotate_left(rotation.y * MUL_DEG_TO_RAD);
					asteroid.orient.z_rotate_left(rotation.z * MUL_DEG_TO_RAD);

					asteroid.mine = false;
					asteroid.instantKill = false;
					if (!ini.is_value_empty(7))
					{
						const char* const kind = ini.get_value_string(7);
						if (strcmp(kind, "mine") == 0)
						{
							asteroid.mine = true;
						}
						else if (strcmp(kind, "instant_kill") == 0)
						{
							asteroid.instantKill = true;
						}
					}
				}
			}
		}
		else if (ini.is_header("Exclusion Zones"))
		{
			if (exclusionMgr == nullptr)
			{
				exclusionMgr = new Exclusion::AsteroidExclusionZoneMgr;
			}
			while (ini.read_value())
			{
				if (ini.is_value("exclusion"))
				{
					const char* const name = ini.get_value_string();
					const Universe::IZone* const excluded = Universe::get_zone(system, name);
					if (excluded == nullptr)
					{
						(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: AsteroidField linked to missing Exclusion Zone (%s) in file named (%s)",
							__FILE__, __LINE__, name, ini.get_file_name());
					}
					else
					{
						exclusionMgr->push_back(excluded, zone);
					}
				}
				else if (exclusionMgr->zones.empty())
				{
					continue;
				}
				else if (ini.is_value("exclude_billboards"))
				{
					if (static_cast<int>(ini.get_value_float(0)) > 0)
					{
						exclusionMgr->back()->excludeBillboards = true;
					}
				}
				else if (ini.is_value("billboard_count"))
				{
					const int count = static_cast<int>(ini.get_value_float(0));
					if (count > 0)
					{
						exclusionMgr->back()->billboardCount = static_cast<float>(count);
					}
				}
				else if (ini.is_value("exclude_dynamic_asteroids"))
				{
					if (static_cast<int>(ini.get_value_float(0)) > 0)
					{
						Exclusion::AsteroidExclusionZone* const exclusion = exclusionMgr->back();
						const int shape = exclusion->zone->get_shape();
						if (shape == EXCLUSION_SHAPE_SPHERE || shape == EXCLUSION_SHAPE_ELLIPSOID)
						{
							exclusion->excludeDynamicAsteroids = true;
						}
					}
				}
				else if (ini.is_value("empty_cube_frequency"))
				{
					const float frequency = ini.get_value_float(0);
					if (frequency >= 0.0f)
					{
						exclusionMgr->back()->emptyCubeFrequency = frequency;
					}
				}
			}
		}
		else if (ini.is_header("LootableZone"))
		{
			LootableZone* const loot = new LootableZone;
			bool dynamic = false;
			Universe::IZone* loot_zone = nullptr;
			while (ini.read_value())
			{
				if (ini.is_value("dynamic_loot_container"))
				{
					loot->dynamicLootContainer.id = CreateID(ini.get_value_string());
					dynamic = true;
				}
				else if (ini.is_value("dynamic_loot_commodity"))
				{
					loot->dynamicLootCommodity.id = CreateID(ini.get_value_string());
					dynamic = true;
				}
				else if (ini.is_value("zone"))
				{
					loot_zone = Universe::get_non_const_zone(system, ini.get_value_string());
				}
				else if (ini.is_value("dynamic_loot_count"))
				{
					int min = static_cast<int>(ini.get_value_float(0));
					int max = static_cast<int>(ini.get_value_float(1));
					if (min < 1)
					{
						min = 1;
					}
					if (max < 1)
					{
						max = 1;
					}
					if (max < min)
					{
						min = max;
					}
					loot->dynamicLootCountMin = min;
					loot->dynamicLootCountMax = max;
				}
				else if (ini.is_value("dynamic_loot_difficulty"))
				{
					int difficulty = static_cast<int>(ini.get_value_float(0));
					if (difficulty < 1)
					{
						difficulty = 1;
					}
					else if (difficulty > 100)
					{
						difficulty = 100;
					}
					loot->dynamicLootDifficulty = difficulty;
				}
				// The asteroid_loot_* keys are read but not used.
			}
			if (!dynamic)
			{
				delete loot;
			}
			else if (loot_zone != nullptr)
			{
				loot_zone->set_lootable(loot);
				lootZones.push_back(loot_zone);
			}
			else if (zone != nullptr)
			{
				const_cast<Universe::IZone*>(zone)->set_lootable(loot);
			}
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: loot zone information attached to asteroid field (%s) that has no zone",
					__FILE__, __LINE__, ini.get_file_name());
				delete loot;
			}
		}
	}
}

// The cubes no ship came near since the last flush age; after
// CUBE_EXPIRY_TIME they expire.
void CAsteroidField::update(float delta)
{
	for (auto& entry : cubes)
	{
		CAsteroidCube& cube = entry.second;
		if (cube.get_state() == CUBE_UNVISITED)
		{
			cube.time += delta;
			cube.set_state(cube.time > CUBE_EXPIRY_TIME ? CUBE_EXPIRED : CUBE_ALIVE);
		}
	}
}

// The changes of all cubes in one list (kept until flush_changes).
asteroid_marker* CAsteroidField::get_changes()
{
	if (changes != nullptr)
	{
		return changes;
	}
	asteroid_marker* last = nullptr;
	for (auto& entry : cubes)
	{
		asteroid_marker* const list = entry.second.get_changes();
		if (list == nullptr)
		{
			continue;
		}
		if (changes == nullptr)
		{
			changes = list;
			last = list;
		}
		else
		{
			while (last->next != nullptr)
			{
				last = last->next;
			}
			last->next = list;
		}
	}
	return changes;
}

float CAsteroidField::get_immersion(const Vector& position)
{
	if (zone == nullptr)
	{
		return 1.0f;
	}
	return zone->get_immersion(position);
}

// Within reach of the field's zone (its edge plus 1.74 times the cube size
// and the fill distance); any point without a zone.
bool CAsteroidField::near_field(const Vector& position)
{
	if (zone == nullptr)
	{
		return true;
	}
	const float range = (cubeSize + fillDist) * 1.74f;
	Vector offset = position - zone->get_position();
	const float radius = zone->get_radius() + range;
	const float distance_sq = offset.magnitude_squared();
	if (distance_sq > radius * radius)
	{
		return false;
	}
	const float distance = static_cast<float>(sqrt(distance_sq));
	float edge = 0.0f;
	if (distance > 0.0001f)
	{
		offset *= 1.0 / distance;
		edge = distance - zone->get_edge_distance(offset);
	}
	return edge <= range;
}

// How far into the populated range round the zone a point lies (1 at the
// zone's edge, 0 at the range; the default range: 1.2 times the cube size
// and the fill distance).
float CAsteroidField::near_field_fraction(const Vector& position, float range)
{
	if (zone == nullptr)
	{
		return 1.0f;
	}
	const float limit = range > 0.0f ? range : (cubeSize + fillDist) * 1.2f;
	Vector offset = position - zone->get_position();
	const float radius = zone->get_radius() + limit;
	const float distance_sq = offset.magnitude_squared();
	if (distance_sq > radius * radius)
	{
		return 0.0f;
	}
	const float distance = static_cast<float>(sqrt(distance_sq));
	offset *= 1.0 / distance;
	const float edge = distance - zone->get_edge_distance(offset);
	if (edge <= limit)
	{
		return 1.0f - edge / limit;
	}
	return 0.0f;
}

// Erases the expired cubes, marks the others unvisited and drops the list of
// changes.
void CAsteroidField::flush_changes()
{
	std::map<unsigned long, CAsteroidCube>::iterator it = cubes.begin();
	while (it != cubes.end())
	{
		if (it->second.get_state() == CUBE_EXPIRED)
		{
			it = cubes.erase(it);
		}
		else
		{
			it->second.set_state(CUBE_UNVISITED);
			++it;
		}
	}
	delete changes;
	changes = nullptr;
}

// Fills the eight cubes nearest to a point (those whose centre is within
// 0.99 cube sizes of it) and the cube 1.25 cube sizes ahead along a
// direction.
void CAsteroidField::populate_asteroids(const Vector& position, const Vector& direction)
{
	const Vector cube = closest_cube_pos(position);
	const float max_distance_sq = (get_cube_size() * 0.99) * (get_cube_size() * 0.99);
	const int dx = position.x > cube.x ? cubeSize : -cubeSize;
	const int dy = position.y > cube.y ? cubeSize : -cubeSize;
	const int dz = position.z > cube.z ? cubeSize : -cubeSize;
	for (int i = 0; i < 2; i++)
	{
		for (int j = 0; j < 2; j++)
		{
			for (int k = 0; k < 2; k++)
			{
				Vector center = cube;
				if (k != 0)
				{
					center.x += dx;
				}
				if (j != 0)
				{
					center.y += dy;
				}
				if (i != 0)
				{
					center.z += dz;
				}
				populate_asteroids_internal(position, center, max_distance_sq);
			}
		}
	}
	const Vector ahead = position + direction * static_cast<float>(cubeSize) * 1.25f;
	populate_asteroids_internal(position, closest_cube_pos(ahead), 1000000.0f);
}

// Makes the cube at a cube centre if it is new, near enough, inside the zone
// and not excluded (an exclusion zone may give its own empty cube
// frequency); a cube that is not in use comes alive again.
void CAsteroidField::populate_asteroids_internal(const Vector& position, const Vector& cube_position, float max_distance_squared)
{
	bool populate = true;
	float frequency = emptyFreq;
	if (exclusionMgr != nullptr)
	{
		float density = -1.0f;
		populate = !exclusionMgr->is_excluded(cube_position, EXCLUDE_CMN_ASTEROID, &density);
		if (populate && density >= 0.0f)
		{
			frequency = density;
		}
	}

	const unsigned long cube_id = compute_cube_id(cube_position);
	if (cube_id == 0 || !populate)
	{
		return;
	}
	const std::map<unsigned long, CAsteroidCube>::iterator it = cubes.find(cube_id);
	if (it != cubes.end())
	{
		const CubeState state = it->second.get_state();
		if (state != CUBE_CREATED && state != CUBE_ALIVE && (position - cube_position).magnitude_squared() < max_distance_squared)
		{
			it->second.set_state(CUBE_ALIVE);
			it->second.time = 0.0f;
		}
	}
	else if ((position - cube_position).magnitude_squared() < max_distance_squared && get_immersion(cube_position) != 0.0f)
	{
		CAsteroidCube& cube = cubes.insert(std::pair<const unsigned long, CAsteroidCube>(cube_id, CAsteroidCube(this))).first->second;
		cube.set_state(CUBE_CREATED);
		cube.set_size(cubeSize);
		cube.set_system(system);
		cube.init(cube_position, cube_id, &cubeArch, rotations, frequency);
	}
}

// The zone whose loot applies at a point: a [LootableZone] zone of the
// system that holds it, else the field's zone if it has loot.
const Universe::IZone* CAsteroidField::get_lootable_zone(const Vector& position) const
{
	for (const Universe::IZone* loot_zone : lootZones)
	{
		if (loot_zone->get_immersion(position) != 0.0f)
		{
			return loot_zone;
		}
	}
	if (zone != nullptr && zone->get_lootable() != nullptr)
	{
		return zone;
	}
	return nullptr;
}

// The centre of the cube a point lies in.
Vector CAsteroidField::closest_cube_pos(const Vector& position)
{
	const int x = round_coord(position.x);
	const int y = round_coord(position.y);
	const int z = round_coord(position.z);
	const int half = static_cast<int>((cubeSize + 1.0f) * 0.5f);
	Vector closest;
	closest.x = static_cast<float>(closest_cube_coord(x, cubeSize, half));
	closest.y = static_cast<float>(closest_cube_coord(y, cubeSize, half));
	closest.z = static_cast<float>(closest_cube_coord(z, cubeSize, half));
	return closest;
}

CAsteroidCube* CAsteroidField::find_cube(unsigned long cube_id)
{
	const std::map<unsigned long, CAsteroidCube>::iterator it = cubes.find(cube_id);
	return it != cubes.end() ? &it->second : nullptr;
}

CAsteroidCube::CAsteroidCube(CAsteroidField* owner)
{
	state = CUBE_UNVISITED;
	field = owner;
}

// The asteroids' references are released.
CAsteroidCube::~CAsteroidCube()
{
	for (CAsteroid* asteroid : asteroids)
	{
		asteroid->Release();
	}
	asteroids.clear();
}

// Places the cube: its orientation from its id; unless it stays empty, one
// CAsteroid per asteroid of the arrangement (its id "<cube id><asteroid
// id>", its place and orientation turned with the cube's), each holding a
// reference.
void CAsteroidCube::init(const Vector& center, unsigned long cube_id, AsteroidCubeArch* arch, const AxisRotations& rotations,
	float empty_freq)
{
	id = cube_id;
	pos = center;
	time = 0.0f;
	orient.set_identity();
	empty = !compute_cube_orientation(id, &orient, rotations, empty_freq);
	if (empty)
	{
		return;
	}
	CFLIDMaker* const maker = CFLIDMaker::GetInstance();
	for (CubeAsteroid& cube_asteroid : arch->asteroids)
	{
		CAsteroid::CreateParms parms;
		parms.cubeID = id;
		const Vector offset = orient * cube_asteroid.pos;
		if (!compute_asteroid_id(offset, parms.asteroidID))
		{
			continue;
		}
		char name[32];
		sprintf(name, "%i%i", static_cast<int>(parms.cubeID), static_cast<int>(parms.asteroidID));
		parms.id = maker->CreateStaticID(name);
		parms.ownerField = field;
		parms.objectDB = nullptr;
		parms.ownerPlayer = 0;
		parms.position = center + offset;
		parms.orientation = orient * cube_asteroid.orient;
		parms.velocity = Vector(0.0f, 0.0f, 0.0f);
		parms.angularVelocity = Vector(0.0f, 0.0f, 0.0f);
		parms.mine = cube_asteroid.mine;
		parms.instantKill = cube_asteroid.instantKill;

		CAsteroid* const asteroid = static_cast<CAsteroid*>(CObject::Alloc(CObject::CASTEROID_OBJECT));
		asteroid->set_system(system);
		asteroid->open(cube_asteroid.arch);
		cube_asteroid.arch->create_instance(asteroid);
		asteroid->init(parms);
		asteroids.push_back(asteroid);
	}
}

// One marker per asteroid of a cube that was created (active) or expired
// since the last flush.
asteroid_marker* CAsteroidCube::get_changes()
{
	if (empty || (state != CUBE_CREATED && state != CUBE_EXPIRED))
	{
		return nullptr;
	}
	asteroid_marker* first = nullptr;
	asteroid_marker* last = nullptr;
	for (CAsteroid* asteroid : asteroids)
	{
		asteroid_marker* const marker = new asteroid_marker;
		marker->cube = id;
		marker->id = asteroid->get_asteroid_id();
		marker->object = asteroid->get_id();
		marker->active = state == CUBE_CREATED;
		marker->mine = asteroid->is_mine();
		marker->instantKill = asteroid->is_instant_kill();
		if (first == nullptr)
		{
			first = marker;
		}
		else
		{
			last->next = marker;
		}
		last = marker;
	}
	return first;
}

CubeState CAsteroidCube::get_state()
{
	return state;
}

unsigned long CAsteroidCube::get_id()
{
	return id;
}

void CAsteroidCube::set_size(int cube_size)
{
	size = cube_size;
}

void CAsteroidCube::set_state(CubeState cube_state)
{
	state = cube_state;
}

// An asteroid's id within its cube from its position: units of 2, 10 bits
// each (sign 0x200), x at 20, y at 10, z at 0; false outside that range.
bool CAsteroidCube::compute_asteroid_id(const Vector& position, unsigned long& asteroid_id)
{
	const int x = round_coord(position.x);
	const int y = round_coord(position.y);
	const int z = round_coord(position.z);
	unsigned long ax = abs(x) >> 1;
	unsigned long ay = abs(y) >> 1;
	unsigned long az = abs(z) >> 1;
	if (ax > 0x1FF || ay > 0x1FF || az > 0x1FF)
	{
		return false;
	}
	if (x < 0)
	{
		ax |= 0x200;
	}
	if (y < 0)
	{
		ay |= 0x200;
	}
	if (z < 0)
	{
		az |= 0x200;
	}
	asteroid_id = (ax << 20) | (ay << 10) | az;
	return true;
}
