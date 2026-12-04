#pragma once

#ifndef CEQOBJ_H
#define CEQOBJ_H

#include <list>
#include <vector>

#include <x86math/3dMath.h>

#include "CArchGroupManager.h"
#include "CEquipManager.h"
#include "CSimple.h"
#include "CollisionGroupDesc.h"
#include "Common.h"
#include "Costume.h"
#include "EquipDescVector.h"
#include "INotify.h"

/*
 * CEqObj.h
 *
 * A CSimple with equipment (CEquipManager) and collision groups
 * (CArchGroupManager): the base of ships and solars. It also has a
 * reputation (vibe), a comm appearance and voice, a base it belongs to or is
 * docked at, docks of its own with their animations, power and a cloak, and
 * the behaviour manager of its AI.
 */

class CEquip;
class EquipDescList;
class IBehaviorManager;
struct CacheString;
struct DamageList;
struct EquipDesc;
struct IObjRW;

namespace Archetype
{
	struct DockHardpointInfo;
	struct EqObj;
	struct Equipment;
}

// The result of CEqObj::activate (the enumerators are not known).
enum ObjActivateResult : int
{
};

struct COMMON_DEC CEqObj : public CSimple
{
	// The bits of set_control_exclusion / is_control_excluded: 1 the
	// behaviour manager does not run (update), 4 the player's controls are
	// taken (the client's keys and guns); 2 is not known.
	enum ControlExclusion : unsigned int
	{
		EXCLUDE_BEHAVIOR = 0x1,
		EXCLUDE_UNKNOWN2 = 0x2,
		EXCLUDE_PLAYER = 0x4,
		EXCLUDE_ALL = EXCLUDE_BEHAVIOR | EXCLUDE_UNKNOWN2 | EXCLUDE_PLAYER,
	};

	// What a CEqObj is made with: CSimple's parameters and the base, the
	// reputation, the comm appearance, the equipment and the collision
	// groups.
	struct CreateParms : public CSimple::CreateParms
	{
		CreateParms() : base(0), vibe(-1), voiceID(0)
		{
		}

		unsigned int base;
		int vibe;					// -1: none
		Costume costume;
		unsigned int voiceID;
		EquipDescVector equipment;
		CollisionGroupList collisionGroups;
	};

	int is_cloaked() const
	{
		return cloakPercentage >= 1.0f;
	}

	float get_cloak_percentage() const
	{
		return cloakPercentage;
	}

	virtual bool is_targetable() const
	{
		return targetable && !is_cloaked();
	}

	// One docking animation: whether it runs, its script instance (-1: none),
	// the script's time at the last update and the archetype's docking point
	// it animates.
	struct COMMON_DEC DockAnimInfo
	{
		DockAnimInfo() : active(false), index(-1), time(0.0f), dockPoint(nullptr)
		{
		}

		bool active;
		int index;
		float time;
		const Archetype::DockHardpointInfo* dockPoint;
	};

	// The behaviour id of an object without a behaviour manager (what the AI
	// reports as its behaviour; -1: none).
	struct BehaviorID
	{
		BehaviorID() : id(-1)
		{
		}

		BehaviorID(int value) : id(value)
		{
		}

		operator int() const
		{
			return id;
		}

		int id;
	};

protected:
	virtual void init(const CreateParms& parms);

public:
	virtual void load_equip_and_cargo(const EquipDescVector& equipment, bool merge);
	virtual void clear_equip_and_cargo();
	virtual void get_equip_desc_list(EquipDescVector& equipment) const;
	virtual bool add_item(const EquipDesc& item);
	virtual ObjActivateResult activate(bool on, unsigned int index);

	virtual bool get_activate_state(std::vector<bool>& states);

	virtual void disconnect(IObjRW* object);
	virtual void disconnect(INotify* notify);
	virtual void connect(INotify* notify);
	virtual void notify(INotify::Event event, void* data);
	virtual void flush_animations();
	virtual float get_total_hit_pts() const;
	virtual float get_total_max_hit_pts() const;
	virtual float get_total_relative_health() const;
	virtual bool get_sub_obj_velocity(unsigned short sub_obj, Vector& velocity) const;
	virtual bool get_sub_obj_center_of_mass(unsigned short sub_obj, Vector& center) const;
	virtual bool get_sub_obj_hit_pts(unsigned short sub_obj, float& hit_pts) const;
	virtual bool set_sub_obj_hit_pts(unsigned short sub_obj, float hit_pts);
	virtual bool get_sub_obj_max_hit_pts(unsigned short sub_obj, float& hit_pts) const;
	virtual bool get_sub_obj_relative_health(unsigned short sub_obj, float& health) const;
	virtual unsigned short inst_to_subobj_id(INSTANCE_INDEX instance) const;
	virtual INSTANCE_INDEX sub_obj_id_to_inst(unsigned short sub_obj) const;
	virtual void destroy_sub_objs(const DamageList& damage, bool explode);
	virtual int enumerate_sub_objs() const;

protected:
	virtual CEquip* alloc_equip(unsigned short id, Archetype::Equipment* archetype, bool temporary);
	virtual void link_shields();

public:
	void attaching_damaged_obj(const CacheString& hardpoint);
	float attitude_towards(const CEqObj* other) const;
	void attitude_towards_symmetrical(float& attitude, const CEqObj* other, float& other_attitude) const;
	void clear_arch_groups();
	virtual void connect(IObjDB* database);
	IBehaviorManager* create_behavior_interface(IObjRW* object, int type);
	virtual void disable_controllers();
	virtual void disconnect(IObjDB* database);
	virtual void enable_controllers();

	Archetype::EqObj* eqobjarch() const
	{
		return reinterpret_cast<Archetype::EqObj*>(archetype);
	}

	unsigned int get_base_name() const;
	IBehaviorManager* get_behavior_interface();

	void get_collision_group_description(std::list<CollisionGroupDesc>& groups) const;

	bool get_explosion_dmg_bounding_sphere(float& radius, Vector& center) const;
	virtual unsigned int get_name() const;

	bool is_base() const
	{
		return base != 0;
	}

	bool is_dock() const
	{
		return dockTarget != 0;
	}

	unsigned int get_base() const
	{
		return base;
	}

	const unsigned int& get_dock_target() const
	{
		return dockTarget;
	}

	float get_power() const
	{
		return power;
	}

	void set_power(float value)
	{
		power = value;
	}

	float get_max_power() const
	{
		return maxPower;
	}

	float get_power_ratio() const
	{
		if (maxPower <= 0.0f)
		{
			return 0.0f;
		}
		return power / maxPower;
	}

	int get_vibe() const
	{
		return vibe;
	}

	bool is_control_excluded(unsigned int flags) const;
	bool is_damaged_obj_attached(const CacheString& hardpoint) const;
	bool launch_pos(Vector& position, Matrix& orientation, int dock) const;

	void load_arch_groups(const std::list<CollisionGroupDesc>& groups);

	virtual void remake_physical(const PhySys::CreateParms& parms, float mass);
	void set_control_exclusion(unsigned int flags);
	bool sync_cargo(const EquipDescList& cargo);
	virtual void unmake_physical();
	virtual int update(float delta, unsigned int flags);

	static CEqObj* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CEQOBJ_MASK) == CEQOBJ_MASK ? static_cast<CEqObj*>(object) : nullptr;
	}

	static CEqObj* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

protected:
	CEqObj(Class object_class = CEQOBJ_MASK);
	virtual ~CEqObj();

	bool add_cargo_item(const EquipDesc& item);
	bool add_equipped_item(const EquipDesc& item);
	void compute_explosion_dmg_bounding_sphere(float& radius, Vector& center) const;
	void init_docking_points(unsigned int base);

private:
	void destroy_equipment(const DamageList& damage, bool explode);
	void update_docking_animations(float delta);

public:
	CEquipManager equipManager;
	int vibe;								// the reputation (-1: none)
	Costume commCostume;
	unsigned int voiceID;
	float cloakPercentage;					// 1: cloaked
	CArchGroupManager archGroupManager;
	bool recovers;							// a destroyed hull and its launchers come back (multiplayer solars that are not a mission's; the server's EqObj)
	unsigned int base;						// the base it is docked at or belongs to
	unsigned int dockTarget;
	INotify* notifier;						// told about the object's events (connect / disconnect)
	mutable bool explosionSphereValid;		// the explosion's sphere is computed (on the first request)
	mutable float explosionRadius;
	mutable Vector explosionCenter;			// in the object's frame
	std::vector<DockAnimInfo> dockAnimations;
	unsigned int controlExclusion;			// a mask (set_control_exclusion)
	IBehaviorManager* behaviorManager;		// the AI (get_behavior_interface)
	float power;
	float maxPower;
	BehaviorID behaviorID;
};

#endif // CEQOBJ_H
