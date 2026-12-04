#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <iterator>
#include <map>
#include <vector>

#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <ReadFile/FileSys.h>

#include "Archetype.h"
#include "CollisionGroupDesc.h"
#include "Common.h"
#include "CommonInternal.h"
#include "INI_Reader.h"
#include "IObjInspect.h"
#include "PhyArch.h"
#include "SubObjectID.h"

/*
 * Archetype.cpp
 *
 * The archetypes: the databases of simples, equipment, ships, solars,
 * asteroids, dynamic asteroids and missile motors by id, the loaders of the
 * archetype ini files, the small ids the network code sends instead of
 * archetype ids, and the members of the archetype classes (their read() of
 * one ini value, redefine() for a later section of the same nickname, the
 * engine archetype and surfaces of load()). The explosions are in
 * Explosion.cpp.
 *
 * A section that names an archetype already known redefines the first one
 * (ships and equipment only when the loader is asked to; solars and motors
 * always) and is deleted; 'inherit' copies a known archetype first (the new
 * one keeps its client object and nickname).
 */

using namespace Archetype;

namespace
{
	// The object type bits (Root::type) of the "type" values.
	enum ObjectTypeBits : unsigned int
	{
		OBJECT_MOON = 0x1,
		OBJECT_PLANET = 0x2,
		OBJECT_SUN = 0x4,
		OBJECT_BLACKHOLE = 0x8,
		OBJECT_SATELLITE = 0x10,
		OBJECT_DOCKING_RING = 0x20,
		OBJECT_JUMP_GATE = 0x40,
		OBJECT_TRADELANE_RING = 0x80,
		OBJECT_STATION = 0x100,
		OBJECT_WAYPOINT = 0x200,
		OBJECT_AIRLOCK_GATE = 0x400,
		OBJECT_JUMP_HOLE = 0x800,
		OBJECT_WEAPONS_PLATFORM = 0x1000,
		OBJECT_DESTROYABLE_DEPOT = 0x2000,
		OBJECT_NON_TARGETABLE = 0x4000,
		OBJECT_MISSION_SATELLITE = 0x8000,
		OBJECT_FIGHTER = 0x10000,
		OBJECT_FREIGHTER = 0x20000,
		OBJECT_GUNBOAT = 0x40000,
		OBJECT_CRUISER = 0x80000,
		OBJECT_TRANSPORT = 0x100000,
		OBJECT_CAPITAL = 0x200000,
		OBJECT_MINING = 0x400000,
		OBJECT_GUIDED = 0x1000000,
		OBJECT_BULLET = 0x2000000,
		OBJECT_MINE = 0x4000000,
		OBJECT_LOOT = 0x10000000,
		OBJECT_ASTEROID = 0x20000000,
		OBJECT_DYNAMIC_ASTEROID = 0x40000000,		// (no "type" name)
	};

	// A name an ini value may have and what it stands for.
	template <class T>
	struct NameValue
	{
		const char* name;
		T value;
	};

	// The value of 'name' in the table (case-insensitive); false when it has
	// none.
	template <class T, size_t N>
	bool FindName(const NameValue<T> (&table)[N], const char* name, T& value)
	{
		for (const NameValue<T>& entry : table)
		{
			if (entry.name && !_stricmp(name, entry.name))
			{
				value = entry.value;
				return true;
			}
		}
		return false;
	}

	// type (Root::read).
	const NameValue<unsigned int> OBJECT_TYPES[] =
	{
		{ "NONE", 0 },
		{ "MOON", OBJECT_MOON },
		{ "PLANET", OBJECT_PLANET },
		{ "SUN", OBJECT_SUN },
		{ "ASTEROID", OBJECT_ASTEROID },
		{ "BLACKHOLE", OBJECT_BLACKHOLE },
		{ "SATELLITE", OBJECT_SATELLITE },
		{ "DOCKING_RING", OBJECT_DOCKING_RING },
		{ "JUMP_GATE", OBJECT_JUMP_GATE },
		{ "JUMP_HOLE", OBJECT_JUMP_HOLE },
		{ "WEAPONS_PLATFORM", OBJECT_WEAPONS_PLATFORM },
		{ "DESTROYABLE_DEPOT", OBJECT_DESTROYABLE_DEPOT },
		{ "NON_TARGETABLE", OBJECT_NON_TARGETABLE },
		{ "MISSION_SATELLITE", OBJECT_MISSION_SATELLITE },
		{ "AIRLOCK_GATE", OBJECT_AIRLOCK_GATE },
		{ "TRADELANE_RING", OBJECT_TRADELANE_RING },
		{ "STATION", OBJECT_STATION },
		{ "WAYPOINT", OBJECT_WAYPOINT },
		{ "FIGHTER", OBJECT_FIGHTER },
		{ "FREIGHTER", OBJECT_FREIGHTER },
		{ "GUNBOAT", OBJECT_GUNBOAT },
		{ "CRUISER", OBJECT_CRUISER },
		{ "TRANSPORT", OBJECT_TRANSPORT },
		{ "CAPITAL", OBJECT_CAPITAL },
		{ "MINING", OBJECT_MINING },
		{ "GUIDED", OBJECT_GUIDED },
		{ "MINE", OBJECT_MINE },
		{ "LOOT", OBJECT_LOOT },
		{ "BULLET", OBJECT_BULLET },
	};

	// The equipment classes of a collision group's linked_equip.
	const NameValue<unsigned int> EQUIPMENT_TYPES[] =
	{
		{ "scanner", 0x80000 },
		{ "engine", 0x20000 },
		{ "weapon", 0x80 },
		{ "shield", 0x100 },
		{ "thruster", 0x400 },
		{ "power", 0x40000 },
		{ "light", 0x1 },
		{ "tractor", 0x100000 },
		{ "attached_fx", 0x2 },
		{ "internal_fx", 0x400000 },
		{ "tradelane", 0x800000 },
		{ "repairdroid", 0x200000 },
		{ "cloaking_device", 0x1000 },
		{ "armor", 0x1000000 },
	};

	// The part types of a collision group's type.
	const NameValue<unsigned int> PART_TYPES[] =
	{
		{ "Fin", 0x2 },
		{ "Top_Fin", 0x4 },
		{ "Port_Fin", 0x8 },
		{ "Starboard_Fin", 0x10 },
		{ "Port_Wing", 0x20 },
		{ "Starboard_Wing", 0x40 },
		{ "Middle_Wing", 0x80 },
		{ "Engine", 0x100 },
		{ "Port_Engine", 0x200 },
		{ "Middle_Engine", 0x400 },
		{ "Starboard_Engine", 0x800 },
		{ "Top_Engine", 0x1000 },
		{ "Bottom_Engine", 0x2000 },
		{ "Spoiler", 0x4000 },
		{ "Tail", 0x8000 },
		{ "Port_Side_Panel", 0x10000 },
		{ "Starboard_Side_Panel", 0x20000 },
		{ "Port_Arm", 0x40000 },
		{ "Starboard_Arm", 0x80000 },
	};

	// The dock types of docking_sphere.
	const NameValue<int> DOCK_TYPES[] =
	{
		{ "berth", TERMINAL_BERTH },
		{ "moor_small", TERMINAL_MOOR_SMALL },
		{ "moor_medium", TERMINAL_MOOR_MEDIUM },
		{ "moor_large", TERMINAL_MOOR_LARGE },
		{ "ring", TERMINAL_RING },
		{ "pad", TERMINAL_RING },
		{ "jump", TERMINAL_JUMP },
		{ "airlock", TERMINAL_AIRLOCK },
	};

	// The hardpoint types of hp_type, hp_gun_type and hp_shield_type.
	const NameValue<HpAttachmentType> HP_TYPES[] =
	{
		{ "hp_gun", HP_GUN },
		{ "hp_shield_generator", HP_SHIELD_GENERATOR },
		{ "hp_fighter_shield_generator", HP_FIGHTER_SHIELD_GENERATOR },
		{ "hp_elite_shield_generator", HP_ELITE_SHIELD_GENERATOR },
		{ "hp_freighter_shield_generator", HP_FREIGHTER_SHIELD_GENERATOR },
		{ "hp_thruster", HP_THRUSTER },
		{ "hp_torpedo", HP_TORPEDO },
		{ "hp_mine_dropper", HP_MINE_DROPPER },
		{ "hp_turret", HP_TURRET },
		{ "hp_countermeasure_dropper", HP_COUNTERMEASURE_DROPPER },
		{ "hp_cargo_pod", HP_CARGO_POD },
		{ "hp_gun_special_1", HP_GUN_SPECIAL_1 },
		{ "hp_gun_special_2", HP_GUN_SPECIAL_2 },
		{ "hp_gun_special_3", HP_GUN_SPECIAL_3 },
		{ "hp_gun_special_4", HP_GUN_SPECIAL_4 },
		{ "hp_gun_special_5", HP_GUN_SPECIAL_5 },
		{ "hp_gun_special_6", HP_GUN_SPECIAL_6 },
		{ "hp_gun_special_7", HP_GUN_SPECIAL_7 },
		{ "hp_gun_special_8", HP_GUN_SPECIAL_8 },
		{ "hp_gun_special_9", HP_GUN_SPECIAL_9 },
		{ "hp_gun_special_10", HP_GUN_SPECIAL_10 },
		{ "hp_turret_special_1", HP_TURRET_SPECIAL_1 },
		{ "hp_turret_special_2", HP_TURRET_SPECIAL_2 },
		{ "hp_turret_special_3", HP_TURRET_SPECIAL_3 },
		{ "hp_turret_special_4", HP_TURRET_SPECIAL_4 },
		{ "hp_turret_special_5", HP_TURRET_SPECIAL_5 },
		{ "hp_turret_special_6", HP_TURRET_SPECIAL_6 },
		{ "hp_turret_special_7", HP_TURRET_SPECIAL_7 },
		{ "hp_turret_special_8", HP_TURRET_SPECIAL_8 },
		{ "hp_turret_special_9", HP_TURRET_SPECIAL_9 },
		{ "hp_turret_special_10", HP_TURRET_SPECIAL_10 },
		{ "hp_torpedo_special_1", HP_TORPEDO_SPECIAL_1 },
		{ "hp_torpedo_special_2", HP_TORPEDO_SPECIAL_2 },
		{ "hp_fighter_shield_special_1", HP_FIGHTER_SHIELD_SPECIAL_1 },
		{ "hp_fighter_shield_special_2", HP_FIGHTER_SHIELD_SPECIAL_2 },
		{ "hp_fighter_shield_special_3", HP_FIGHTER_SHIELD_SPECIAL_3 },
		{ "hp_fighter_shield_special_4", HP_FIGHTER_SHIELD_SPECIAL_4 },
		{ "hp_fighter_shield_special_5", HP_FIGHTER_SHIELD_SPECIAL_5 },
		{ "hp_fighter_shield_special_6", HP_FIGHTER_SHIELD_SPECIAL_6 },
		{ "hp_fighter_shield_special_7", HP_FIGHTER_SHIELD_SPECIAL_7 },
		{ "hp_fighter_shield_special_8", HP_FIGHTER_SHIELD_SPECIAL_8 },
		{ "hp_fighter_shield_special_9", HP_FIGHTER_SHIELD_SPECIAL_9 },
		{ "hp_fighter_shield_special_10", HP_FIGHTER_SHIELD_SPECIAL_10 },
		{ "hp_elite_shield_special_1", HP_ELITE_SHIELD_SPECIAL_1 },
		{ "hp_elite_shield_special_2", HP_ELITE_SHIELD_SPECIAL_2 },
		{ "hp_elite_shield_special_3", HP_ELITE_SHIELD_SPECIAL_3 },
		{ "hp_elite_shield_special_4", HP_ELITE_SHIELD_SPECIAL_4 },
		{ "hp_elite_shield_special_5", HP_ELITE_SHIELD_SPECIAL_5 },
		{ "hp_elite_shield_special_6", HP_ELITE_SHIELD_SPECIAL_6 },
		{ "hp_elite_shield_special_7", HP_ELITE_SHIELD_SPECIAL_7 },
		{ "hp_elite_shield_special_8", HP_ELITE_SHIELD_SPECIAL_8 },
		{ "hp_elite_shield_special_9", HP_ELITE_SHIELD_SPECIAL_9 },
		{ "hp_elite_shield_special_10", HP_ELITE_SHIELD_SPECIAL_10 },
		{ "hp_freighter_shield_special_1", HP_FREIGHTER_SHIELD_SPECIAL_1 },
		{ "hp_freighter_shield_special_2", HP_FREIGHTER_SHIELD_SPECIAL_2 },
		{ "hp_freighter_shield_special_3", HP_FREIGHTER_SHIELD_SPECIAL_3 },
		{ "hp_freighter_shield_special_4", HP_FREIGHTER_SHIELD_SPECIAL_4 },
		{ "hp_freighter_shield_special_5", HP_FREIGHTER_SHIELD_SPECIAL_5 },
		{ "hp_freighter_shield_special_6", HP_FREIGHTER_SHIELD_SPECIAL_6 },
		{ "hp_freighter_shield_special_7", HP_FREIGHTER_SHIELD_SPECIAL_7 },
		{ "hp_freighter_shield_special_8", HP_FREIGHTER_SHIELD_SPECIAL_8 },
		{ "hp_freighter_shield_special_9", HP_FREIGHTER_SHIELD_SPECIAL_9 },
		{ "hp_freighter_shield_special_10", HP_FREIGHTER_SHIELD_SPECIAL_10 },
	};

	// The hardpoint types a gun fits when its hp_gun_type lists none.
	const HpAttachmentType GUN_HP_TYPES[] =
	{
		HP_GUN,
		HP_GUN_SPECIAL_1, HP_GUN_SPECIAL_2, HP_GUN_SPECIAL_3, HP_GUN_SPECIAL_4, HP_GUN_SPECIAL_5,
		HP_GUN_SPECIAL_6, HP_GUN_SPECIAL_7, HP_GUN_SPECIAL_8, HP_GUN_SPECIAL_9, HP_GUN_SPECIAL_10,
		HP_TURRET_SPECIAL_1, HP_TURRET_SPECIAL_2, HP_TURRET_SPECIAL_3, HP_TURRET_SPECIAL_4, HP_TURRET_SPECIAL_5,
		HP_TURRET_SPECIAL_6, HP_TURRET_SPECIAL_7, HP_TURRET_SPECIAL_8, HP_TURRET_SPECIAL_9, HP_TURRET_SPECIAL_10,
		HP_TORPEDO_SPECIAL_1, HP_TORPEDO_SPECIAL_2,
	};

	const int NUM_GUN_HP_TYPES = static_cast<int>(std::size(GUN_HP_TYPES));

	// The hardpoint types a shield generator fits when its hp_shield_type
	// lists none.
	const HpAttachmentType SHIELD_HP_TYPES[] =
	{
		HP_SHIELD_GENERATOR, HP_FIGHTER_SHIELD_GENERATOR, HP_ELITE_SHIELD_GENERATOR, HP_FREIGHTER_SHIELD_GENERATOR,
		HP_FIGHTER_SHIELD_SPECIAL_1, HP_FIGHTER_SHIELD_SPECIAL_2, HP_FIGHTER_SHIELD_SPECIAL_3,
		HP_FIGHTER_SHIELD_SPECIAL_4, HP_FIGHTER_SHIELD_SPECIAL_5, HP_FIGHTER_SHIELD_SPECIAL_6,
		HP_FIGHTER_SHIELD_SPECIAL_7, HP_FIGHTER_SHIELD_SPECIAL_8, HP_FIGHTER_SHIELD_SPECIAL_9,
		HP_FIGHTER_SHIELD_SPECIAL_10,
		HP_ELITE_SHIELD_SPECIAL_1, HP_ELITE_SHIELD_SPECIAL_2, HP_ELITE_SHIELD_SPECIAL_3,
		HP_ELITE_SHIELD_SPECIAL_4, HP_ELITE_SHIELD_SPECIAL_5, HP_ELITE_SHIELD_SPECIAL_6,
		HP_ELITE_SHIELD_SPECIAL_7, HP_ELITE_SHIELD_SPECIAL_8, HP_ELITE_SHIELD_SPECIAL_9,
		HP_ELITE_SHIELD_SPECIAL_10,
		HP_FREIGHTER_SHIELD_SPECIAL_1, HP_FREIGHTER_SHIELD_SPECIAL_2, HP_FREIGHTER_SHIELD_SPECIAL_3,
		HP_FREIGHTER_SHIELD_SPECIAL_4, HP_FREIGHTER_SHIELD_SPECIAL_5, HP_FREIGHTER_SHIELD_SPECIAL_6,
		HP_FREIGHTER_SHIELD_SPECIAL_7, HP_FREIGHTER_SHIELD_SPECIAL_8, HP_FREIGHTER_SHIELD_SPECIAL_9,
		HP_FREIGHTER_SHIELD_SPECIAL_10,
	};

	const int NUM_SHIELD_HP_TYPES = static_cast<int>(std::size(SHIELD_HP_TYPES));

	// The hardpoint type of a name (HP_NONE: unknown).
	HpAttachmentType DecodeHpType(const char* name)
	{
		HpAttachmentType type;
		return FindName(HP_TYPES, name, type) ? type : HP_NONE;
	}

	// The defaults of the ship values.
	const float SHIP_LINEAR_DRAG = 100.0f;
	const float SHIP_ANGULAR_DRAG = 0.75f;
	const float SHIP_STEERING_TORQUE = 2000.0f;

	// The small ids (1, 2, ...) of the archetype ids, in the order the
	// databases first saw them, and the ids by small id - 1. Never cleared.
	std::map<unsigned int, unsigned short> largeToSmall;
	std::vector<unsigned int> smallToLarge;

	// The archetypes of one kind by id. The database owns them.
	template <class T>
	struct ArchDB
	{
		// The archetype of an id (null, and an error when 'report' is set,
		// when there is none).
		T* Get(unsigned int id, bool report = true) const
		{
			const auto it = map.find(id);
			if (it == map.end())
			{
				if (report)
				{
					COMMON_ERROR("ArchDB::Get(%u) failed", id);
				}
				return nullptr;
			}
			return it->second;
		}

		// The archetype of a nickname (null and an error when there is none).
		T* Get(const ID_String& name) const
		{
			const unsigned int id = name.get_id();
			const auto it = map.find(id);
			if (it == map.end())
			{
				COMMON_ERROR("ArchDB::Get(%s) failed. ID=%d", name.get_string(), id);
				return nullptr;
			}
			return it->second;
		}

		unsigned int Count() const
		{
			return static_cast<unsigned int>(map.size());
		}

		// The id of the index-th archetype in id order (0 when there are not
		// that many).
		unsigned int GetId(unsigned int index) const
		{
			if (index >= map.size())
			{
				return 0;
			}
			return std::next(map.begin(), index)->first;
		}

		// Enters the archetype under the nickname, and gives the nickname a
		// small id the first time any database sees it. False when the
		// nickname is empty (an error) or taken.
		bool Add(T* arch, const ID_String& name, const char* kind)
		{
			const unsigned int id = name.id;
			if (!id)
			{
				COMMON_ERROR("Loaded '%s' has no nickname .. not adding to database.\n", kind);
				return false;
			}
			if (!map.insert(std::make_pair(id, arch)).second)
			{
				return false;
			}
			if (largeToSmall.find(id) == largeToSmall.end())
			{
				smallToLarge.push_back(id);
				largeToSmall.insert(std::make_pair(id, static_cast<unsigned short>(smallToLarge.size())));
			}
			return true;
		}

		// Hands every archetype to the enumerator until it returns false.
		void Enum(ArchEnumerator* enumerator) const
		{
			for (const auto& entry : map)
			{
				if (!enumerator->enumerate(entry.second))
				{
					break;
				}
			}
		}

		std::map<unsigned int, T*> map;
	};

	ArchDB<Root> simples;
	ArchDB<Equipment> equipment;
	ArchDB<Ship> ships;
	ArchDB<Solar> solars;
	ArchDB<Asteroid> asteroids;
	ArchDB<DynamicAsteroid> dynamicAsteroids;
	ArchDB<MotorData> motors;

	// Adds the archetype under its nickname and, when it was added, tells its
	// client object.
	template <class T>
	bool AddArchetype(ArchDB<T>& db, T* arch, const char* kind)
	{
		if (!db.Add(arch, arch->archID, kind))
		{
			return false;
		}
		if (arch->cliObj)
		{
			arch->cliObj->set_archetype(arch);
		}
		return true;
	}

	// Releases every archetype of the database until it is unloaded (the
	// references that were left go to 'warn'), deletes it and empties the
	// database.
	template <class T, class Warn>
	void FreeArchetypes(ArchDB<T>& db, Warn warn)
	{
		for (const auto& entry : db.map)
		{
			T* arch = entry.second;
			if (!arch)
			{
				continue;
			}
			int count = 0;
			while (arch->is_loaded())
			{
				arch->Release();
				count++;
			}
			if (count != 0)
			{
				warn(arch, count);
			}
			delete arch;
		}
		db.map.clear();
	}

	// A [Simple] section: entered under its nickname, or - a nickname already
	// known - redefining the known one when 'redefine' is set.
	void LoadSimple(INI_Reader& ini, bool redefine, ICliObjFactory* factory)
	{
		ICliObj* cli = nullptr;
		if (factory)
		{
			factory->create(ROOT, &cli);
		}

		Root* arch = new Root(cli);
		while (ini.read_value())
		{
			arch->read(ini);
		}

		if (AddArchetype(simples, arch, "Simple"))
		{
			return;
		}
		if (!arch->archID.id)
		{
			// (Add reported the missing nickname.)
		}
		else if (redefine)
		{
			simples.Get(arch->archID)->redefine(*arch);
		}
		else
		{
			COMMON_WARNING("[Simple] nickname = %s value is not unique. Aborted second version.", arch->archID.get_string());
		}
		delete arch;
	}

	// One damage object key of a collision group. A hardpoint completes the
	// last entry when that has none yet, an archetype the last entry when
	// that has none; otherwise a new entry is started.
	void AddDamageHp(DamageObjInfoList& list, const char* hardpoint)
	{
		if (!list.empty() && *list.back().dmgHp.value == '\0')
		{
			list.back().dmgHp = hardpoint;
		}
		else
		{
			DamageObjInfo info;
			info.dmgHp = hardpoint;
			list.push_back(info);
		}
	}

	void AddDamageObj(DamageObjInfoList& list, const char* arch)
	{
		if (!list.empty() && list.back().dmgObj.IsEmpty())
		{
			list.back().dmgObj = arch;
		}
		else
		{
			DamageObjInfo info;
			info.dmgObj = arch;
			list.push_back(info);
		}
	}

	// The damage object keys of a collision group: dmg_hp / dmg_obj for the
	// objects on the parent, group_dmg_hp / group_dmg_obj for the group's own.
	bool ReadDamageObj(INI_Reader& ini, DamageObjInfoList& parent_objs, DamageObjInfoList& group_objs)
	{
		if (ini.is_value("dmg_hp"))
		{
			AddDamageHp(parent_objs, ini.get_value_string());
		}
		else if (ini.is_value("dmg_obj"))
		{
			AddDamageObj(parent_objs, ini.get_value_string());
		}
		else if (ini.is_value("group_dmg_hp"))
		{
			AddDamageHp(group_objs, ini.get_value_string());
		}
		else if (ini.is_value("group_dmg_obj"))
		{
			AddDamageObj(group_objs, ini.get_value_string());
		}
		else
		{
			return false;
		}
		return true;
	}

	// A [CollisionGroup] section of a ship or solar: the group is appended to
	// the archetype's groups.
	void ReadCollisionGroup(INI_Reader& ini, EqObj* arch, unsigned short id)
	{
		CollisionGroup* group = new CollisionGroup;
		group->id = id;

		while (ini.read_value())
		{
			if (ini.is_value("obj"))
			{
				group->obj = ini.get_value_string();
			}
			else if (ini.is_value("type"))
			{
				unsigned int type;
				group->type = FindName(PART_TYPES, ini.get_value_string(), type) ? type : 1;
			}
			else if (ini.is_value("hit_pts"))
			{
				group->hitPts = ini.get_value_int(0);
			}
			else if (ini.is_value("separable"))
			{
				// (The key alone: its value is not read.)
				group->separable = true;
			}
			else if (ini.is_value("destroy_parent"))
			{
				group->destroyParent = ini.is_value_empty(0) ? true : ini.get_value_bool(0);
			}
			else if (ini.is_value("root_health_proxy"))
			{
				group->rootHealthProxy = ini.get_value_bool(0);
			}
			else if (ini.is_value("parent_impulse"))
			{
				group->parentImpulse = ini.get_value_float(0);
			}
			else if (ini.is_value("child_impulse"))
			{
				group->childImpulse = ini.get_value_float(0);
			}
			else if (ini.is_value("mass"))
			{
				group->mass = ini.get_value_float(0);
			}
			else if (ini.is_value("rotation_inertia"))
			{
				group->rotationInertia = ini.get_vector();
				group->hasRotationInertia = true;
			}
			else if (ini.is_value("separation_explosion"))
			{
				group->separationExplosion = ini.get_value_string();
			}
			else if (ini.is_value("debris_type"))
			{
				group->debrisType = ini.get_value_string();
			}
			else if (ReadDamageObj(ini, group->parentDmgObjs, group->groupDmgObjs))
			{
			}
			else if (ini.is_value("explosion_resistance"))
			{
				group->explosionResistance = ini.get_value_float(0);
			}
			else if (ini.is_value("fuse"))
			{
				FuseIgnition fuse;
				fuse.fuse = ini.get_value_string(0);
				fuse.fuseT = ini.get_value_float(1);
				fuse.hitPts = ini.get_value_float(2);
				group->fuses.push_back(fuse);
			}
			else if (ini.is_value("linked_equip"))
			{
				unsigned int type;
				group->linkedEquipType = FindName(EQUIPMENT_TYPES, ini.get_value_string(0), type) ? type : 0;
				group->linkedEquipDamage = ini.get_value_float(1);
			}
		}

		if (!group->parentDmgObjs.IsValid())
		{
			COMMON_WARNING("Unmatched dmg_obj or dmg_hp values for Group[%s].  No damage objects will be attached.", group->obj.get_string());
			group->parentDmgObjs.clear();
		}
		if (!group->groupDmgObjs.IsValid())
		{
			COMMON_WARNING("Unmatched group_dmg_obj or group_dmg_hp values for Group[%s].  No damage objects will be attached.", group->obj.get_string());
			group->groupDmgObjs.clear();
		}

		CollisionGroup** link = &arch->collisionGroups;
		while (*link)
		{
			link = &(*link)->next;
		}
		*link = group;
	}

	// The 'inherit' of an equipment archetype: the values of another
	// archetype of the same class. The archetype keeps its client object
	// (which copies the other's) and its nickname.
	template <class T>
	void Assign(Equipment* arch, const Equipment* base)
	{
		*static_cast<T*>(arch) = *static_cast<const T*>(base);
	}

	void InheritEquipment(Equipment* arch, const Equipment* base)
	{
		const AClassType type = arch->get_class_type();
		if (type != base->get_class_type())
		{
			return;
		}

		// The assignment releases the archetype's client object and takes the
		// other's; the reference taken here is the one released then.
		ICliObj* cli = arch->cliObj;
		if (cli)
		{
			cli->AddRef();
			cli->copy(base->cliObj);
		}

		const ID_String nickname = arch->archID;

		// (No section creates the base classes Equipment, AttachedEquipment
		// and Projectile.)
		switch (type)
		{
		case LOOT_CRATE:				Assign<LootCrate>(arch, base); break;
		case COMMODITY:					Assign<Commodity>(arch, base); break;
		case POWER:						Assign<Power>(arch, base); break;
		case ENGINE:					Assign<Engine>(arch, base); break;
		case ARMOR:						Assign<Armor>(arch, base); break;
		case SHIELD:					Assign<Shield>(arch, base); break;
		case CARGO_POD:					Assign<CargoPod>(arch, base); break;
		case SHIELD_GENERATOR:			Assign<ShieldGenerator>(arch, base); break;
		case THRUSTER:					Assign<Thruster>(arch, base); break;
		case LAUNCHER:					Assign<Launcher>(arch, base); break;
		case GUN:						Assign<Gun>(arch, base); break;
		case MINE_DROPPER:				Assign<MineDropper>(arch, base); break;
		case COUNTER_MEASURE_DROPPER:	Assign<CounterMeasureDropper>(arch, base); break;
		case SCANNER:					Assign<Scanner>(arch, base); break;
		case LIGHT:						Assign<Light>(arch, base); break;
		case TRACTOR:					Assign<Tractor>(arch, base); break;
		case ATTACHED_FX_EQUIP:			Assign<AttachedFXEquip>(arch, base); break;
		case INTERNAL_FX_EQUIP:			Assign<InternalFXEquip>(arch, base); break;
		case TRADE_LANE_EQUIP:			Assign<TradeLaneEquip>(arch, base); break;
		case REPAIR_DROID:				Assign<RepairDroid>(arch, base); break;
		case REPAIR_KIT:				Assign<RepairKit>(arch, base); break;
		case SHIELD_BATTERY:			Assign<ShieldBattery>(arch, base); break;
		case CLOAKING_DEVICE:			Assign<CloakingDevice>(arch, base); break;
		case MUNITION:					Assign<Munition>(arch, base); break;
		case MINE:						Assign<Mine>(arch, base); break;
		case COUNTER_MEASURE:			Assign<CounterMeasure>(arch, base); break;
		default:						break;
		}

		arch->archID = nickname;
		if (arch->cliObj)
		{
			arch->cliObj->Release();
		}
		arch->cliObj = cli;
	}

	// The equipment sections of an equipment file: the header, the class
	// and how to make one.
	struct EquipmentSection
	{
		const char* header;
		AClassType type;
		Equipment* (*create)(ICliObj* cli);
	};

	template <class T>
	Equipment* CreateEquipment(ICliObj* cli)
	{
		return new T(cli);
	}

	const EquipmentSection EQUIPMENT_SECTIONS[] =
	{
		{ "LootCrate", LOOT_CRATE, CreateEquipment<LootCrate> },
		{ "Commodity", COMMODITY, CreateEquipment<Commodity> },
		{ "Power", POWER, CreateEquipment<Power> },
		{ "Engine", ENGINE, CreateEquipment<Engine> },
		{ "Armor", ARMOR, CreateEquipment<Armor> },
		{ "Shield", SHIELD, CreateEquipment<Shield> },
		{ "ShieldGenerator", SHIELD_GENERATOR, CreateEquipment<ShieldGenerator> },
		{ "Thruster", THRUSTER, CreateEquipment<Thruster> },
		{ "Gun", GUN, CreateEquipment<Gun> },
		{ "MineDropper", MINE_DROPPER, CreateEquipment<MineDropper> },
		{ "CounterMeasureDropper", COUNTER_MEASURE_DROPPER, CreateEquipment<CounterMeasureDropper> },
		{ "Scanner", SCANNER, CreateEquipment<Scanner> },
		{ "Light", LIGHT, CreateEquipment<Light> },
		{ "Tractor", TRACTOR, CreateEquipment<Tractor> },
		{ "CargoPod", CARGO_POD, CreateEquipment<CargoPod> },
		{ "AttachedFX", ATTACHED_FX_EQUIP, CreateEquipment<AttachedFXEquip> },
		{ "InternalFX", INTERNAL_FX_EQUIP, CreateEquipment<InternalFXEquip> },
		{ "TradeLane", TRADE_LANE_EQUIP, CreateEquipment<TradeLaneEquip> },
		{ "RepairDroid", REPAIR_DROID, CreateEquipment<RepairDroid> },
		{ "RepairKit", REPAIR_KIT, CreateEquipment<RepairKit> },
		{ "ShieldBattery", SHIELD_BATTERY, CreateEquipment<ShieldBattery> },
		{ "CloakingDevice", CLOAKING_DEVICE, CreateEquipment<CloakingDevice> },
		{ "Munition", MUNITION, CreateEquipment<Munition> },
		{ "Mine", MINE, CreateEquipment<Mine> },
		{ "CounterMeasure", COUNTER_MEASURE, CreateEquipment<CounterMeasure> },
	};
}

// The object type bits of a type name; 0 and a warning for an unknown one.
unsigned int DecodeType(const char* name)
{
	unsigned int type;
	if (FindName(OBJECT_TYPES, name, type))
	{
		return type;
	}
	COMMON_WARNING("unknown OBJECT_TYPE = '%s'\n", name);
	return 0;
}

//-----------------------------------------------------------------------------
// The databases
//-----------------------------------------------------------------------------

unsigned int Archetype::GetIdCount(AClassType type)
{
	switch (type)
	{
	case ROOT:
		return simples.Count();
	case EQUIPMENT:
		return equipment.Count();
	case SHIP:
		return ships.Count();
	case SOLAR:
		return solars.Count();
	case ASTEROID:
		return asteroids.Count();
	case DYNAMIC_ASTEROID:
		return dynamicAsteroids.Count();
	default:
		return 0;
	}
}

// -1 for a class without a database.
unsigned int Archetype::GetId(AClassType type, unsigned int index)
{
	switch (type)
	{
	case ROOT:
		return simples.GetId(index);
	case EQUIPMENT:
		return equipment.GetId(index);
	case SHIP:
		return ships.GetId(index);
	case SOLAR:
		return solars.GetId(index);
	case ASTEROID:
		return asteroids.GetId(index);
	case DYNAMIC_ASTEROID:
		return dynamicAsteroids.GetId(index);
	default:
		return static_cast<unsigned int>(-1);
	}
}

// 0 for an id no database has seen.
unsigned short Archetype::LargeIDToSmallID(unsigned int id)
{
	const auto it = largeToSmall.find(id);
	return it != largeToSmall.end() ? it->second : 0;
}

// Small ids start at 1.
unsigned int Archetype::SmallIDToLargeID(unsigned short id)
{
	if (id != 0 && id <= smallToLarge.size())
	{
		return smallToLarge[id - 1];
	}
	return 0;
}

// A ship's, a solar's or an equipment's hit points (looked up in that
// order), else 1.
int Archetype::GetArchMaxHitPts(unsigned int id)
{
	if (const Root* arch = ships.Get(id, false))
	{
		return static_cast<int>(arch->hitPoints);
	}
	if (const Root* arch = solars.Get(id, false))
	{
		return static_cast<int>(arch->hitPoints);
	}
	if (const Root* arch = equipment.Get(id, false))
	{
		return static_cast<int>(arch->hitPoints);
	}
	return 1;
}

// The script set and the engine archetype of an archetype's file system,
// each only when asked for and not loaded yet.
bool Archetype::Load(IFileSystem* file_system, ARCHETYPE_INDEX* archetype, SCRIPT_SET_ARCH* script)
{
	if (DALib::Anim && script && *script == -1)
	{
		*script = DALib::Anim->create_script_set_arch(file_system);
	}

	if (archetype)
	{
		char name[256];
		file_system->GetFileName(name, sizeof(name));
		*archetype = DALib::Engine->get_archetype_by_name(PartName(name));
		if (*archetype == -1)
		{
			*archetype = DALib::Engine->create_archetype(PartName(name), file_system);
		}
	}
	return true;
}

// The same from the archetype's file. Without a script asked for, an engine
// archetype of that name that is already loaded is enough.
bool Archetype::Load(const char* file, ARCHETYPE_INDEX* archetype, SCRIPT_SET_ARCH* script)
{
	if (archetype && !script)
	{
		*archetype = DALib::Engine->get_archetype_by_name(PartName(file));
		if (*archetype != -1)
		{
			return true;
		}
	}

	COMPTR<IFileSystem> file_system;
	DAFILEDESC desc(file, "FileSystem");
	if (DALib::Data->CreateInstance(&desc, file_system) != GR_OK)
	{
		COMMON_WARNING("failed to open archetype (%s) file system\n", file);
		return false;
	}
	return Load(file_system, archetype, script);
}

//-----------------------------------------------------------------------------
// Root
//-----------------------------------------------------------------------------

Archetype::Root::Root(ICliObj* cli) : cliObj(cli), type(0), idsName(0), idsInfo(0), hitPoints(100.0f), mass(1.0f),
	explosionResistance(1.0f), rotationInertia(0.0f, 0.0f, 0.0f), hasRotationInertia(false), phantomPhysics(false),
	refCount(0), engineIndex(-1), scriptIndex(-1)
{
}

Archetype::Root::Root(const Root& other) : cliObj(nullptr)
{
	*this = other;
}

Archetype::Root::~Root()
{
	if (cliObj)
	{
		cliObj->Release();
	}
}

// Everything is copied; the client object is shared (with a reference).
const Archetype::Root& Archetype::Root::operator=(const Root& other)
{
	if (cliObj)
	{
		cliObj->Release();
	}
	cliObj = other.cliObj;
	if (cliObj)
	{
		cliObj->AddRef();
	}

	phyParts = other.phyParts;
	archID = other.archID;
	archName = other.archName;
	type = other.type;
	idsName = other.idsName;
	idsInfo = other.idsInfo;
	hitPoints = other.hitPoints;
	mass = other.mass;
	phantomPhysics = other.phantomPhysics;
	explosionArch = other.explosionArch;
	explosionResistance = other.explosionResistance;
	rotationInertia = other.rotationInertia;
	hasRotationInertia = other.hasRotationInertia;
	refCount = other.refCount;
	engineIndex = other.engineIndex;
	scriptIndex = other.scriptIndex;
	return *this;
}

// An instance of the engine archetype (-1 and an error while it is not
// loaded).
INSTANCE_INDEX Archetype::Root::create_instance(IEngineInstance* handler) const
{
	if (engineIndex == -1)
	{
		if (*archName.value == '\0')
		{
			COMMON_ERROR("Cannot create_instance(). Archetype (%s) has no file assigned. NOT IGNORABLE!\n", archID.get_string());
		}
		else
		{
			COMMON_ERROR("Cannot create_instance(). Archetype (%s) file isn't loaded/valid: %s.  NOT IGNORABLE!\n", archID.get_string(), archName.value);
		}
		return -1;
	}
	return DALib::Engine->create_instance2(engineIndex, handler);
}

ARCHETYPE_INDEX Archetype::Root::get_engine_index() const
{
	return engineIndex;
}

// The values every archetype has; the others go to the client object.
bool Archetype::Root::read(INI_Reader& ini)
{
	if (ini.is_value("nickname"))
	{
		archID = ID_String(ini.get_value_string(0));
	}
	else if (ini.is_value("DA_archetype") || ini.is_value("attachment_archetype"))
	{
		archName = UniqueCacheString(ini.get_value_string(0));
	}
	else if (ini.is_value("type"))
	{
		type = DecodeType(ini.get_value_string(0));
	}
	else if (ini.is_value("ids_name"))
	{
		idsName = ini.get_value_int(0);
	}
	else if (ini.is_value("ids_info"))
	{
		idsInfo = ini.get_value_int(0);
	}
	else if (ini.is_value("explosion_arch"))
	{
		explosionArch = ID_String(ini.get_value_string(0));
	}
	else if (ini.is_value("explosion_resistance"))
	{
		explosionResistance = ini.get_value_float(0);
	}
	else if (ini.is_value("hit_pts"))
	{
		hitPoints = ini.get_value_float(0);
	}
	else if (ini.is_value("mass"))
	{
		mass = ini.get_value_float(0);
	}
	else if (ini.is_value("rotation_inertia"))
	{
		rotationInertia = ini.get_vector();
		hasRotationInertia = true;
	}
	else if (ini.is_value("phantom_physics"))
	{
		phantomPhysics = ini.get_value_bool(0);
	}
	else if (ini.is_value("mission_property"))
	{
	}
	else
	{
		return cliObj ? cliObj->read(ini) : false;
	}
	return true;
}

// Takes over the values of a later section of the same nickname.
void Archetype::Root::redefine(const Root& other)
{
	if (cliObj)
	{
		cliObj->redefine(other.cliObj);
	}

	idsName = other.idsName;
	idsInfo = other.idsInfo;
	hitPoints = other.hitPoints;
	explosionArch = other.explosionArch;
	explosionResistance = other.explosionResistance;
	mass = other.mass;
	rotationInertia = other.rotationInertia;
}

bool Archetype::Root::is_loaded() const
{
	return engineIndex != -1;
}

// Loads the engine archetype, the script set and the surfaces the first
// time; every call takes a reference.
bool Archetype::Root::load()
{
	bool loaded = false;
	if (engineIndex == -1 && *archName.value != '\0')
	{
		if (Archetype::Load(archName.value, &engineIndex, &scriptIndex))
		{
			init_physical_representation();
			loaded = true;
		}
		else
		{
			COMMON_WARNING("missing Archetype file %s\n", archName.value);
		}
	}
	AddRef();
	return loaded;
}

void Archetype::Root::free_resources()
{
	if (scriptIndex != -1)
	{
		DALib::Anim->release_script_set_arch(scriptIndex);
		scriptIndex = -1;
	}
	if (engineIndex != -1)
	{
		DALib::Engine->release_archetype(engineIndex);
	}
	free_physical_representation();
	engineIndex = -1;

	if (cliObj)
	{
		cliObj->free_resources();
	}
}

// The parts of the .sur file next to the archetype's file (a sphere, .sph,
// needs none).
bool Archetype::Root::init_physical_representation()
{
	if (engineIndex == -1)
	{
		return false;
	}

	char drive[4];
	char dir[MAX_PATH];
	char fname[256];
	char ext[256];
	_splitpath(archName.value, drive, dir, fname, ext);
	if (!_stricmp(ext, ".sph"))
	{
		return true;
	}

	char path[MAX_PATH];
	_makepath(path, drive, dir, fname, "sur");

	return PhyArch::LoadSurfaces(path, phyParts);
}

void Archetype::Root::free_physical_representation()
{
	phyParts.clear();
}

void Archetype::Root::AddRef()
{
	refCount++;
}

// The last reference frees the resources.
int Archetype::Root::Release()
{
	const int count = --refCount;
	if (count == 0)
	{
		free_resources();
	}
	return count;
}

// The physical part of an id (null when the surfaces have none).
const PhyArch::Part* Archetype::Root::get_phy_part(unsigned int part) const
{
	const auto it = phyParts.find(part);
	return it != phyParts.end() ? &it->second : nullptr;
}

//-----------------------------------------------------------------------------
// Simples
//-----------------------------------------------------------------------------

// The [Simple] and [Explosion] sections of a file: the number of simples
// added.
int Archetype::LoadSimples(const char* file_name, bool redefine, ICliObjFactory* factory)
{
	const unsigned int count = simples.Count();

	INI_Reader ini;
	if (ini.open(file_name, false))
	{
		while (ini.read_header())
		{
			if (ini.is_header("Simple"))
			{
				LoadSimple(ini, redefine, factory);
			}
			else if (ini.is_header("Explosion"))
			{
				LoadExplosion(ini, redefine);
			}
		}
	}
	return simples.Count() - count;
}

Archetype::Root* Archetype::GetSimple(unsigned int id)
{
	return simples.Get(id);
}

unsigned int Archetype::GetSimpleID(const ID_String& nickname)
{
	return nickname.id;
}

Archetype::Root* Archetype::GetSimpleByName(const ID_String& nickname)
{
	return simples.Get(nickname);
}

void Archetype::EnumSimples(ArchEnumerator* enumerator)
{
	simples.Enum(enumerator);
}

//-----------------------------------------------------------------------------
// EqObj
//-----------------------------------------------------------------------------

Archetype::EqObj::EqObj(ICliObj* cli) : Root(cli), collisionGroups(nullptr), nomad(false), dockingCamera(true)
{
}

Archetype::EqObj::EqObj(const EqObj& other) : Root(), collisionGroups(nullptr)
{
	*this = other;
}

Archetype::EqObj::~EqObj()
{
	CollisionGroup* group = collisionGroups;
	while (group)
	{
		CollisionGroup* next = group->next;
		delete group;
		group = next;
	}
}

bool Archetype::EqObj::read(INI_Reader& ini)
{
	if (Root::read(ini))
	{
	}
	else if (ini.is_value("docking_camera"))
	{
		dockingCamera = ini.get_value_bool(0);
	}
	else if (ini.is_value("docking_sphere"))
	{
		DockHardpointInfo dock;
		int type;
		dock.type = FindName(DOCK_TYPES, ini.get_value_string(0), type) ? type : 0;
		// (Lowered before it is cached: the cache's copy is shared.)
		char hardpoint[256];
		strncpy(hardpoint, ini.get_value_string(1), sizeof(hardpoint) - 1);
		hardpoint[sizeof(hardpoint) - 1] = '\0';
		dock.hardpoint = CacheString(_strlwr(hardpoint));
		dock.radius = ini.get_value_float(2);
		if (!ini.is_value_empty(3))
		{
			dock.animation = CacheString(ini.get_value_string(3));
		}
		dockInfo.push_back(dock);
	}
	else if (ini.is_value("fuse"))
	{
		FuseIgnition fuse;
		fuse.fuse = ID_String(ini.get_value_string(0));
		fuse.fuseT = ini.get_value_float(1);
		fuse.hitPts = ini.get_value_float(2);
		fuseIgnitions.push_back(fuse);
	}
	else if (ini.is_value("shield_link"))
	{
		shieldLinks.push_back(ShieldLink());
		ShieldLink& link = shieldLinks.back();
		link.shieldArch = ID_String(ini.get_value_string(0));
		link.shieldID = shieldIDMaker.CreateShieldID();
		link.hardpoint = CacheString(ini.get_value_string(1));
		for (unsigned int i = 2; !ini.is_value_empty(i); i++)
		{
			link.linkedHardpoints.push_back(CacheString(ini.get_value_string(i)));
		}
	}
	else if (ini.is_value("nomad"))
	{
		nomad = ini.get_value_bool(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::EqObj::redefine(const Root& other)
{
	Root::redefine(other);
}

// Everything is copied (the collision groups as copies of the other's).
const Archetype::EqObj& Archetype::EqObj::operator=(const EqObj& other)
{
	if (this == &other)
	{
		return *this;
	}

	Root::operator=(other);
	shieldIDMaker = other.shieldIDMaker;
	shieldLinks = other.shieldLinks;
	fuseIgnitions = other.fuseIgnitions;
	nomad = other.nomad;
	dockingCamera = other.dockingCamera;
	dockInfo = other.dockInfo;

	while (collisionGroups)
	{
		CollisionGroup* next = collisionGroups->next;
		delete collisionGroups;
		collisionGroups = next;
	}
	CollisionGroup** link = &collisionGroups;
	for (const CollisionGroup* group = other.collisionGroups; group; group = group->next)
	{
		*link = new CollisionGroup(*group);
		link = &(*link)->next;
	}
	*link = nullptr;
	return *this;
}

bool Archetype::EqObj::traverse_groups(const CollisionGroup*& group) const
{
	group = group ? group->next : collisionGroups;
	return group != nullptr;
}

const Archetype::CollisionGroup* Archetype::EqObj::get_group_by_id(unsigned short id) const
{
	const CollisionGroup* group = nullptr;
	while (traverse_groups(group))
	{
		if (group->id == id)
		{
			return group;
		}
	}
	return nullptr;
}

const Archetype::CollisionGroup* Archetype::EqObj::get_group_by_name(const CacheString& name) const
{
	const CollisionGroup* group = nullptr;
	while (traverse_groups(group))
	{
		if (group->obj.value == name.value)
		{
			return group;
		}
	}
	return nullptr;
}

// Every collision group at full health.
bool Archetype::EqObj::get_undamaged_collision_group_list(std::list<CollisionGroupDesc>& groups) const
{
	groups.clear();

	const CollisionGroup* group = nullptr;
	while (traverse_groups(group))
	{
		CollisionGroupDesc desc;
		desc.id = group->id;
		desc.health = 1.0f;
		groups.push_back(desc);
	}
	return true;
}

//-----------------------------------------------------------------------------
// Ship
//-----------------------------------------------------------------------------

const int Archetype::Ship::MAX_EXHAUST_NOZZLES = 9;

Archetype::Ship::Ship(ICliObj* cli) : EqObj(cli), hpTractorSource("HpHeadlight"), idsInfo1(0), idsInfo2(0), idsInfo3(0),
	shipClass(0), numExhaustNozzles(MAX_EXHAUST_NOZZLES), holdSize(0.0f), linearDrag(SHIP_LINEAR_DRAG),
	angularDrag(SHIP_ANGULAR_DRAG, SHIP_ANGULAR_DRAG, SHIP_ANGULAR_DRAG),
	steeringTorque(SHIP_STEERING_TORQUE, SHIP_STEERING_TORQUE, SHIP_STEERING_TORQUE), nudgeForce(0.0f),
	strafeForce(0.0f), strafePowerUsage(0.0f), maxBankAngle(0.0f), nanobotLimit(-1), shieldBatteryLimit(-1)
{
}

bool Archetype::Ship::read(INI_Reader& ini)
{
	if (EqObj::read(ini))
	{
	}
	else if (ini.is_value("bay_door_anim"))
	{
		bayDoorAnim = CacheString(ini.get_value_string());
	}
	else if (ini.is_value("HP_bay_surface"))
	{
		hpBaySurface = CacheString(ini.get_value_string());
	}
	else if (ini.is_value("HP_bay_external"))
	{
		hpBayExternal = CacheString(ini.get_value_string());
	}
	else if (ini.is_value("HP_tractor_source"))
	{
		hpTractorSource = CacheString(ini.get_value_string());
	}
	else if (ini.is_value("num_exhaust_nozzles"))
	{
		numExhaustNozzles = ini.get_value_int(0);
	}
	else if (ini.is_value("hold_size"))
	{
		holdSize = ini.get_value_float(0);
	}
	else if (ini.is_value("linear_drag"))
	{
		linearDrag = ini.get_value_float(0);
	}
	else if (ini.is_value("angular_drag"))
	{
		angularDrag = ini.get_vector();
	}
	else if (ini.is_value("steering_torque"))
	{
		steeringTorque = ini.get_vector();
	}
	else if (ini.is_value("nudge_force"))
	{
		nudgeForce = ini.get_value_float(0);
	}
	else if (ini.is_value("strafe_force"))
	{
		strafeForce = ini.get_value_float(0);
	}
	else if (ini.is_value("strafe_power_usage"))
	{
		strafePowerUsage = ini.get_value_float(0);
	}
	else if (ini.is_value("ids_info1"))
	{
		idsInfo1 = ini.get_value_int(0);
	}
	else if (ini.is_value("ids_info2"))
	{
		idsInfo2 = ini.get_value_int(0);
	}
	else if (ini.is_value("ids_info3"))
	{
		idsInfo3 = ini.get_value_int(0);
	}
	else if (ini.is_value("ship_class"))
	{
		shipClass = ini.get_value_int(0);
	}
	else if (ini.is_value("nanobot_limit"))
	{
		nanobotLimit = ini.get_value_int(0);
	}
	else if (ini.is_value("shield_battery_limit"))
	{
		shieldBatteryLimit = ini.get_value_int(0);
	}
	else if (ini.is_value("max_bank_angle"))
	{
		// In degrees, at most 180.
		const float angle = ini.get_value_float(0);
		maxBankAngle = (angle > 180.0f ? 180.0f : angle) * 0.017453292f;
	}
	else if (read_comm_ini_data(ini))
	{
	}
	else if (ini.is_value("hp_type"))
	{
		// The type, then its hardpoints; an unknown type is ignored.
		const HpAttachmentType type = DecodeHpType(ini.get_value_string(0));
		if (type != HP_NONE)
		{
			hpTypes.push_back(HpType());
			HpType& hp = hpTypes.back();
			hp.type = type;
			for (unsigned int i = 1; !ini.is_value_empty(i); i++)
			{
				hp.hardpoints.push_back(CacheString(ini.get_value_string(i)));
			}
		}
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Ship::redefine(const Root& root)
{
	const Ship& other = static_cast<const Ship&>(root);

	EqObj::redefine(root);
	hpBaySurface = other.hpBaySurface;
	hpBayExternal = other.hpBayExternal;
	hpTractorSource = other.hpTractorSource;
	holdSize = other.holdSize;
	linearDrag = other.linearDrag;
	angularDrag = other.angularDrag;
	steeringTorque = other.steeringTorque;
	nudgeForce = other.nudgeForce;
	strafeForce = other.strafeForce;
	maxBankAngle = other.maxBankAngle;
}

// The hardpoints of an hp_type line (null when the ship has none of that
// type).
const std::vector<CacheString>* Archetype::Ship::get_legal_hps(HpAttachmentType type) const
{
	for (const HpType& hp : hpTypes)
	{
		if (hp.type == type)
		{
			return &hp.hardpoints;
		}
	}
	return nullptr;
}

// Every [Ship] of a ships file with its [CollisionGroup] and [LOD] sections,
// and the [Simple] and [Explosion] sections of the file: the number of ships
// added. A ship whose nickname is known redefines the known one when
// 'redefine' is set and is reported otherwise.
int Archetype::LoadShips(const char* file_name, bool redefine, ICliObjFactory* factory)
{
	const size_t count = ships.map.size();

	INI_Reader ini;
	if (ini.open(file_name, false))
	{
		// The ship being read, then the last ship added (its groups and LODs).
		Ship* arch = nullptr;
		SubObjectID::CollGroupIdMaker groupIDs;

		while (ini.read_header())
		{
			if (ini.is_header("Ship"))
			{
				ICliObj* cli = nullptr;
				if (factory)
				{
					factory->create(SHIP, &cli);
				}

				arch = new Ship(cli);
				groupIDs.Reset();

				while (ini.read_value())
				{
					if (ini.is_value("inherit"))
					{
						const ID_String id = ini.get_value_string();
						if (const Ship* base = GetShip(id.id))
						{
							// The assignment releases the ship's client object
							// and takes the other's; the reference taken here is
							// the one released then.
							const ID_String nickname = arch->archID;
							if (cli)
							{
								cli->AddRef();
								cli->copy(base->cliObj);
							}
							*arch = Ship(*base);
							if (arch->cliObj)
							{
								arch->cliObj->Release();
							}
							arch->cliObj = cli;
							arch->archID = nickname;
							// The ship's own groups get the ids after the inherited ones.
							for (const CollisionGroup* group = arch->collisionGroups; group; group = group->next)
							{
								groupIDs.CreateGroupID();
							}
						}
						else
						{
							COMMON_WARNING("'inherit' failed. couldn't find %s", id.get_string());
						}
					}
					else
					{
						arch->read(ini);
					}
				}

				if (!AddArchetype(ships, arch, "Ship"))
				{
					if (!arch->archID.id)
					{
						// (Add reported the missing nickname.)
					}
					else if (redefine)
					{
						ships.Get(arch->archID)->redefine(*arch);
					}
					else
					{
						COMMON_WARNING("[Ship] nickname = %s value is not unique. Aborted second version.", arch->archID.get_string());
					}
					delete arch;
					arch = nullptr;
				}
			}
			else if (ini.is_header("CollisionGroup"))
			{
				if (arch)
				{
					const unsigned short id = groupIDs.CreateGroupID();
					if (id != SUBOBJ_ID_NONE)
					{
						ReadCollisionGroup(ini, arch, id);
					}
					else
					{
						COMMON_WARNING("[Ship] nickname = %s: Exceeds maximum collision group", arch->archID.get_string());
					}
				}
			}
			else if (ini.is_header("LOD"))
			{
				if (arch && arch->cliObj)
				{
					arch->cliObj->read_lod(ini);
				}
			}
			else if (ini.is_header("Simple"))
			{
				LoadSimple(ini, redefine, factory);
			}
			else if (ini.is_header("Explosion"))
			{
				LoadExplosion(ini, redefine);
			}
		}
	}
	return static_cast<int>(ships.map.size() - count);
}

Archetype::Ship* Archetype::GetShip(unsigned int id)
{
	return ships.Get(id);
}

Archetype::Ship* Archetype::GetShipByName(const ID_String& nickname)
{
	return ships.Get(nickname);
}

unsigned int Archetype::GetShipID(const ID_String& nickname)
{
	return nickname.id;
}

void Archetype::EnumShips(ArchEnumerator* enumerator)
{
	ships.Enum(enumerator);
}

//-----------------------------------------------------------------------------
// Solar
//-----------------------------------------------------------------------------

Archetype::Solar::Solar(ICliObj* cli) : EqObj(cli), destructible(false), solarRadius(500.0f), toughness(0)
{
}

bool Archetype::Solar::read(INI_Reader& ini)
{
	if (EqObj::read(ini))
	{
	}
	else if (ini.is_value("toughness"))
	{
		toughness = ini.get_value_int(0);
	}
	else if (ini.is_value("destructible"))
	{
		destructible = ini.get_value_bool(0);
	}
	else if (ini.is_value("open_anim"))
	{
		openAnim = ini.get_value_string();
	}
	else if (ini.is_value("loadout"))
	{
		loadoutID = ini.get_value_string();
	}
	else if (ini.is_value("jump_out_hp"))
	{
		jumpOutHp = ini.get_value_string();
	}
	else if (ini.is_value("solar_radius"))
	{
		solarRadius = ini.get_value_float(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Solar::redefine(const Root& root)
{
	EqObj::redefine(root);
	toughness = static_cast<const Solar&>(root).toughness;
}

// Every [Solar] of a solar file with its [CollisionGroup], [LOD] and
// [Explosion] sections: the number of solars added. A solar whose nickname
// is known always redefines the known one ('redefine' only goes to the
// explosions).
int Archetype::LoadSolar(const char* file_name, bool redefine, ICliObjFactory* factory)
{
	const size_t count = solars.map.size();

	INI_Reader ini;
	if (ini.open(file_name, false))
	{
		// The solar being read, then the last solar added (its groups and
		// LODs).
		Solar* arch = nullptr;
		SubObjectID::CollGroupIdMaker groupIDs;

		while (ini.read_header())
		{
			if (ini.is_header("Solar"))
			{
				ICliObj* cli = nullptr;
				if (factory)
				{
					factory->create(SOLAR, &cli);
				}

				arch = new Solar(cli);
				groupIDs.Reset();

				while (ini.read_value())
				{
					if (ini.is_value("inherit"))
					{
						// (No warning when the other solar is not found.)
						const ID_String id = ini.get_value_string();
						if (const Solar* base = GetSolarByName(id))
						{
							const ID_String nickname = arch->archID;
							if (cli)
							{
								cli->AddRef();
								if (base->cliObj)
								{
									cli->copy(base->cliObj);
								}
							}
							*arch = Solar(*base);
							if (arch->cliObj)
							{
								arch->cliObj->Release();
							}
							arch->cliObj = cli;
							arch->archID = nickname;
							// The solar's own groups get the ids after the inherited ones.
							for (const CollisionGroup* group = arch->collisionGroups; group; group = group->next)
							{
								groupIDs.CreateGroupID();
							}
						}
					}
					else
					{
						arch->read(ini);
					}
				}

				if (!AddArchetype(solars, arch, "Solar"))
				{
					// (A section without a nickname was reported by Add.)
					if (arch->archID.id)
					{
						solars.Get(arch->archID)->redefine(*arch);
					}
					delete arch;
					arch = nullptr;
				}
			}
			else if (ini.is_header("CollisionGroup"))
			{
				if (arch)
				{
					const unsigned short id = groupIDs.CreateGroupID();
					if (id != SUBOBJ_ID_NONE)
					{
						ReadCollisionGroup(ini, arch, id);
					}
					else
					{
						COMMON_WARNING("[Solar] nickname = %s: Exceeds maximum collision group", arch->archID.get_string());
					}
				}
				else
				{
					COMMON_ERROR("%s", "Attempt to load a solar group into a solar that wasn't loaded.\n");
				}
			}
			else if (ini.is_header("Explosion"))
			{
				LoadExplosion(ini, redefine);
			}
			else if (ini.is_header("LOD") && arch)
			{
				if (arch->cliObj)
				{
					arch->cliObj->read_lod(ini);
				}
			}
		}
	}
	return static_cast<int>(solars.map.size() - count);
}

Archetype::Solar* Archetype::GetSolar(unsigned int id)
{
	return solars.Get(id);
}

Archetype::Solar* Archetype::GetSolarByName(const ID_String& nickname)
{
	return solars.Get(nickname);
}

unsigned int Archetype::GetSolarID(const ID_String& nickname)
{
	return nickname.id;
}

void Archetype::EnumSolars(ArchEnumerator* enumerator)
{
	solars.Enum(enumerator);
}

//-----------------------------------------------------------------------------
// Equipment
//-----------------------------------------------------------------------------

Archetype::Equipment::Equipment(ICliObj* cli) : Root(cli), volume(0.0f), useCount(true), unitsPerContainer(1), lootable(true)
{
	hitPoints = 1.0f;
}

bool Archetype::Equipment::read(INI_Reader& ini)
{
	if (Root::read(ini))
	{
	}
	else if (ini.is_value("inherit"))
	{
		if (const Equipment* base = equipment.Get(CreateID(ini.get_value_string())))
		{
			InheritEquipment(this, base);
		}
		else
		{
			COMMON_WARNING("'inherit' failed. couldn't find %s", ini.get_value_string());
		}
	}
	else if (ini.is_value("use_count"))
	{
		useCount = ini.get_value_bool(0);
	}
	else if (ini.is_value("units_per_container"))
	{
		unitsPerContainer = ini.get_value_int(0);
	}
	else if (ini.is_value("hit_pts"))
	{
		hitPoints = ini.get_value_float(0);
	}
	else if (ini.is_value("volume"))
	{
		volume = ini.get_value_float(0);
	}
	else if (ini.is_value("tractored_explosion"))
	{
		tractoredExplosion = ini.get_value_string();
	}
	else if (ini.is_value("lootable"))
	{
		lootable = ini.get_value_bool(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Equipment::redefine(const Root& root)
{
	const Equipment& other = static_cast<const Equipment&>(root);

	Root::redefine(root);
	useCount = other.useCount;
	unitsPerContainer = other.unitsPerContainer;
	volume = other.volume;
	lootable = other.lootable;
}

// Every [Motor] and equipment section of an equipment file, with the [LOD]
// sections of the equipment and the [Explosion] sections; then the beam
// archetype. Returns how many motors and equipment archetypes were added. A
// motor whose nickname is known always redefines the known one, equipment
// only when 'redefine' is set.
int Archetype::LoadEquipment(const char* file_name, bool redefine, ICliObjFactory* factory)
{
	const size_t count = equipment.map.size() + motors.map.size();

	INI_Reader ini;
	if (ini.open(file_name, false))
	{
		// The last equipment added (its [LOD] sections).
		Equipment* current = nullptr;

		while (ini.read_header())
		{
			if (ini.is_header("Motor"))
			{
				current = nullptr;

				MotorData* motor = new MotorData;
				while (ini.read_value())
				{
					motor->read(ini);
				}
				if (!motors.Add(motor, motor->archID, "Motor"))
				{
					// (A section without a nickname was reported by Add.)
					if (motor->archID.id)
					{
						motors.Get(motor->archID)->redefine(*motor);
					}
					delete motor;
				}
				continue;
			}
			if (ini.is_header("Explosion"))
			{
				current = nullptr;
				LoadExplosion(ini, redefine);
				continue;
			}

			const EquipmentSection* section = nullptr;
			for (const EquipmentSection& entry : EQUIPMENT_SECTIONS)
			{
				if (ini.is_header(entry.header))
				{
					section = &entry;
					break;
				}
			}

			if (!section)
			{
				if (ini.is_header("LOD") && current && current->cliObj)
				{
					current->cliObj->read_lod(ini);
				}
				continue;
			}

			ICliObj* cli = nullptr;
			if (factory)
			{
				factory->create(section->type, &cli);
			}

			Equipment* arch = section->create(cli);
			while (ini.read_value())
			{
				arch->read(ini);
			}

			if (AddArchetype(equipment, arch, "Equipment"))
			{
				current = arch;
			}
			else
			{
				// (A section without a nickname was reported by Add.)
				if (redefine && arch->archID.id)
				{
					equipment.Get(arch->archID)->redefine(*arch);
				}
				delete arch;
				current = nullptr;
			}
		}
	}

	Munition::LoadBeamArchIdx();
	return static_cast<int>(equipment.map.size() + motors.map.size() - count);
}

Archetype::Equipment* Archetype::GetEquipment(unsigned int id)
{
	return equipment.Get(id);
}

Archetype::Equipment* Archetype::GetEquipmentByName(const ID_String& nickname)
{
	return equipment.Get(nickname);
}

unsigned int Archetype::GetEquipmentID(const ID_String& nickname)
{
	return nickname.id;
}

void Archetype::EnumEquipment(ArchEnumerator* enumerator)
{
	equipment.Enum(enumerator);
}

const Archetype::MotorData* Archetype::GetMotor(unsigned int id)
{
	return motors.Get(id);
}

//-----------------------------------------------------------------------------
// The equipment classes
//-----------------------------------------------------------------------------

Archetype::LootCrate::LootCrate(ICliObj* cli) : Equipment(cli)
{
	type = OBJECT_LOOT;
}

Archetype::Commodity::Commodity(ICliObj* cli) : Equipment(cli), decayPerSecond(0.0f), lootAppearance(nullptr),
	podAppearance(nullptr)
{
	type = OBJECT_LOOT;
}

bool Archetype::Commodity::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("decay_per_second"))
	{
		decayPerSecond = ini.get_value_float(0);
	}
	else if (ini.is_value("loot_appearance"))
	{
		lootAppearance = equipment.Get(ID_String(ini.get_value_string()));
	}
	else if (ini.is_value("pod_appearance"))
	{
		// Only a cargo pod.
		Equipment* pod = equipment.Get(ID_String(ini.get_value_string()));
		if (pod && pod->get_class_type() == CARGO_POD)
		{
			podAppearance = static_cast<CargoPod*>(pod);
		}
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Commodity::redefine(const Root& root)
{
	Equipment::redefine(root);
	decayPerSecond = static_cast<const Commodity&>(root).decayPerSecond;
}

Archetype::Equipment* Archetype::Commodity::get_loot_appearance()
{
	return lootAppearance ? lootAppearance : this;
}

Archetype::CargoPod* Archetype::Commodity::get_pod_appearance()
{
	return podAppearance;
}

// At most a quarter of the hit points per second.
float Archetype::Commodity::get_decay_per_second() const
{
	const float limit = hitPoints * 0.25f;
	return decayPerSecond < limit ? decayPerSecond : limit;
}

Archetype::Power::Power(ICliObj* cli) : Equipment(cli), capacity(0.0f), chargeRate(0.0f), thrustCapacity(0.0f),
	thrustChargeRate(0.0f)
{
}

bool Archetype::Power::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("capacity"))
	{
		capacity = ini.get_value_float(0);
	}
	else if (ini.is_value("charge_rate"))
	{
		chargeRate = ini.get_value_float(0);
	}
	else if (ini.is_value("thrust_capacity"))
	{
		thrustCapacity = ini.get_value_float(0);
	}
	else if (ini.is_value("thrust_charge_rate"))
	{
		thrustChargeRate = ini.get_value_float(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Power::redefine(const Root& root)
{
	const Power& other = static_cast<const Power&>(root);

	Equipment::redefine(root);
	capacity = other.capacity;
	chargeRate = other.chargeRate;
	thrustCapacity = other.thrustCapacity;
	thrustChargeRate = other.thrustChargeRate;
}

Archetype::Scanner::Scanner(ICliObj* cli) : Equipment(cli), powerUsage(0.0f), range(1000.0f), cargoScanRange(0.0f)
{
}

bool Archetype::Scanner::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("power_usage"))
	{
		powerUsage = ini.get_value_float(0);
	}
	else if (ini.is_value("range"))
	{
		range = ini.get_value_float(0);
	}
	else if (ini.is_value("cargo_scan_range"))
	{
		cargoScanRange = ini.get_value_float(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Scanner::redefine(const Root& root)
{
	const Scanner& other = static_cast<const Scanner&>(root);

	Equipment::redefine(root);
	powerUsage = other.powerUsage;
	range = other.range;
	cargoScanRange = other.cargoScanRange;
}

Archetype::Light::Light(ICliObj* cli) : Equipment(cli), alwaysOn(true), dockingLight(false)
{
}

bool Archetype::Light::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("always_on"))
	{
		alwaysOn = ini.get_value_bool(0);
	}
	else if (ini.is_value("docking_light"))
	{
		dockingLight = ini.get_value_bool(0);
	}
	else
	{
		return false;
	}
	return true;
}

Archetype::Tractor::Tractor(ICliObj* cli) : Equipment(cli), maxLength(0.0f), reachSpeed(100.0f)
{
}

bool Archetype::Tractor::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("max_length"))
	{
		maxLength = ini.get_value_float(0);
	}
	else if (ini.is_value("reach_speed"))
	{
		reachSpeed = ini.get_value_float(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Tractor::redefine(const Root& root)
{
	const Tractor& other = static_cast<const Tractor&>(root);

	Equipment::redefine(root);
	maxLength = other.maxLength;
	reachSpeed = other.reachSpeed;
}

Archetype::RepairDroid::RepairDroid(ICliObj* cli) : Equipment(cli), repairRate(0.0f)
{
}

bool Archetype::RepairDroid::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("repair_rate"))
	{
		repairRate = ini.get_value_float(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::RepairDroid::redefine(const Root& root)
{
	Equipment::redefine(root);
	repairRate = static_cast<const RepairDroid&>(root).repairRate;
}

Archetype::RepairKit::RepairKit(ICliObj* cli) : Equipment(cli), lootAppearance(nullptr)
{
}

bool Archetype::RepairKit::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("loot_appearance"))
	{
		lootAppearance = equipment.Get(ID_String(ini.get_value_string()));
	}
	else
	{
		return false;
	}
	return true;
}

Archetype::Equipment* Archetype::RepairKit::get_loot_appearance()
{
	return lootAppearance ? lootAppearance : this;
}

Archetype::ShieldBattery::ShieldBattery(ICliObj* cli) : Equipment(cli), lootAppearance(nullptr)
{
}

bool Archetype::ShieldBattery::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("loot_appearance"))
	{
		lootAppearance = equipment.Get(ID_String(ini.get_value_string()));
	}
	else
	{
		return false;
	}
	return true;
}

Archetype::Equipment* Archetype::ShieldBattery::get_loot_appearance()
{
	return lootAppearance ? lootAppearance : this;
}

Archetype::AttachedFXEquip::AttachedFXEquip(ICliObj* cli) : Equipment(cli)
{
}

Archetype::InternalFXEquip::InternalFXEquip(ICliObj* cli) : Equipment(cli)
{
}

bool Archetype::InternalFXEquip::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("use_animation"))
	{
		useAnimation = ini.get_value_string();
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::InternalFXEquip::redefine(const Root& root)
{
	Equipment::redefine(root);
	useAnimation = static_cast<const InternalFXEquip&>(root).useAnimation;
}

Archetype::Engine::Engine(ICliObj* cli) : Equipment(cli), maxForce(0.0f), linearDrag(0.0f), powerUsage(0.0f),
	cruisePowerUsage(0.0f), cruiseChargeTime(0.0f), indestructible(false), reverseFraction(0.0f)
{
}

bool Archetype::Engine::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("power_usage"))
	{
		powerUsage = ini.get_value_float(0);
	}
	else if (ini.is_value("cruise_power_usage"))
	{
		cruisePowerUsage = ini.get_value_float(0);
	}
	else if (ini.is_value("cruise_charge_time"))
	{
		cruiseChargeTime = ini.get_value_float(0);
	}
	else if (ini.is_value("max_force"))
	{
		maxForce = ini.get_value_float(0);
	}
	else if (ini.is_value("linear_drag"))
	{
		linearDrag = ini.get_value_float(0);
	}
	else if (ini.is_value("indestructible"))
	{
		indestructible = ini.get_value_bool(0);
	}
	else if (ini.is_value("reverse_fraction"))
	{
		reverseFraction = ini.get_value_float(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Engine::redefine(const Root& root)
{
	const Engine& other = static_cast<const Engine&>(root);

	Equipment::redefine(root);
	powerUsage = other.powerUsage;
	cruisePowerUsage = other.cruisePowerUsage;
	cruiseChargeTime = other.cruiseChargeTime;
	maxForce = other.maxForce;
	linearDrag = other.linearDrag;
	reverseFraction = other.reverseFraction;
}

Archetype::Armor::Armor(ICliObj* cli) : Equipment(cli), hitPtsScale(1.0f)
{
}

bool Archetype::Armor::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("hit_pts_scale"))
	{
		hitPtsScale = ini.get_value_float(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Armor::redefine(const Root& root)
{
	Equipment::redefine(root);
	hitPtsScale = static_cast<const Armor&>(root).hitPtsScale;
}

//-----------------------------------------------------------------------------
// The attached equipment classes
//-----------------------------------------------------------------------------

Archetype::AttachedEquipment::AttachedEquipment(ICliObj* cli) : Equipment(cli), childImpulse(0.0f), parentImpulse(0.0f),
	toughness(0)
{
}

bool Archetype::AttachedEquipment::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("separation_explosion"))
	{
		separationExplosion = ini.get_value_string(0);
	}
	else if (ini.is_value("debris_type"))
	{
		debrisType = ini.get_value_string(0);
	}
	else if (ini.is_value("child_impulse"))
	{
		childImpulse = ini.get_value_float(0);
	}
	else if (ini.is_value("parent_impulse"))
	{
		parentImpulse = ini.get_value_float(0);
	}
	else if (ini.is_value("HP_child"))
	{
		hpChild = ini.get_value_string(0);
	}
	else if (ini.is_value("toughness"))
	{
		toughness = ini.get_value_int(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::AttachedEquipment::redefine(const Root& root)
{
	const AttachedEquipment& other = static_cast<const AttachedEquipment&>(root);

	Equipment::redefine(root);
	separationExplosion = other.separationExplosion;
	debrisType = other.debrisType;
	childImpulse = other.childImpulse;
	parentImpulse = other.parentImpulse;
	hpChild = other.hpChild;
}

Archetype::CargoPod::CargoPod(ICliObj* cli) : AttachedEquipment(cli)
{
}

Archetype::CloakingDevice::CloakingDevice(ICliObj* cli) : AttachedEquipment(cli), powerUsage(0.0f), cloakinTime(0.0f),
	cloakoutTime(0.0f)
{
}

bool Archetype::CloakingDevice::read(INI_Reader& ini)
{
	if (AttachedEquipment::read(ini))
	{
	}
	else if (ini.is_value("power_usage"))
	{
		powerUsage = ini.get_value_float(0);
	}
	else if (ini.is_value("cloakin_time"))
	{
		cloakinTime = ini.get_value_float(0);
	}
	else if (ini.is_value("cloakout_time"))
	{
		cloakoutTime = ini.get_value_float(0);
	}
	else if (ini.is_value("cloakin_fx"))
	{
		cloakinFx = ini.get_value_string();
	}
	else if (ini.is_value("cloakout_fx"))
	{
		cloakoutFx = ini.get_value_string();
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::CloakingDevice::redefine(const Root& root)
{
	AttachedEquipment::redefine(root);
	powerUsage = static_cast<const CloakingDevice&>(root).powerUsage;
}

Archetype::Shield::Shield(ICliObj* cli) : AttachedEquipment(cli)
{
	hitPoints = 0.0f;
}

Archetype::ShieldGenerator::ShieldGenerator(ICliObj* cli) : AttachedEquipment(cli), hpType(HP_SHIELD_GENERATOR),
	regenerationRate(0.0f), maxCapacity(0.0f), constantPowerDraw(0.0f), rebuildPowerDraw(0.0f), offlineThreshold(0.0f),
	offlineRebuildTime(0.0f)
{
}

bool Archetype::ShieldGenerator::read(INI_Reader& ini)
{
	if (AttachedEquipment::read(ini))
	{
	}
	else if (ini.is_value("hp_type"))
	{
		// An unknown type makes it an elite shield generator.
		hpType = DecodeHpType(ini.get_value_string(0));
		if (hpType == HP_NONE)
		{
			hpType = HP_ELITE_SHIELD_GENERATOR;
		}
	}
	else if (ini.is_value("shield_type"))
	{
		shieldType = ini.get_value_string(0);
	}
	else if (ini.is_value("regeneration_rate"))
	{
		regenerationRate = ini.get_value_float(0);
	}
	else if (ini.is_value("max_capacity"))
	{
		maxCapacity = ini.get_value_float(0);
	}
	else if (ini.is_value("constant_power_draw"))
	{
		constantPowerDraw = ini.get_value_float(0);
	}
	else if (ini.is_value("rebuild_power_draw"))
	{
		rebuildPowerDraw = ini.get_value_float(0);
	}
	else if (ini.is_value("offline_rebuild_time"))
	{
		offlineRebuildTime = ini.get_value_float(0);
	}
	else if (ini.is_value("offline_threshold"))
	{
		offlineThreshold = ini.get_value_float(0);
	}
	else if (ini.is_value("hp_shield_type"))
	{
		for (unsigned int i = 0; !ini.is_value_empty(i); i++)
		{
			const HpAttachmentType type = DecodeHpType(ini.get_value_string(i));
			if (type != HP_NONE)
			{
				hpShieldTypes.push_back(type);
			}
		}
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::ShieldGenerator::redefine(const Root& root)
{
	const ShieldGenerator& other = static_cast<const ShieldGenerator&>(root);

	AttachedEquipment::redefine(root);
	shieldType = other.shieldType;
	regenerationRate = other.regenerationRate;
	constantPowerDraw = other.constantPowerDraw;
	rebuildPowerDraw = other.rebuildPowerDraw;
	offlineRebuildTime = other.offlineRebuildTime;
	offlineThreshold = other.offlineThreshold;
}

// The hardpoint types of hp_shield_type, or the default ones when it lists
// none.
int Archetype::ShieldGenerator::get_number_of_hp_types() const
{
	const int count = static_cast<int>(hpShieldTypes.size());
	return count != 0 ? count : NUM_SHIELD_HP_TYPES;
}

HpAttachmentType Archetype::ShieldGenerator::get_hp_type_by_index(int index) const
{
	const int count = static_cast<int>(hpShieldTypes.size());
	if (count == 0)
	{
		if (index >= 0 && index < NUM_SHIELD_HP_TYPES)
		{
			return SHIELD_HP_TYPES[index];
		}
	}
	else if (index >= 0 && index < count)
	{
		return hpShieldTypes.data()[index];
	}
	return HP_NONE;
}

Archetype::Thruster::Thruster(ICliObj* cli) : AttachedEquipment(cli), powerUsage(0.0f), maxForce(0.0f)
{
}

bool Archetype::Thruster::read(INI_Reader& ini)
{
	if (AttachedEquipment::read(ini))
	{
	}
	else if (ini.is_value("power_usage"))
	{
		powerUsage = ini.get_value_float(0);
	}
	else if (ini.is_value("max_force"))
	{
		maxForce = ini.get_value_float(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Thruster::redefine(const Root& root)
{
	const Thruster& other = static_cast<const Thruster&>(root);

	AttachedEquipment::redefine(root);
	powerUsage = other.powerUsage;
	maxForce = other.maxForce;
}

//-----------------------------------------------------------------------------
// The launchers
//-----------------------------------------------------------------------------

Archetype::Launcher::Launcher(ICliObj* cli) : AttachedEquipment(cli), damagePerFire(0.0f), powerUsage(0.0f),
	refireDelay(0.0f), muzzleVelocity(0.0f)
{
}

bool Archetype::Launcher::read(INI_Reader& ini)
{
	if (AttachedEquipment::read(ini))
	{
	}
	else if (ini.is_value("damage_per_fire"))
	{
		damagePerFire = ini.get_value_float(0);
	}
	else if (ini.is_value("power_usage"))
	{
		powerUsage = ini.get_value_float(0);
	}
	else if (ini.is_value("refire_delay"))
	{
		refireDelay = ini.get_value_float(0);
	}
	else if (ini.is_value("muzzle_velocity"))
	{
		muzzleVelocity = ini.get_value_float(0);
	}
	else if (ini.is_value("projectile_archetype"))
	{
		projectileArchID = ini.get_value_string();
	}
	else if (ini.is_value("use_animation"))
	{
		useAnimation = ini.get_value_string();
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Launcher::redefine(const Root& root)
{
	const Launcher& other = static_cast<const Launcher&>(root);

	AttachedEquipment::redefine(root);
	powerUsage = other.powerUsage;
	muzzleVelocity = other.muzzleVelocity;
	projectileArchID = other.projectileArchID;
	refireDelay = other.refireDelay;
}

Archetype::Gun::Gun(ICliObj* cli) : Launcher(cli), dispersionAngle(0.0f), turnRate(15.0f * MUL_DEG_TO_RAD),
	turretLimits{ 0.0f, 0.0f, 0.0f, 0.0f }, limitedAzimuth(false), limitedElevation(false), autoTurret(false),
	munitionRangeValid(false), munitionRange(0.0f)
{
}

// The angles are read in degrees. A turret's azimuth / elevation is limited
// when its limits (minimum, maximum) span 1 - 360 degrees.
bool Archetype::Gun::read(INI_Reader& ini)
{
	if (Launcher::read(ini))
	{
	}
	else if (ini.is_value("dispersion_angle"))
	{
		dispersionAngle = ini.get_value_float(0) * MUL_DEG_TO_RAD;
	}
	else if (ini.is_value("auto_turret"))
	{
		autoTurret = ini.get_value_bool(0);
	}
	else if (ini.is_value("turn_rate"))
	{
		turnRate = ini.get_value_float(0) * MUL_DEG_TO_RAD;
	}
	else if (ini.is_value("gun_azimuth"))
	{
		turretLimits[0] = ini.get_value_float(0);
		turretLimits[1] = ini.get_value_float(1);
		const float span = turretLimits[1] - turretLimits[0];
		if (!(span < 0.0f || span > 360.0f || span < 1.0f))
		{
			limitedAzimuth = true;
		}
	}
	else if (ini.is_value("gun_elevation"))
	{
		turretLimits[2] = ini.get_value_float(0);
		turretLimits[3] = ini.get_value_float(1);
		const float span = turretLimits[3] - turretLimits[2];
		if (!(span < 0.0f || span > 360.0f || span < 1.0f))
		{
			limitedElevation = true;
		}
	}
	else if (ini.is_value("hp_gun_type"))
	{
		for (unsigned int i = 0; !ini.is_value_empty(i); i++)
		{
			const HpAttachmentType type = DecodeHpType(ini.get_value_string(i));
			if (type != HP_NONE)
			{
				hpGunTypes.push_back(type);
			}
		}
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Gun::redefine(const Root& root)
{
	const Gun& other = static_cast<const Gun&>(root);

	Launcher::redefine(root);
	dispersionAngle = other.dispersionAngle;
	turnRate = other.turnRate;
}

// A turret, else the hardpoint type of the gun's munition (HP_NONE when its
// projectile is unknown or not a munition).
HpAttachmentType Archetype::Gun::get_hp_type() const
{
	if (autoTurret)
	{
		return HP_TURRET;
	}
	if (!projectileArchID.IsEmpty())
	{
		const Equipment* projectile = equipment.Get(projectileArchID.id);
		if (projectile && projectile->get_class_type() == MUNITION)
		{
			return static_cast<const Munition*>(projectile)->hpType;
		}
	}
	return HP_NONE;
}

// The hardpoint types of hp_gun_type, or the default ones when it lists none.
int Archetype::Gun::get_number_of_hp_types() const
{
	const int count = static_cast<int>(hpGunTypes.size());
	return count != 0 ? count : NUM_GUN_HP_TYPES;
}

HpAttachmentType Archetype::Gun::get_hp_type_by_index(int index) const
{
	const int count = static_cast<int>(hpGunTypes.size());
	if (count == 0)
	{
		if (index >= 0 && index < NUM_GUN_HP_TYPES)
		{
			return GUN_HP_TYPES[index];
		}
	}
	else if (index >= 0 && index < count)
	{
		return hpGunTypes.data()[index];
	}
	return HP_NONE;
}

// How far the gun's munition flies: at the muzzle velocity for its
// lifetime; a missile flies at the muzzle velocity for the motor's delay,
// accelerates while the motor burns and keeps the speed it then has for the
// rest of its lifetime. Worked out once; 0 (and an error, every time) when
// the munition or its motor is unknown.
float Archetype::Gun::get_munition_range() const
{
	if (munitionRangeValid)
	{
		return munitionRange;
	}

	munitionRange = 0.0f;

	const Equipment* projectile = equipment.Get(projectileArchID.id);
	if (!projectile || projectile->get_class_type() != MUNITION)
	{
		COMMON_ERROR("Gun::get_munition_range() failed: Couldn't find [Munition] %s for [Gun] %s", projectileArchID.get_string(), archID.get_string());
		return munitionRange;
	}

	const Munition* munition = static_cast<const Munition*>(projectile);
	if (munition->motorID.IsEmpty())
	{
		munitionRange = munition->lifeTime * muzzleVelocity;
		munitionRangeValid = true;
		return munitionRange;
	}

	const MotorData* motor = motors.Get(munition->motorID.id);
	if (!motor)
	{
		COMMON_ERROR("Gun::get_munition_range() failed: Couldn't find [Motor] %s for [Munition] %s for [Gun] %s",
			munition->motorID.get_string(), projectileArchID.get_string(), archID.get_string());
		return munitionRange;
	}

	munitionRange = motor->delay * muzzleVelocity;
	munitionRange += motor->lifetime * motor->lifetime * motor->accel * 0.5f;
	munitionRange += muzzleVelocity * motor->lifetime;
	munitionRange += (motor->lifetime * motor->accel + muzzleVelocity) * (munition->lifeTime - motor->lifetime);
	munitionRangeValid = true;
	return munitionRange;
}

Archetype::MineDropper::MineDropper(ICliObj* cli) : Launcher(cli)
{
}

Archetype::CounterMeasureDropper::CounterMeasureDropper(ICliObj* cli) : Launcher(cli), aiRangeSq(0.0f)
{
}

bool Archetype::CounterMeasureDropper::read(INI_Reader& ini)
{
	if (Launcher::read(ini))
	{
	}
	else if (ini.is_value("ai_range"))
	{
		const float range = ini.get_value_float(0);
		aiRangeSq = range * range;
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::CounterMeasureDropper::redefine(const Root& root)
{
	Launcher::redefine(root);
	aiRangeSq = static_cast<const CounterMeasureDropper&>(root).aiRangeSq;
}

//-----------------------------------------------------------------------------
// The projectiles
//-----------------------------------------------------------------------------

ARCHETYPE_INDEX Archetype::Munition::BEAM_ARCH_INDEX = -1;

Archetype::Projectile::Projectile(ICliObj* cli) : Equipment(cli), lifeTime(0.0f), ownerSafeTime(-1.0f),
	requiresAmmo(false), forceGunOri(false), lootAppearance(nullptr)
{
}

bool Archetype::Projectile::read(INI_Reader& ini)
{
	if (Equipment::read(ini))
	{
	}
	else if (ini.is_value("lifetime"))
	{
		lifeTime = ini.get_value_float(0);
	}
	else if (ini.is_value("owner_safe_time"))
	{
		ownerSafeTime = ini.get_value_float(0);
	}
	else if (ini.is_value("requires_ammo"))
	{
		requiresAmmo = ini.get_value_bool(0);
	}
	else if (ini.is_value("force_gun_ori"))
	{
		forceGunOri = ini.get_value_bool(0);
	}
	else if (ini.is_value("loot_appearance"))
	{
		lootAppearance = equipment.Get(ID_String(ini.get_value_string()));
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Projectile::redefine(const Root& root)
{
	const Projectile& other = static_cast<const Projectile&>(root);

	Equipment::redefine(root);
	lifeTime = other.lifeTime;
	ownerSafeTime = other.ownerSafeTime;
	requiresAmmo = other.requiresAmmo;
	forceGunOri = other.forceGunOri;
}

Archetype::Equipment* Archetype::Projectile::get_loot_appearance()
{
	return lootAppearance ? lootAppearance : this;
}

Archetype::Munition::Munition(ICliObj* cli) : Projectile(cli), hullDamage(0.0f), energyDamage(0.0f), seeker(SeekerType::None),
	timeToLock(0.0f), seekerRange(0.0f), seekerFovDeg(1.0f), maxAngularVelocity(100.0f), detonationDist(0.0f),
	hpType(HP_GUN), cruiseDisruptor(false)
{
	type = OBJECT_BULLET;
}

bool Archetype::Munition::read(INI_Reader& ini)
{
	if (Projectile::read(ini))
	{
	}
	else if (ini.is_value("damage") || ini.is_value("hull_damage"))
	{
		hullDamage = ini.get_value_float(0);
	}
	else if (ini.is_value("energy_damage"))
	{
		energyDamage = ini.get_value_float(0);
	}
	else if (ini.is_value("weapon_type"))
	{
		weaponType = ini.get_value_string();
	}
	else if (ini.is_value("motor"))
	{
		motorID = ini.get_value_string();
	}
	else if (ini.is_value("seeker"))
	{
		// A seeker makes the munition a guided one.
		const char* value = ini.get_value_string();
		if (!_stricmp("dumb", value))
		{
			seeker = SeekerType::Dumb;
		}
		else if (!_stricmp("lock", value))
		{
			seeker = SeekerType::Lock;
		}
		else
		{
			seeker = SeekerType::None;
		}
		type = seeker != SeekerType::None ? OBJECT_GUIDED : OBJECT_BULLET;
	}
	else if (ini.is_value("time_to_lock"))
	{
		timeToLock = ini.get_value_float(0);
	}
	else if (ini.is_value("seeker_range"))
	{
		seekerRange = ini.get_value_float(0);
	}
	else if (ini.is_value("seeker_fov_deg"))
	{
		seekerFovDeg = static_cast<float>(cos(static_cast<double>(ini.get_value_float(0) * MUL_DEG_TO_RAD)));
	}
	else if (ini.is_value("max_angular_velocity"))
	{
		maxAngularVelocity = ini.get_value_float(0);
	}
	else if (ini.is_value("detonation_dist"))
	{
		const float dist = ini.get_value_float(0);
		detonationDist = dist * dist;
	}
	else if (ini.is_value("hp_type"))
	{
		hpType = DecodeHpType(ini.get_value_string());
		if (hpType == HP_NONE)
		{
			hpType = HP_GUN;
		}
	}
	else if (ini.is_value("cruise_disruptor"))
	{
		cruiseDisruptor = ini.get_value_bool(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Munition::redefine(const Root& root)
{
	const Munition& other = static_cast<const Munition&>(root);

	Projectile::redefine(root);
	hullDamage = other.hullDamage;
	energyDamage = other.energyDamage;
	weaponType = other.weaponType;
	motorID = other.motorID;
	timeToLock = other.timeToLock;
	seekerRange = other.seekerRange;
	seekerFovDeg = other.seekerFovDeg;
	maxAngularVelocity = other.maxAngularVelocity;
}

// A munition without a DA archetype file is a beam: it holds the engine's
// beam archetype (LoadBeamArchIdx). The others load as every archetype.
bool Archetype::Munition::load()
{
	if (*archName.value == '\0')
	{
		engineIndex = BEAM_ARCH_INDEX;
		DALib::Engine->hold_archetype(engineIndex);
		refCount++;
		return true;
	}
	return Root::load();
}

// A beam only lets go of the beam archetype.
void Archetype::Munition::free_resources()
{
	if (*archName.value != '\0')
	{
		Root::free_resources();
		return;
	}

	if (engineIndex != -1)
	{
		DALib::Engine->release_archetype(engineIndex);
		engineIndex = -1;
	}
	if (cliObj)
	{
		cliObj->free_resources();
	}
}

void Archetype::Munition::LoadBeamArchIdx()
{
	if (BEAM_ARCH_INDEX == -1)
	{
		BEAM_ARCH_INDEX = DALib::Engine->allocate_archetype(PartName("BEAM_ARCH"));
	}
}

void Archetype::Munition::FreeBeamArchIdx()
{
	if (BEAM_ARCH_INDEX != -1)
	{
		DALib::Engine->release_archetype(BEAM_ARCH_INDEX);
		BEAM_ARCH_INDEX = -1;
	}
}

Archetype::Mine::Mine(ICliObj* cli) : Projectile(cli), linearDrag(0.0f), detonationDist(0.0f), seekDist(0.0f),
	acceleration(-1.0f), topSpeed(40.0f)
{
	type = OBJECT_MINE;
	requiresAmmo = true;
}

bool Archetype::Mine::read(INI_Reader& ini)
{
	if (Projectile::read(ini))
	{
	}
	else if (ini.is_value("linear_drag"))
	{
		linearDrag = ini.get_value_float(0);
	}
	else if (ini.is_value("detonation_dist"))
	{
		detonationDist = ini.get_value_float(0);
	}
	else if (ini.is_value("seek_dist"))
	{
		seekDist = ini.get_value_float(0);
	}
	else if (ini.is_value("acceleration"))
	{
		acceleration = ini.get_value_float(0);
	}
	else if (ini.is_value("top_speed"))
	{
		topSpeed = ini.get_value_float(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::Mine::redefine(const Root& root)
{
	const Mine& other = static_cast<const Mine&>(root);

	Projectile::redefine(root);
	linearDrag = other.linearDrag;
	detonationDist = other.detonationDist;
	seekDist = other.seekDist;
	topSpeed = other.topSpeed;
	acceleration = other.acceleration;
}

Archetype::CounterMeasure::CounterMeasure(ICliObj* cli) : Projectile(cli), linearDrag(0.0f), range(0.0f), diversionPctg(0)
{
	requiresAmmo = true;
}

bool Archetype::CounterMeasure::read(INI_Reader& ini)
{
	if (Projectile::read(ini))
	{
	}
	else if (ini.is_value("linear_drag"))
	{
		linearDrag = ini.get_value_float(0);
	}
	else if (ini.is_value("range"))
	{
		range = ini.get_value_float(0);
	}
	else if (ini.is_value("diversion_pctg"))
	{
		diversionPctg = static_cast<int>(ini.get_value_float(0));
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::CounterMeasure::redefine(const Root& root)
{
	const CounterMeasure& other = static_cast<const CounterMeasure&>(root);

	Projectile::redefine(root);
	linearDrag = other.linearDrag;
	range = other.range;
	diversionPctg = other.diversionPctg;
}

//-----------------------------------------------------------------------------
// MotorData
//-----------------------------------------------------------------------------

// One value of a [Motor] section.
bool Archetype::MotorData::read(INI_Reader& ini)
{
	if (ini.is_value("nickname"))
	{
		archID = ini.get_value_string();
	}
	else if (ini.is_value("accel"))
	{
		accel = ini.get_value_float(0);
	}
	else if (ini.is_value("lifetime"))
	{
		lifetime = ini.get_value_float(0);
	}
	else if (ini.is_value("delay"))
	{
		delay = ini.get_value_float(0);
	}
	else
	{
		return false;
	}
	return true;
}

void Archetype::MotorData::redefine(const MotorData& other)
{
	accel = other.accel;
	lifetime = other.lifetime;
	delay = other.delay;
}

//-----------------------------------------------------------------------------
// CollisionGroup
//-----------------------------------------------------------------------------

Archetype::CollisionGroup::CollisionGroup() : next(nullptr), id(SUBOBJ_ID_NONE), type(1), hitPts(0), separable(false),
	destroyParent(false), rootHealthProxy(false), parentImpulse(0.0f), childImpulse(0.0f), mass(1.0f),
	hasRotationInertia(false), rotationInertia(0.0f, 0.0f, 0.0f), explosionResistance(1.0f), linkedEquipType(0),
	linkedEquipDamage(0.0f)
{
}

Archetype::CollisionGroup::~CollisionGroup()
{
}

//-----------------------------------------------------------------------------
// Asteroids
//-----------------------------------------------------------------------------

Archetype::Asteroid::Asteroid(ICliObj* cli) : Root(cli), detectRadius(25.0f), offsetDist(0.0f), rechargeTime(1000.0f)
{
	type = OBJECT_ASTEROID;
}

bool Archetype::Asteroid::read(INI_Reader& ini)
{
	if (Root::read(ini))
	{
	}
	else if (ini.is_value("detect_radius"))
	{
		detectRadius = ini.get_value_float(0);
	}
	else if (ini.is_value("explosion_offset"))
	{
		offsetDist = ini.get_value_float(0);
	}
	else if (ini.is_value("recharge_time"))
	{
		rechargeTime = ini.get_value_float(0);
	}
	else
	{
		return false;
	}
	return true;
}

float Archetype::Asteroid::get_detect_radius() const
{
	return detectRadius;
}

float Archetype::Asteroid::get_offset_dist() const
{
	return offsetDist;
}

float Archetype::Asteroid::get_recharge_time() const
{
	return rechargeTime;
}

Archetype::DynamicAsteroid::DynamicAsteroid(ICliObj* cli) : Root(cli)
{
	type = OBJECT_DYNAMIC_ASTEROID;
}

// No values of its own.
bool Archetype::DynamicAsteroid::read(INI_Reader& ini)
{
	return Root::read(ini);
}

// Every [Asteroid] / [AsteroidMine] and [DynamicAsteroid] section of a file:
// the number of asteroids and dynamic asteroids added. A nickname that is
// known is reported (by the database) and the second archetype deleted.
int Archetype::LoadAsteroids(const char* file_name, ICliObjFactory* factory)
{
	const size_t asteroidCount = asteroids.map.size();
	const size_t dynamicCount = dynamicAsteroids.map.size();

	INI_Reader ini;
	if (ini.open(file_name, false))
	{
		while (ini.read_header())
		{
			if (ini.is_header("Asteroid") || ini.is_header("AsteroidMine"))
			{
				ICliObj* cli = nullptr;
				if (factory)
				{
					factory->create(ASTEROID, &cli);
				}

				Asteroid* arch = new Asteroid(cli);
				while (ini.read_value())
				{
					if (ini.is_value("inherit"))
					{
						const ID_String id = ini.get_value_string();
						if (const Asteroid* base = GetAsteroid(id.id))
						{
							const ID_String nickname = arch->archID;
							if (cli)
							{
								cli->AddRef();
								cli->copy(base->cliObj);
							}
							*arch = Asteroid(*base);
							if (arch->cliObj)
							{
								arch->cliObj->Release();
							}
							arch->cliObj = cli;
							arch->archID = nickname;
						}
						else
						{
							COMMON_WARNING("'inherit' failed. couldn't find %s", id.get_string());
						}
					}
					else
					{
						arch->read(ini);
					}
				}
				if (!AddArchetype(asteroids, arch, "Asteroid"))
				{
					delete arch;
				}
			}
			else if (ini.is_header("DynamicAsteroid"))
			{
				ICliObj* cli = nullptr;
				if (factory)
				{
					factory->create(DYNAMIC_ASTEROID, &cli);
				}

				DynamicAsteroid* arch = new DynamicAsteroid(cli);
				while (ini.read_value())
				{
					arch->read(ini);
				}
				if (!AddArchetype(dynamicAsteroids, arch, "DynamicAsteroid"))
				{
					delete arch;
				}
			}
		}
	}
	return static_cast<int>(asteroids.map.size() - asteroidCount + dynamicAsteroids.map.size() - dynamicCount);
}

Archetype::Asteroid* Archetype::GetAsteroid(unsigned int id)
{
	return asteroids.Get(id);
}

Archetype::Asteroid* Archetype::GetAsteroidByName(const ID_String& nickname)
{
	return asteroids.Get(nickname);
}

unsigned int Archetype::GetAsteroidID(const ID_String& nickname)
{
	return nickname.id;
}

Archetype::DynamicAsteroid* Archetype::GetDynamicAsteroid(unsigned int id)
{
	return dynamicAsteroids.Get(id);
}

Archetype::DynamicAsteroid* Archetype::GetDynamicAsteroidByName(const ID_String& nickname)
{
	return dynamicAsteroids.Get(nickname);
}

unsigned int Archetype::GetDynamicAsteroidID(const ID_String& nickname)
{
	return nickname.id;
}

void Archetype::EnumAsteroids(ArchEnumerator* enumerator)
{
	asteroids.Enum(enumerator);
}

void Archetype::EnumDynamicAsteroids(ArchEnumerator* enumerator)
{
	dynamicAsteroids.Enum(enumerator);
}

//-----------------------------------------------------------------------------
// Shutdown
//-----------------------------------------------------------------------------

// Every database (and the beam archetype). An archetype still loaded is
// released until it is not (a warning says how many references were left)
// before it is deleted.
void Archetype::Free()
{
	FreeArchetypes(solars, [](const Solar* arch, int count)
	{
		COMMON_WARNING("Archetype::Solar %s has %d dangling references.\n", arch->archID.get_string(), count);
	});
	FreeArchetypes(ships, [](const Ship* arch, int count)
	{
		COMMON_WARNING("Archetype::Ship %s has %d dangling references.", arch->archID.get_string(), count);
	});
	FreeArchetypes(equipment, [](const Equipment* arch, int count)
	{
		COMMON_WARNING("Archetype::Equipment %s has %d dangling references.\n", arch->archID.get_string(), count);
	});

	for (const auto& entry : motors.map)
	{
		delete entry.second;
	}
	motors.map.clear();

	Munition::FreeBeamArchIdx();

	FreeArchetypes(simples, [](const Root* arch, int count)
	{
		COMMON_WARNING("Archetype::SimpleDB %s has %d dangling references.\n", arch->archID.get_string(), count);
	});
	FreeArchetypes(asteroids, [](const Asteroid* arch, int count)
	{
		COMMON_WARNING("Archetype::Asteroid %s has %d dangling references.", arch->archID.get_string(), count);
	});
	FreeArchetypes(dynamicAsteroids, [](const DynamicAsteroid* arch, int count)
	{
		COMMON_WARNING("Archetype::DynamicAsteroid %s has %d dangling references.", arch->archID.get_string(), count);
	});
}
