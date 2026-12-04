#include <map>

#include <DALib/DALib.h>

#include <Common/Archetype.h>
#include <Common/CShip.h>
#include <Common/CmnAsteroid.h>
#include <Common/IObjDB.h>
#include <Common/INI_Reader.h>
#include <Common/PhySys.h>
#include <Common/TString.h>
#include <Common/Universe.h>

#include "ServerInternal.h"
#include "SrvAsteroid.h"
#include "StarSystem.h"
#include "SysDB.h"
#include "Space/MedAsteroid.h"
#include "Space/MedMine.h"

/*
 * SrvAsteroid.cpp
 *
 * The asteroid fields of the star systems: one SrvAsteroidSystem per
 * system, one SrvAsteroidField per field of Common.dll's CAsteroidSystem,
 * and per cube of a field the server objects of the asteroids a ship came
 * near (MedAsteroid; MedMine for the mines). Common.dll's fields list what
 * changed; the server makes and kills the objects after it.
 */

namespace SrvAsteroid
{
	// One cube of a field: the server objects of its asteroids, by asteroid.
	struct AsteroidCube
	{
		AsteroidCube() : cube(nullptr), system(0), id(0), cubeSize(250)
		{
		}

		~AsteroidCube();

		// An asteroid came into range (its object is made) or went out of it.
		void update(const CmnAsteroid::asteroid_marker* marker);

		CmnAsteroid::CAsteroidCube* cube;
		unsigned int system;
		unsigned long id;					// CAsteroidCube::get_id
		int cubeSize;
		std::map<unsigned int, GameObject*> asteroids;
	};

	// One field.
	struct SrvAsteroidField
	{
		SrvAsteroidField() : field(nullptr), cubeSize(250), system(0)
		{
		}

		~SrvAsteroidField();

		// The field file's values for Common.dll's field.
		void load(const char* file);

		// What changed in the field.
		void update();

		void set_field(CmnAsteroid::CAsteroidField* cmn_field);

		CmnAsteroid::CAsteroidField* field;
		std::map<unsigned int, AsteroidCube> cubes;	// by CAsteroidCube id
		int cubeSize;
		unsigned int system;
	};
}

using namespace SrvAsteroid;

namespace
{
	// The asteroid systems, by system id.
	std::map<unsigned int, SrvAsteroidSystem> asteroidSystems;

	// The system's asteroid system, made (and counted) if it is new.
	SrvAsteroidSystem& AddAsteroidSystem(unsigned int system)
	{
		SrvAsteroidSystem& asteroidSystem = asteroidSystems.try_emplace(system).first->second;
		asteroidSystem.AddRef();
		return asteroidSystem;
	}
}

//-----------------------------------------------------------------------------
// SrvAsteroid
//-----------------------------------------------------------------------------

int SrvAsteroid::Load(unsigned int system, const char* file)
{
	// 1: loaded, 2: there already.
	auto it = asteroidSystems.find(system);
	if (it != asteroidSystems.end())
	{
		it->second.AddRef();
		return 2;
	}

	SrvAsteroidSystem& asteroidSystem = AddAsteroidSystem(system);
	asteroidSystem.set_sys_id(system);
	asteroidSystem.load(file);
	return 1;
}

int SrvAsteroid::Unload(unsigned int system)
{
	// 1: freed, 2: still used, 0: not loaded.
	auto it = asteroidSystems.find(system);
	if (it == asteroidSystems.end())
	{
		return 0;
	}
	if (it->second.Release() != 0)
	{
		return 2;
	}
	asteroidSystems.erase(it);
	return 1;
}

void SrvAsteroid::Update(IObjDB* database)
{
	auto it = asteroidSystems.find(database->get_system()->get_id());
	if (it != asteroidSystems.end())
	{
		it->second.update();
	}
}

void SrvAsteroid::Attach(unsigned int system)
{
	CmnAsteroid::CAsteroidSystem* cmnSystem = CmnAsteroid::Find(system);
	if (cmnSystem == nullptr)
	{
		return;
	}

	cmnSystem->AddRef();
	SrvAsteroidSystem& asteroidSystem = AddAsteroidSystem(system);
	asteroidSystem.set_cmn_system(cmnSystem);
	asteroidSystem.map_asteroid_fields();
	cmnSystem->Release();
}

//-----------------------------------------------------------------------------
// SrvAsteroidSystem
//-----------------------------------------------------------------------------

SrvAsteroidSystem::SrvAsteroidSystem() : cmnSystem(nullptr), sysID(0), refCount(0)
{
}

SrvAsteroidSystem::~SrvAsteroidSystem()
{
	if (cmnSystem != nullptr)
	{
		cmnSystem->Release();
	}

	for (SrvAsteroidField* field : fields)
	{
		delete field;
	}
	fields.clear();
}

void SrvAsteroidSystem::load(const char* file)
{
	// The [Asteroids] sections of the system's file: a field file and the
	// zone the field fills.
	INI_Reader ini;
	char path[MAX_PATH];
	GetFileSysPath(path, file, DALib::Data);
	if (!ini.open(path, false))
	{
		return;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("Asteroids"))
		{
			continue;
		}

		TString<256> fieldFile;
		TString<64> zoneName;
		while (ini.read_value())
		{
			if (ini.is_value("file"))
			{
				fieldFile = ini.get_value_string();
			}
			else if (ini.is_value("zone"))
			{
				zoneName = ini.get_value_string();
			}
		}

		if (fieldFile.len == 0 || zoneName.len == 0)
		{
			continue;
		}

		// (The original made the field with a missing zone and crashed on the
		// zone.)
		const Universe::IZone* zone = Universe::get_zone(sysID, zoneName);
		if (zone == nullptr)
		{
			SERVER_ERROR("AsteroidField linked to missing Zone (%s)", static_cast<const char*>(zoneName));
			continue;
		}

		CmnAsteroid::CAsteroidField* cmnField = CmnAsteroid::CreateAsteroidField(sysID);
		SrvAsteroidField* field = new SrvAsteroidField;
		fields.push_back(field);
		field->set_field(cmnField);
		field->system = sysID;
		cmnField->set_zone(zone);
		field->load(fieldFile);
	}
}

void SrvAsteroidSystem::update()
{
	for (SrvAsteroidField* field : fields)
	{
		field->update();
	}
}

void SrvAsteroidSystem::set_sys_id(unsigned int system)
{
	sysID = system;
}

void SrvAsteroidSystem::set_cmn_system(CmnAsteroid::CAsteroidSystem* system)
{
	cmnSystem = system;
	if (system == nullptr)
	{
		sysID = 0;
		return;
	}
	system->AddRef();
	sysID = system->system;
}

void SrvAsteroidSystem::map_asteroid_fields()
{
	// A field of the server for every field of Common.dll's system.
	for (CmnAsteroid::CAsteroidField* cmnField = cmnSystem->FindFirst(); cmnField != nullptr; cmnField = cmnSystem->FindNext())
	{
		cmnField->AddRef();
		SrvAsteroidField* field = new SrvAsteroidField;
		fields.push_back(field);
		field->set_field(cmnField);
		field->system = sysID;
		cmnField->Release();
	}
}

int SrvAsteroidSystem::AddRef()
{
	return ++refCount;
}

int SrvAsteroidSystem::Release()
{
	return --refCount;
}

//-----------------------------------------------------------------------------
// SrvAsteroidField
//-----------------------------------------------------------------------------

SrvAsteroidField::~SrvAsteroidField()
{
	if (field != nullptr)
	{
		field->Release();
	}
	cubes.clear();
}

void SrvAsteroidField::load(const char* file)
{
	INI_Reader ini;
	char path[MAX_PATH];
	GetFileSysPath(path, file, DALib::Data);
	if (!ini.open(path, false))
	{
		return;
	}

	// The [Field] values first, then Common.dll reads the file from the start.
	int fillDist = 0;
	int emptyCubeFrequency = 0;
	INI_Reader::State state;
	ini.get_state(state);
	while (ini.read_header())
	{
		if (!ini.is_header("Field"))
		{
			continue;
		}

		while (ini.read_value())
		{
			if (ini.is_value("cube_size"))
			{
				cubeSize = static_cast<int>(ini.get_value_float(0));
			}
			else if (ini.is_value("fill_dist"))
			{
				fillDist = static_cast<int>(ini.get_value_float(0));
			}
			else if (ini.is_value("empty_cube_frequency"))
			{
				emptyCubeFrequency = static_cast<int>(ini.get_value_float(0));
			}
		}
	}

	if (field != nullptr)
	{
		ini.set_state(state);
		field->load(ini, cubeSize);
		field->set_fill_dist(fillDist);
		field->set_empty_freq(static_cast<float>(emptyCubeFrequency));
	}
}

void SrvAsteroidField::update()
{
	for (CmnAsteroid::asteroid_marker* marker = field->get_changes(); marker != nullptr; marker = marker->next)
	{
		auto inserted = cubes.try_emplace(marker->cube);
		AsteroidCube& cube = inserted.first->second;
		if (inserted.second)
		{
			CmnAsteroid::CAsteroidCube* cmnCube = field->find_cube(marker->cube);
			if (cmnCube != nullptr)
			{
				cube.cube = cmnCube;
				cube.id = cmnCube->get_id();
				cube.cubeSize = cubeSize;
				cube.system = system;
			}
		}
		cube.update(marker);
	}

	// The cubes without asteroids go.
	for (auto it = cubes.begin(); it != cubes.end();)
	{
		if (it->second.asteroids.empty())
		{
			it = cubes.erase(it);
		}
		else
		{
			++it;
		}
	}
}

void SrvAsteroidField::set_field(CmnAsteroid::CAsteroidField* cmn_field)
{
	field = cmn_field;
	if (cmn_field != nullptr)
	{
		cmn_field->AddRef();
		cubeSize = cmn_field->get_cube_size();
	}
}

//-----------------------------------------------------------------------------
// AsteroidCube
//-----------------------------------------------------------------------------

AsteroidCube::~AsteroidCube()
{
	for (auto& entry : asteroids)
	{
		entry.second->kill();
	}
	asteroids.clear();
}

void AsteroidCube::update(const CmnAsteroid::asteroid_marker* marker)
{
	auto it = asteroids.find(marker->id);
	if (!marker->active)
	{
		if (it != asteroids.end())
		{
			it->second->kill();
			asteroids.erase(it);
		}
		return;
	}

	if (it != asteroids.end())
	{
		return;
	}

	// The star system makes the object of the asteroid (a mine gets its
	// phantom).
	StarSystem* starSystem = FindStarSystem(system);
	if (starSystem == nullptr)
	{
		return;
	}

	GameObject* object;
	if (marker->mine)
	{
		MedMine* mine = static_cast<MedMine*>(starSystem->create_asteroid_mine(marker->object));
		mine->init(static_cast<const Archetype::Asteroid*>(mine->cobject()->get_archetype())->get_detect_radius(), system);
		object = mine;
	}
	else
	{
		object = starSystem->create_asteroid(marker->object);
	}
	asteroids[marker->id] = object;
}

//-----------------------------------------------------------------------------
// MedAsteroid
//-----------------------------------------------------------------------------

bool MedAsteroid::instantiate_cobject(Archetype::Root*)
{
	return false;
}

bool MedAsteroid::set_cobject(const unsigned int& id)
{
	cobj = CObject::Find(id, CObject::CASTEROID_OBJECT);
	if (cobj != nullptr)
	{
		advise(true);
	}
	return cobj != nullptr;
}

//-----------------------------------------------------------------------------
// MedMine
//-----------------------------------------------------------------------------

MedMine::MedMine() : phantom(nullptr), ships(0), direction(0.0f, 0.0f, 0.0f), explosion(nullptr), timer(1.0f), interval(1.0f),
	scale(0.0f)
{
}

MedMine::~MedMine()
{
	PhySys::DestroyPhantom(phantom);
	phantom = nullptr;
}

bool MedMine::instantiate_cobject(Archetype::Root*)
{
	return false;
}

bool MedMine::set_cobject(const unsigned int& id)
{
	cobj = CObject::Find(id, CObject::CASTEROID_OBJECT);
	if (cobj != nullptr)
	{
		advise(true);
	}
	return cobj != nullptr;
}

void MedMine::init(float radius, unsigned int system)
{
	ships = 0;

	PhySys::PhantomParms parms;
	parms.system = system;
	parms.position = get_position();
	parms.callback = this;
	PhySys::CreatePhantom(parms, radius, phantom);
	PhySys::AttachPhantom(cobj, phantom);
	PhySys::SetCollisionStatePhantom(phantom, true);

	const Archetype::Asteroid* archetype = static_cast<const Archetype::Asteroid*>(cobj->get_archetype());
	explosion = Archetype::GetExplosion(archetype->explosionArch);
	scale = archetype->get_offset_dist();
	interval = archetype->get_recharge_time();
	timer = interval;
}

bool MedMine::update(float delta)
{
	if (timer < interval)
	{
		timer += delta;
	}

	// Charged, with a ship inside: it explodes (the damage through the star
	// system, the effect towards the last ship that came in) and recharges.
	if (ships > 0 && timer >= interval)
	{
		if (IsDamagingExplosion(explosion))
		{
			ExplosionDamageEvent event;
			event.projectileID = get_id();
			event.attackerID = get_id();
			event.cause = DC_MINE;
			event.position = get_position();
			event.explosion = explosion;
			starSystem->explosion(event);
		}

		FLPACKET_EXPLODEASTEROIDMINE packet;
		packet.id = get_id();
		packet.position = direction * scale;
		starSystem->explode_asteroid_mine(packet);
		timer = 0.0f;
	}
	return !is_dead();
}

void MedMine::enter(const CObject* object)
{
	CObject* root = GetRoot(object);
	if (root != nullptr && CObjectCast<CShip>(root) != nullptr)
	{
		direction = object->get_position() - get_position();
		direction.normalize();
		ships++;
	}
}

void MedMine::leave(const CObject* object)
{
	CObject* root = GetRoot(object);
	if (root != nullptr && CObjectCast<CShip>(root) != nullptr)
	{
		ships--;
	}
}
