#include <string.h>

#include <algorithm>
#include <map>

#include <Common/Archetype.h>
#include <Common/CObject.h>
#include <Common/Common.h>
#include <Common/ExplosionArch.h>
#include <Common/INI_Reader.h>
#include <Common/ObjectType.h>
#include <Common/PhySys.h>
#include <Common/TString.h>
#include <DACOM/DACOM.h>
#include <RendComp/ICamera.h>

#include "space/CreateEffect.h"
#include "space/Debris.h"
#include "space/Explosion.h"
#include "space/GameObject.h"
#include "space/ObjDB.h"
#include "space/SpaceMath.h"
#include "space/StarSys.h"

/*
 * space/Debris.cpp
 *
 * The client's debris: the parts an explosion breaks off an object and the
 * innards it throws out (space/explosion.cpp), each with a debris type - the
 * [Debris] sections of the debris files, kept by nickname id, and a default
 * type for the unknown. A piece gets its type's lifetime (a random one
 * between its two values), explosion, trail effect (attached along its
 * velocity) and drag; when the lifetime is over it explodes or vanishes - a
 * vanishing one early once the camera has culled it.
 */

struct Debris : public GameObject
{
	Debris() : GameObject(OBJDB_OBJECT), debrisExplosion(nullptr), lifetime(0.0f), visible(true)
	{
	}

	~Debris()
	{
		if (debrisExplosion)
		{
			Explosion_Release(debrisExplosion);
		}
	}

	// IObjInspect: the debris type.
	int get_type(unsigned int& type) const override
	{
		type = OBJ_DEBRIS;
		return 0;
	}

	// A plain Common.dll object, opened with the archetype.
	void make_cobject(Archetype::Root* arch) override
	{
		create_cobject(CObject::COBJECT_MASK, arch);
		cobj->open(arch);
	}

	// Never found by id.
	bool find_cobject(const unsigned int&) override
	{
		return false;
	}

	void update(float dt) override;

	// GameObject's; culled (not seen enough, or beyond the LOD range) it is
	// marked.
	ObjectLod get_lod(ICamera* camera, const ObjectLod* forced) override
	{
		const ObjectLod lod = GameObject::get_lod(camera, forced);
		if (lod.visibility < VS_PARTIALLY_VISIBLE || lod.level >= 2)
		{
			visible = false;
		}
		return lod;
	}

	// Its type's explosion at the position (null: its own), else GameObject's
	// way.
	void explode(const Vector* position) override
	{
		if (debrisExplosion)
		{
			const Vector pos = position ? *position : get_position();
			actions.add(Explosion_CreateAction(debrisExplosion, this, pos));
		}
		else
		{
			GameObject::explode(position);
		}
	}

	void init(DebrisArch* type);

	int deathMethod;					// DebrisArch::DeathMethod
	float lifetimeMin;
	float lifetimeMax;
	Archetype::Explosion* debrisExplosion;	// its type's explosion (GameObject::explosion is the archetype's)
	float lifetime;						// the time left
	bool visible;						// false once the camera has culled it
};

// The types by nickname id, and the one for the unknown.
static std::map<unsigned int, DebrisArch> debrisArchs;
static DebrisArch defaultArch;

// Its type taken over: the death method, the lifetime, the explosion (held),
// the trail effect (attached to its instance, along its velocity at its
// centre of mass) and the drag (as damping: the linear by its mass, the
// angular by its moment of inertia); the zone it is in.
void Debris::init(DebrisArch* type)
{
	GameObject::on_created();

	deathMethod = type->deathMethod;
	lifetimeMin = type->lifetimeMin;
	lifetimeMax = type->lifetimeMax;

	debrisExplosion = nullptr;
	if (!type->explosion.IsEmpty())
	{
		debrisExplosion = Archetype::GetExplosion(type->explosion);
		if (debrisExplosion)
		{
			Explosion_AddRef(debrisExplosion);
		}
	}

	lifetime = RandRange(lifetimeMin, lifetimeMax);

	if (!type->trail.IsEmpty())
	{
		const Vector center = cobj->physical ? cobj->get_center_of_mass() : get_position();
		Transform transform(LookMatrix(get_velocity()), center);
		transform = get_transform().get_inverse() * transform;
		basicEffectFactory.create(type->trail, this, get_index(), transform, nullptr);
	}

	if (cobj->physical)
	{
		const float linear = type->linearDrag / cobj->get_mass();
		const Vector inertia = cobj->get_moment_of_inertia();
		PhySys::SetDamping(cobj, linear, Vector(type->angularDrag.x / inertia.x, type->angularDrag.y / inertia.y,
			type->angularDrag.z / inertia.z));
	}

	zone = StarSys_FindZone(get_position(), &zoneImmersion, nullptr);
}

// Each frame: its Common.dll object, its actions; when the lifetime is over
// (a vanishing one the camera has culled: once it has lived its shortest
// lifetime) it explodes or vanishes.
void Debris::update(float dt)
{
	cobj->update(dt, CObject::UPDATE_DEFAULT);
	GameObject::update(dt);

	if (lifetime > 0.0f)
	{
		lifetime -= dt;
		if (deathMethod == DebrisArch::VANISHING && !visible && lifetimeMax - lifetime > lifetimeMin)
		{
			lifetime = 0.0f;
		}
		if (lifetime <= 0.0f)
		{
			if (deathMethod == DebrisArch::EXPLODING)
			{
				explode(nullptr);
			}
			else if (deathMethod == DebrisArch::VANISHING)
			{
				set_vanished(true);
			}
		}
	}
}

GameObject* Debris_Create(CObject* part, DebrisArch* type)
{
	Debris* debris = new Debris;
	debris->CBase::cobject(part);
	debris->advise(true);
	debris->init(type);
	ObjDB_Add(debris, false);
	return debris;
}

GameObject* Debris_Create(Archetype::Root* arch, DebrisArch* type, const Vector& position)
{
	Debris* debris = new Debris;
	arch->load();
	arch->cliObj->load(true);
	debris->make_cobject(arch);
	arch->Release();

	CObject* cobj = CObject::cast(debris);
	cobj->set_position(position);

	PhySys::CreateParms parms;
	parms.mass = 1.0f;
	parms.system = StarSys_GetSystem();
	PhySys::BuildIVP_Real(cobj, parms);

	debris->init(type);
	ObjDB_Add(debris, false);
	return debris;
}

DebrisArch* Debris_FindArch(const unsigned int& id)
{
	auto it = debrisArchs.find(id);
	return it != debrisArchs.end() ? &it->second : nullptr;
}

DebrisArch* Debris_DefaultArch()
{
	return &defaultArch;
}

// A [Debris] section; a nickname that is known already is dropped (with a
// warning unless quiet). True: a new type.
static bool ReadArch(INI_Reader& ini, bool quiet)
{
	DebrisArch arch;
	ID_String nickname;

	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("trail"))
		{
			arch.trail = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("lifetime"))
		{
			arch.lifetimeMin = ini.get_value_float(0);
			if (!ini.is_value_empty(1))
			{
				arch.lifetimeMax = (std::max)(arch.lifetimeMin, ini.get_value_float(1));
			}
			else
			{
				arch.lifetimeMax = arch.lifetimeMin;
			}
		}
		else if (ini.is_value("explosion"))
		{
			arch.explosion = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("death_method"))
		{
			const TString<16> method(ini.get_value_string());
			if (!_stricmp(method, "exploding"))
			{
				arch.deathMethod = DebrisArch::EXPLODING;
			}
			else if (!_stricmp(method, "vanishing"))
			{
				arch.deathMethod = DebrisArch::VANISHING;
			}
		}
		else if (ini.is_value("linear_drag"))
		{
			arch.linearDrag = ini.get_value_float(0);
		}
		else if (ini.is_value("angular_drag"))
		{
			arch.angularDrag = Vector(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
		}
	}

	if (nickname.IsEmpty())
	{
		return false;
	}

	if (!debrisArchs.emplace(nickname.id, arch).second)
	{
		if (!quiet)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Duplicate [Debris] name(%s).  First kept, second ignored!",
				__FILE__, __LINE__, nickname.get_string());
		}
		return false;
	}
	return true;
}

int Debris_Load(const char* file, bool quiet)
{
	const size_t count = debrisArchs.size();

	INI_Reader ini;
	if (ini.open(file, false))
	{
		while (ini.read_header())
		{
			if (ini.is_header("Debris"))
			{
				ReadArch(ini, quiet);
			}
		}
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Failed to open debris file[%s].", __FILE__, __LINE__, file);
	}

	return static_cast<int>(debrisArchs.size() - count);
}

void Debris_Shutdown()
{
	debrisArchs.clear();
}
