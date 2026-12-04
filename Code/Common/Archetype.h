#pragma once

#ifndef ARCHETYPE_H
#define ARCHETYPE_H

#include <list>
#include <map>
#include <vector>

#include <DACOM/DACOM.h>
#include <EngBase/IAnim.h>		// SCRIPT_SET_ARCH
#include <x86math/3dMath.h>

#include "CacheString.h"
#include "CommReferrable.h"
#include "Common.h"
#include "ExplosionArch.h"
#include "ID_String.h"
#include "SubObjectID.h"

/*
 * Archetype.h
 *
 * The archetypes (the kinds of things: ships, solars, equipment, asteroids
 * ...) Common.dll reads from the game's ini files, by nickname id. Every
 * archetype derives from Root; get_class_type() says which class it is. The
 * explosions are in ExplosionArch.h; the archetype id functions the network
 * code uses without the classes (SmallIDToLargeID, LargeIDToSmallID,
 * GetArchMaxHitPts) are in Common.h.
 *
 * Root and EqObj write their copy constructor, operator= and destructor out
 * of line; every class below them has the implicit ones. The client hangs an
 * object of its own on each archetype (ICliObj, made by the ICliObjFactory it
 * hands to the loaders). Members are named after the ini keys they are read
 * from; defaults in parentheses.
 */

class INI_Reader;
struct CollisionGroupDesc;
struct IEngineInstance;
struct IFileSystem;

namespace PhyArch
{
	struct Part;
}

// What a hardpoint takes (hp_type in the ini files). 4 - 66 are the names of
// Ship::read's hp_type table; 0 - 3 are what the equipment classes'
// get_hp_type return: none (Equipment), cargo (Commodity), internal (Power,
// Engine, Scanner, Tractor, RepairDroid, RepairKit, ShieldBattery, Armor) and
// ammunition (the projectiles).
enum HpAttachmentType : int
{
	HP_NONE = 0,
	HP_CARGO = 1,
	HP_INTERNAL = 2,
	HP_AMMO = 3,
	HP_GUN = 4,
	HP_SHIELD_GENERATOR = 5,
	HP_FIGHTER_SHIELD_GENERATOR = 6,
	HP_ELITE_SHIELD_GENERATOR = 7,
	HP_FREIGHTER_SHIELD_GENERATOR = 8,
	HP_THRUSTER = 9,
	HP_TORPEDO = 10,
	HP_MINE_DROPPER = 11,
	HP_COUNTERMEASURE_DROPPER = 12,
	HP_TURRET = 13,
	HP_CARGO_POD = 14,
	HP_GUN_SPECIAL_1 = 15,
	HP_GUN_SPECIAL_2 = 16,
	HP_GUN_SPECIAL_3 = 17,
	HP_GUN_SPECIAL_4 = 18,
	HP_GUN_SPECIAL_5 = 19,
	HP_GUN_SPECIAL_6 = 20,
	HP_GUN_SPECIAL_7 = 21,
	HP_GUN_SPECIAL_8 = 22,
	HP_GUN_SPECIAL_9 = 23,
	HP_GUN_SPECIAL_10 = 24,
	HP_TURRET_SPECIAL_1 = 25,
	HP_TURRET_SPECIAL_2 = 26,
	HP_TURRET_SPECIAL_3 = 27,
	HP_TURRET_SPECIAL_4 = 28,
	HP_TURRET_SPECIAL_5 = 29,
	HP_TURRET_SPECIAL_6 = 30,
	HP_TURRET_SPECIAL_7 = 31,
	HP_TURRET_SPECIAL_8 = 32,
	HP_TURRET_SPECIAL_9 = 33,
	HP_TURRET_SPECIAL_10 = 34,
	HP_TORPEDO_SPECIAL_2 = 35,		// (the ini table has special_1 after special_2)
	HP_TORPEDO_SPECIAL_1 = 36,
	HP_FIGHTER_SHIELD_SPECIAL_1 = 37,
	HP_FIGHTER_SHIELD_SPECIAL_2 = 38,
	HP_FIGHTER_SHIELD_SPECIAL_3 = 39,
	HP_FIGHTER_SHIELD_SPECIAL_4 = 40,
	HP_FIGHTER_SHIELD_SPECIAL_5 = 41,
	HP_FIGHTER_SHIELD_SPECIAL_6 = 42,
	HP_FIGHTER_SHIELD_SPECIAL_7 = 43,
	HP_FIGHTER_SHIELD_SPECIAL_8 = 44,
	HP_FIGHTER_SHIELD_SPECIAL_9 = 45,
	HP_FIGHTER_SHIELD_SPECIAL_10 = 46,
	HP_ELITE_SHIELD_SPECIAL_1 = 47,
	HP_ELITE_SHIELD_SPECIAL_2 = 48,
	HP_ELITE_SHIELD_SPECIAL_3 = 49,
	HP_ELITE_SHIELD_SPECIAL_4 = 50,
	HP_ELITE_SHIELD_SPECIAL_5 = 51,
	HP_ELITE_SHIELD_SPECIAL_6 = 52,
	HP_ELITE_SHIELD_SPECIAL_7 = 53,
	HP_ELITE_SHIELD_SPECIAL_8 = 54,
	HP_ELITE_SHIELD_SPECIAL_9 = 55,
	HP_ELITE_SHIELD_SPECIAL_10 = 56,
	HP_FREIGHTER_SHIELD_SPECIAL_1 = 57,
	HP_FREIGHTER_SHIELD_SPECIAL_2 = 58,
	HP_FREIGHTER_SHIELD_SPECIAL_3 = 59,
	HP_FREIGHTER_SHIELD_SPECIAL_4 = 60,
	HP_FREIGHTER_SHIELD_SPECIAL_5 = 61,
	HP_FREIGHTER_SHIELD_SPECIAL_6 = 62,
	HP_FREIGHTER_SHIELD_SPECIAL_7 = 63,
	HP_FREIGHTER_SHIELD_SPECIAL_8 = 64,
	HP_FREIGHTER_SHIELD_SPECIAL_9 = 65,
	HP_FREIGHTER_SHIELD_SPECIAL_10 = 66,
};

namespace Archetype
{
	struct CargoPod;
	struct CollisionGroup;
	struct Root;

	// The class of an archetype (Root::get_class_type).
	enum AClassType : int
	{
		ROOT = 0,
		EQOBJ = 1,
		SOLAR = 2,
		SHIP = 3,
		ASTEROID = 4,
		DYNAMIC_ASTEROID = 5,
		EQUIPMENT = 6,
		ATTACHED_EQUIPMENT = 7,
		LOOT_CRATE = 8,
		CARGO_POD = 9,
		COMMODITY = 10,
		POWER = 11,
		ENGINE = 12,
		SHIELD = 13,
		SHIELD_GENERATOR = 14,
		THRUSTER = 15,
		LAUNCHER = 16,
		GUN = 17,
		MINE_DROPPER = 18,
		COUNTER_MEASURE_DROPPER = 19,
		SCANNER = 20,
		LIGHT = 21,
		TRACTOR = 22,
		ATTACHED_FX_EQUIP = 23,
		INTERNAL_FX_EQUIP = 24,
		REPAIR_DROID = 25,
		REPAIR_KIT = 26,
		SHIELD_BATTERY = 27,
		CLOAKING_DEVICE = 28,
		TRADE_LANE_EQUIP = 29,
		PROJECTILE = 30,
		MUNITION = 31,
		MINE = 32,
		COUNTER_MEASURE = 33,
		ARMOR = 34,
	};

	// The client's object of an archetype (Root::cliObj), the client's
	// Archetype::CliRoot. Common.dll counts its references with the
	// archetype's, has it read the values and [LOD] sections Root::read does
	// not know, and passes redefine / inherit / free_resources on to it.
	struct DACOM_NO_VTABLE ICliObj
	{
		virtual void AddRef() = 0;
		virtual void Release() = 0;
		virtual bool read(INI_Reader& ini) = 0;				// a value Root::read does not know
		virtual bool read_lod(INI_Reader& ini) = 0;			// a [LOD] section of the archetype
		virtual void redefine(const ICliObj* other) = 0;		// Root::redefine
		virtual void set_archetype(Root* arch) = 0;			// after the section was read
		virtual void free_resources() = 0;					// Root::free_resources
		virtual void copy(const ICliObj* other) = 0;			// 'inherit'
		virtual void load(bool param) = 0;
	};

	// The client's factory of its archetype objects: the loaders call create
	// with the class of each archetype they read (DataConfig::startup).
	struct DACOM_NO_VTABLE ICliObjFactory
	{
		virtual long create(AClassType type, ICliObj** obj) = 0;
	};

	// The visitor of EnumSimples / EnumShips / EnumSolars / EnumEquipment
	// ...: called with every archetype of the kind until it returns false.
	struct DACOM_NO_VTABLE ArchEnumerator
	{
		virtual bool enumerate(Root* arch) = 0;
	};

	// The base of every archetype.
	struct COMMON_DEC Root
	{
		virtual ~Root();
		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);
		virtual bool load();

		virtual AClassType get_class_type() const
		{
			return ROOT;
		}

	protected:
		virtual void free_resources();

	public:
		Root(ICliObj* cli = 0);
		Root(const Root& other);

		void AddRef();

		int GetRef() const
		{
			return refCount;
		}

		int Release();
		INSTANCE_INDEX create_instance(IEngineInstance* handler) const;
		ARCHETYPE_INDEX get_engine_index() const;

		unsigned int get_id() const
		{
			return archID.id;
		}

		const PhyArch::Part* get_phy_part(unsigned int part) const;

		SCRIPT_SET_ARCH get_script_index() const
		{
			return scriptIndex;
		}

		bool is_loaded() const;
		const Root& operator=(const Root& other);

	protected:
		void free_physical_representation();
		bool init_physical_representation();

	public:
		ICliObj* cliObj;				// the client's object
		ID_String archID;				// nickname
		CacheString archName;			// DA_archetype / attachment_archetype (the file)
		unsigned int type;				// type (the object type table)
		unsigned int idsName;			// ids_name
		unsigned int idsInfo;			// ids_info
		float hitPoints;				// hit_pts (100)
		float mass;						// mass (1)
		ID_String explosionArch;		// explosion_arch
		float explosionResistance;		// explosion_resistance (1)
		Vector rotationInertia;			// rotation_inertia
		bool hasRotationInertia;
		bool phantomPhysics;			// phantom_physics
		int refCount;
		ARCHETYPE_INDEX engineIndex;				// the DA archetype (-1: not loaded)
		SCRIPT_SET_ARCH scriptIndex;	// the animation script set (-1)
		std::map<unsigned int, PhyArch::Part> phyParts;	// the parts of the .sur file
	};

	// A fuse an object or a collision group lights when its hit points fall
	// to hitPts (fuse = name, time, hit points).
	struct FuseIgnition
	{
		ID_String fuse;
		float fuseT;					// where on the fuse's time line it starts
		float hitPts;
	};

	class FuseIgnitionList : public std::list<FuseIgnition>
	{
	};

	// A dock of an object (docking_sphere = type, hardpoint, radius[,
	// animation]).
	struct DockHardpointInfo
	{
		float radius;					// the object launched from it is clear outside it
		CacheString hardpoint;			// (lower case)
		CacheString animation;
		int type;						// 3, 4, 5: moor points
	};

	// A shield_link line of an EqObj: the shield's archetype, its sub-object
	// id (from the EqObj's ShieldIdMaker), its hardpoint and the hardpoints it
	// covers.
	struct COMMON_DEC ShieldLink
	{
		ShieldLink() : shieldID(SUBOBJ_ID_NONE)
		{
		}

		ID_String shieldArch;
		unsigned short shieldID;
		CacheString hardpoint;
		std::vector<CacheString> linkedHardpoints;
	};

	// An archetype with equipment, collision groups and docks.
	struct COMMON_DEC EqObj : public Root
	{
		EqObj(ICliObj* cli = 0);
		EqObj(const EqObj& other);
		virtual ~EqObj();

		bool dock_terminal_valid(int terminal) const
		{
			return terminal != -1 && static_cast<unsigned int>(terminal) < dockInfo.size();
		}

		virtual AClassType get_class_type() const
		{
			return EQOBJ;
		}

		const CollisionGroup* get_group_by_id(unsigned short id) const;
		const CollisionGroup* get_group_by_name(const CacheString& name) const;

		bool get_undamaged_collision_group_list(std::list<CollisionGroupDesc>& groups) const;

		const EqObj& operator=(const EqObj& other);
		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		// The collision group after 'group' (the first for null); false at
		// the end.
		bool traverse_groups(const CollisionGroup*& group) const;

		CollisionGroup* collisionGroups;			// the first of the list (linked by next)
		SubObjectID::ShieldIdMaker shieldIDMaker;	// the ids of the shield links
		std::vector<ShieldLink> shieldLinks;			// shield_link
		FuseIgnitionList fuseIgnitions;				// fuse
		bool nomad;									// nomad
		bool dockingCamera;							// docking_camera (true)
		std::vector<DockHardpointInfo> dockInfo;		// docking_sphere
	};

	struct COMMON_DEC Ship : public EqObj, public CommReferrable
	{
		// The hardpoints of one hp_type line.
		struct HpType
		{
			HpAttachmentType type;
			std::vector<CacheString> hardpoints;
		};

		Ship(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return SHIP;
		}

		// The hardpoints that take this kind of equipment.
		const std::vector<CacheString>* get_legal_hps(HpAttachmentType type) const;

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		static const int MAX_EXHAUST_NOZZLES;

		CacheString bayDoorAnim;				// bay_door_anim
		CacheString hpBaySurface;				// HP_bay_surface
		CacheString hpBayExternal;				// HP_bay_external
		CacheString hpTractorSource;			// HP_tractor_source ("HpHeadlight")
		unsigned int idsInfo1;					// ids_info1
		unsigned int idsInfo2;					// ids_info2
		unsigned int idsInfo3;					// ids_info3
		unsigned int shipClass;					// ship_class
		int numExhaustNozzles;					// num_exhaust_nozzles (9)
		float holdSize;							// hold_size
		float linearDrag;						// linear_drag (100)
		Vector angularDrag;						// angular_drag (0.75)
		Vector steeringTorque;					// steering_torque (2000)
		float nudgeForce;						// nudge_force
		float strafeForce;						// strafe_force
		float strafePowerUsage;					// strafe_power_usage
		float maxBankAngle;						// max_bank_angle (radians)
		std::vector<HpType> hpTypes;				// hp_type
		int nanobotLimit;						// nanobot_limit (-1)
		int shieldBatteryLimit;					// shield_battery_limit (-1)
	};

	struct COMMON_DEC Solar : public EqObj
	{
		Solar(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return SOLAR;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		bool destructible;						// destructible
		bool unknown95;							// (copied, neither constructed nor read)
		float solarRadius;						// solar_radius (500)
		int toughness;							// toughness
		CacheString openAnim;					// open_anim
		CacheString jumpOutHp;					// jump_out_hp
		ID_String loadoutID;					// loadout
	};

	// The base of the equipment archetypes.
	struct COMMON_DEC Equipment : public Root
	{
		virtual HpAttachmentType get_hp_type() const
		{
			return HP_NONE;
		}

		// What the equipment looks like as loot, and in a cargo pod.
		virtual Equipment* get_loot_appearance()
		{
			return this;
		}

		virtual CargoPod* get_pod_appearance()
		{
			return 0;
		}

		virtual bool is_attached() const
		{
			return false;
		}

		Equipment(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return EQUIPMENT;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float volume;							// volume
		bool useCount;							// use_count (true)
		unsigned int unitsPerContainer;			// units_per_container (1)
		ID_String tractoredExplosion;			// tractored_explosion
		bool lootable;							// lootable (true)
	};

	struct COMMON_DEC LootCrate : public Equipment
	{
		LootCrate(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return LOOT_CRATE;
		}
	};

	// A good.
	struct COMMON_DEC Commodity : public Equipment
	{
		Commodity(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return COMMODITY;
		}

		float get_decay_per_second() const;

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_CARGO;
		}

		virtual Equipment* get_loot_appearance();
		virtual CargoPod* get_pod_appearance();
		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float decayPerSecond;					// decay_per_second
		Equipment* lootAppearance;				// loot_appearance (null: the commodity itself)
		CargoPod* podAppearance;				// pod_appearance
	};

	// A power plant.
	struct COMMON_DEC Power : public Equipment
	{
		Power(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return POWER;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_INTERNAL;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float capacity;							// capacity
		float chargeRate;						// charge_rate
		float thrustCapacity;					// thrust_capacity
		float thrustChargeRate;					// thrust_charge_rate
	};

	struct COMMON_DEC Scanner : public Equipment
	{
		Scanner(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return SCANNER;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_INTERNAL;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float powerUsage;						// power_usage
		float range;							// range (1000)
		float cargoScanRange;					// cargo_scan_range
	};

	struct COMMON_DEC Light : public Equipment
	{
		Light(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return LIGHT;
		}

		virtual bool read(INI_Reader& ini);

		bool alwaysOn;							// always_on (true)
		bool dockingLight;						// docking_light
	};

	struct COMMON_DEC Tractor : public Equipment
	{
		Tractor(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return TRACTOR;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_INTERNAL;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float maxLength;						// max_length
		float reachSpeed;						// reach_speed (100)
	};

	struct COMMON_DEC RepairDroid : public Equipment
	{
		RepairDroid(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return REPAIR_DROID;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_INTERNAL;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float repairRate;						// repair_rate (hit points per second)
	};

	// (Its read and get_loot_appearance are ShieldBattery's code.)
	struct COMMON_DEC RepairKit : public Equipment
	{
		RepairKit(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return REPAIR_KIT;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_INTERNAL;
		}

		virtual Equipment* get_loot_appearance();
		virtual bool read(INI_Reader& ini);

		Equipment* lootAppearance;				// loot_appearance (null: the kit itself)
	};

	struct COMMON_DEC ShieldBattery : public Equipment
	{
		ShieldBattery(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return SHIELD_BATTERY;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_INTERNAL;
		}

		virtual Equipment* get_loot_appearance();
		virtual bool read(INI_Reader& ini);

		Equipment* lootAppearance;				// loot_appearance (null: the battery itself)
	};

	struct COMMON_DEC AttachedFXEquip : public Equipment
	{
		AttachedFXEquip(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return ATTACHED_FX_EQUIP;
		}
	};

	struct COMMON_DEC InternalFXEquip : public Equipment
	{
		InternalFXEquip(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return INTERNAL_FX_EQUIP;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		CacheString useAnimation;				// use_animation
	};

	struct COMMON_DEC TradeLaneEquip : public Equipment
	{
		TradeLaneEquip(ICliObj* cli = 0) : Equipment(cli)
		{
		}

		virtual AClassType get_class_type() const
		{
			return TRADE_LANE_EQUIP;
		}
	};

	struct COMMON_DEC Engine : public Equipment
	{
		Engine(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return ENGINE;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_INTERNAL;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float maxForce;							// max_force
		float linearDrag;						// linear_drag
		float powerUsage;						// power_usage
		float cruisePowerUsage;					// cruise_power_usage
		float cruiseChargeTime;					// cruise_charge_time
		bool indestructible;					// indestructible
		float reverseFraction;					// reverse_fraction
	};

	struct COMMON_DEC Armor : public Equipment
	{
		Armor(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return ARMOR;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_INTERNAL;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float hitPtsScale;						// hit_pts_scale (1)
	};

	// Equipment mounted on a hardpoint of its own.
	struct COMMON_DEC AttachedEquipment : public Equipment
	{
		AttachedEquipment(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return ATTACHED_EQUIPMENT;
		}

		virtual bool is_attached() const
		{
			return true;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		ID_String separationExplosion;			// separation_explosion
		ID_String debrisType;					// debris_type
		float childImpulse;						// child_impulse
		float parentImpulse;					// parent_impulse
		CacheString hpChild;					// HP_child
		int toughness;							// toughness
	};

	struct COMMON_DEC CargoPod : public AttachedEquipment
	{
		CargoPod(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return CARGO_POD;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_CARGO_POD;
		}
	};

	struct COMMON_DEC CloakingDevice : public AttachedEquipment
	{
		CloakingDevice(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return CLOAKING_DEVICE;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float powerUsage;						// power_usage
		float cloakinTime;						// cloakin_time
		float cloakoutTime;						// cloakout_time
		ID_String cloakinFx;					// cloakin_fx
		ID_String cloakoutFx;					// cloakout_fx
	};

	// (The constructor sets Root's hit points to 0.)
	struct COMMON_DEC Shield : public AttachedEquipment
	{
		Shield(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return SHIELD;
		}
	};

	struct COMMON_DEC ShieldGenerator : public AttachedEquipment
	{
		ShieldGenerator(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return SHIELD_GENERATOR;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return hpType;
		}

		HpAttachmentType get_hp_type_by_index(int index) const;
		int get_number_of_hp_types() const;
		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		HpAttachmentType hpType;				// hp_type (HP_SHIELD_GENERATOR)
		ID_String shieldType;					// shield_type
		float regenerationRate;					// regeneration_rate
		float maxCapacity;						// max_capacity
		float constantPowerDraw;				// constant_power_draw
		float rebuildPowerDraw;					// rebuild_power_draw
		float offlineThreshold;					// offline_threshold
		float offlineRebuildTime;				// offline_rebuild_time
		std::vector<HpAttachmentType> hpShieldTypes;	// hp_shield_type
	};

	struct COMMON_DEC Thruster : public AttachedEquipment
	{
		Thruster(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return THRUSTER;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_THRUSTER;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float powerUsage;						// power_usage
		float maxForce;							// max_force
	};

	// The base of the guns and droppers.
	struct COMMON_DEC Launcher : public AttachedEquipment
	{
		Launcher(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return LAUNCHER;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float damagePerFire;					// damage_per_fire
		float powerUsage;						// power_usage
		float refireDelay;						// refire_delay
		float muzzleVelocity;					// muzzle_velocity
		ID_String projectileArchID;				// projectile_archetype
		CacheString useAnimation;				// use_animation
	};

	struct COMMON_DEC Gun : public Launcher
	{
		Gun(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return GUN;
		}

		virtual HpAttachmentType get_hp_type() const;
		HpAttachmentType get_hp_type_by_index(int index) const;

		// The range of the gun's munition (cached).
		float get_munition_range() const;

		int get_number_of_hp_types() const;
		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float dispersionAngle;					// dispersion_angle (radians)
		float turnRate;							// turn_rate (radians; 15 degrees)
		float turretLimits[4];					// gun_azimuth min / max, gun_elevation min / max (degrees)
		bool limitedAzimuth;					// gun_azimuth spans 1 - 360 degrees
		bool limitedElevation;					// gun_elevation ditto
		bool autoTurret;						// auto_turret
		std::vector<HpAttachmentType> hpGunTypes;	// hp_gun_type
		mutable bool munitionRangeValid;
		mutable float munitionRange;
	};

	struct COMMON_DEC MineDropper : public Launcher
	{
		MineDropper(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return MINE_DROPPER;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_MINE_DROPPER;
		}
	};

	struct COMMON_DEC CounterMeasureDropper : public Launcher
	{
		CounterMeasureDropper(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return COUNTER_MEASURE_DROPPER;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_COUNTERMEASURE_DROPPER;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float aiRangeSq;						// ai_range (kept squared)
	};

	// The base of the munitions, mines and countermeasures.
	struct COMMON_DEC Projectile : public Equipment
	{
		Projectile(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return PROJECTILE;
		}

		virtual Equipment* get_loot_appearance();
		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float lifeTime;							// lifetime
		float ownerSafeTime;					// owner_safe_time (-1)
		bool requiresAmmo;						// requires_ammo
		bool forceGunOri;						// force_gun_ori: fires along the gun, not at the target
		Equipment* lootAppearance;				// loot_appearance (null: the projectile itself)
	};

	struct COMMON_DEC Munition : public Projectile
	{
		enum class SeekerType
		{
			None,
			Dumb,
			Lock
		};

		Munition(ICliObj* cli = 0);

		// The DA archetype of the beams (BEAM_ARCH_INDEX).
		static void FreeBeamArchIdx();
		static void LoadBeamArchIdx();

		virtual AClassType get_class_type() const
		{
			return MUNITION;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_AMMO;
		}

		bool is_guided() const
		{
			return seeker == SeekerType::Lock;
		}

		virtual bool load();
		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

	protected:
		virtual void free_resources();

		static ARCHETYPE_INDEX BEAM_ARCH_INDEX;

	public:
		float hullDamage;						// damage / hull_damage
		float energyDamage;						// energy_damage
		ID_String weaponType;					// weapon_type
		ID_String motorID;						// motor
		SeekerType seeker;						// seeker: 0 none, 1 dumb, 2 lock
		float timeToLock;						// time_to_lock
		float seekerRange;						// seeker_range
		float seekerFovDeg;						// seeker_fov_deg (kept as its cosine; 1)
		float maxAngularVelocity;				// max_angular_velocity (100)
		float detonationDist;					// detonation_dist (kept squared)
		HpAttachmentType hpType;				// hp_type (HP_GUN)
		bool cruiseDisruptor;					// cruise_disruptor
	};

	struct COMMON_DEC Mine : public Projectile
	{
		Mine(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return MINE;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_AMMO;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float linearDrag;						// linear_drag
		float detonationDist;					// detonation_dist: a ship this near sets it off
		float seekDist;							// seek_dist (0: it does not seek)
		float acceleration;						// acceleration (-1: no limit)
		float topSpeed;							// top_speed (40)
	};

	struct COMMON_DEC CounterMeasure : public Projectile
	{
		CounterMeasure(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return COUNTER_MEASURE;
		}

		virtual HpAttachmentType get_hp_type() const
		{
			return HP_AMMO;
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const Root& other);

		float linearDrag;						// linear_drag
		float range;							// range: the missiles it can divert
		int diversionPctg;						// diversion_pctg: the chance per missile, percent
	};

	// A damage object of a collision group: the archetype mounted on the
	// hardpoint when the group is damaged (dmg_hp / dmg_obj, group_dmg_hp /
	// group_dmg_obj). They compare by archetype.
	struct COMMON_DEC DamageObjInfo
	{
		bool operator==(const DamageObjInfo& other) const
		{
			return dmgObj.id == other.dmgObj.id;
		}

		bool operator<(const DamageObjInfo& other) const
		{
			return dmgObj.id < other.dmgObj.id;
		}

		bool operator!=(const DamageObjInfo& other) const
		{
			return !(*this == other);
		}

		bool operator>(const DamageObjInfo& other) const
		{
			return !(*this < other) && !(*this == other);
		}

		DamageObjInfo()
		{
		}

		CacheString dmgHp;						// the hardpoint
		ID_String dmgObj;						// the archetype
	};

	class COMMON_DEC DamageObjInfoList : public std::list<DamageObjInfo>
	{
	public:
		// Every entry has a hardpoint and an archetype (the low 30 bits of
		// its id).
		bool IsValid()
		{
			for (iterator it = begin(); it != end(); ++it)
			{
				if (*(*it).dmgHp.value == '\0' || ((*it).dmgObj.id & 0x3FFFFFFF) == 0)
				{
					return false;
				}
			}
			return true;
		}

		DamageObjInfoList()
		{
		}

		~DamageObjInfoList()
		{
		}
	};

	// A collision group of an EqObj archetype; the groups are a list linked
	// by 'next'.
	struct COMMON_DEC CollisionGroup
	{
		CollisionGroup();
		~CollisionGroup();

		CollisionGroup* next;
		unsigned short id;						// the sub-object id (SUBOBJ_ID_NONE)
		CacheString obj;						// obj (the part)
		unsigned int type;						// type (a name table; 1)
		int hitPts;								// hit_pts
		bool separable;							// separable
		bool destroyParent;						// destroy_parent
		bool rootHealthProxy;					// root_health_proxy
		float parentImpulse;					// parent_impulse
		float childImpulse;						// child_impulse
		float mass;								// mass (1)
		bool hasRotationInertia;
		Vector rotationInertia;					// rotation_inertia
		ID_String separationExplosion;			// separation_explosion
		ID_String debrisType;					// debris_type
		float explosionResistance;				// explosion_resistance (1)
		DamageObjInfoList parentDmgObjs;		// dmg_hp / dmg_obj
		DamageObjInfoList groupDmgObjs;			// group_dmg_hp / group_dmg_obj
		FuseIgnitionList fuses;					// fuse
		unsigned int linkedEquipType;			// linked_equip (an equipment class from a name table)
		float linkedEquipDamage;				// linked_equip (the second value)
	};

	// The archetype of the asteroids of a field.
	struct COMMON_DEC Asteroid : public Root
	{
		Asteroid(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return ASTEROID;
		}

		float get_detect_radius() const;
		float get_offset_dist() const;
		float get_recharge_time() const;
		virtual bool read(INI_Reader& ini);

		float detectRadius;						// detect_radius (25): the mine's phantom
		float offsetDist;						// explosion_offset
		float rechargeTime;						// recharge_time (1000)
	};

	// (The constructor only sets Root's type.)
	struct COMMON_DEC DynamicAsteroid : public Root
	{
		DynamicAsteroid(ICliObj* cli = 0);

		virtual AClassType get_class_type() const
		{
			return DYNAMIC_ASTEROID;
		}

		virtual bool read(INI_Reader& ini);
	};

	// A missile's motor ([Motor] of the munition files; GetMotor). Not
	// exported; it has a vtable but no virtual destructor.
	struct MotorData final
	{
		MotorData() : delay(0.0f), accel(15.0f), lifetime(1.5f)
		{
		}

		virtual bool read(INI_Reader& ini);
		virtual void redefine(const MotorData& other);

		ID_String archID;						// nickname
		float delay;							// delay
		float accel;							// accel
		float lifetime;							// lifetime
	};

	// Every archetype of a kind, until the enumerator returns false.
	COMMON_DEC void EnumAsteroids(ArchEnumerator* enumerator);
	COMMON_DEC void EnumDynamicAsteroids(ArchEnumerator* enumerator);
	COMMON_DEC void EnumEquipment(ArchEnumerator* enumerator);
	COMMON_DEC void EnumShips(ArchEnumerator* enumerator);
	COMMON_DEC void EnumSimples(ArchEnumerator* enumerator);
	COMMON_DEC void EnumSolars(ArchEnumerator* enumerator);

	COMMON_DEC void Free();
	COMMON_DEC void FreeExplosions();

	// The archetypes by id and by nickname, and the ids of nicknames.
	COMMON_DEC Asteroid* GetAsteroid(unsigned int id);
	COMMON_DEC Asteroid* GetAsteroidByName(const ID_String& nickname);
	COMMON_DEC unsigned int GetAsteroidID(const ID_String& nickname);
	COMMON_DEC DynamicAsteroid* GetDynamicAsteroid(unsigned int id);
	COMMON_DEC DynamicAsteroid* GetDynamicAsteroidByName(const ID_String& nickname);
	COMMON_DEC unsigned int GetDynamicAsteroidID(const ID_String& nickname);
	COMMON_DEC Equipment* GetEquipment(unsigned int id);
	COMMON_DEC Equipment* GetEquipmentByName(const ID_String& nickname);
	COMMON_DEC unsigned int GetEquipmentID(const ID_String& nickname);
	COMMON_DEC Explosion* GetExplosion(const ID_String& nickname);
	COMMON_DEC const MotorData* GetMotor(unsigned int id);
	COMMON_DEC Ship* GetShip(unsigned int id);
	COMMON_DEC Ship* GetShipByName(const ID_String& nickname);
	COMMON_DEC unsigned int GetShipID(const ID_String& nickname);
	COMMON_DEC Root* GetSimple(unsigned int id);
	COMMON_DEC Root* GetSimpleByName(const ID_String& nickname);
	COMMON_DEC unsigned int GetSimpleID(const ID_String& nickname);
	COMMON_DEC Solar* GetSolar(unsigned int id);
	COMMON_DEC Solar* GetSolarByName(const ID_String& nickname);
	COMMON_DEC unsigned int GetSolarID(const ID_String& nickname);

	// The index-th archetype id of a class, and the number of them.
	COMMON_DEC unsigned int GetId(AClassType type, unsigned int index);
	COMMON_DEC unsigned int GetIdCount(AClassType type);

	// The engine archetype and the script set of an archetype file (its
	// file system or its path): each pointer that is given is filled in
	// (the script set only while it is -1).
	COMMON_DEC bool Load(IFileSystem* file_system, ARCHETYPE_INDEX* archetype, SCRIPT_SET_ARCH* script);
	COMMON_DEC bool Load(const char* path, ARCHETYPE_INDEX* archetype, SCRIPT_SET_ARCH* script);

	// The loaders of the ini files: the number of archetypes read. The client
	// hands its factory; with 'redefine' a section may replace an archetype
	// that exists.
	COMMON_DEC int LoadAsteroids(const char* file_name, ICliObjFactory* factory);
	COMMON_DEC int LoadEquipment(const char* file_name, bool redefine, ICliObjFactory* factory);
	COMMON_DEC bool LoadExplosion(INI_Reader& ini, bool redefine);
	COMMON_DEC int LoadShips(const char* file_name, bool redefine, ICliObjFactory* factory);
	COMMON_DEC int LoadSimples(const char* file_name, bool redefine, ICliObjFactory* factory);
	COMMON_DEC int LoadSolar(const char* file_name, bool redefine, ICliObjFactory* factory);
}

#endif // ARCHETYPE_H
