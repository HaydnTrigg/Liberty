#pragma once

#ifndef EQOBJ_H
#define EQOBJ_H

#include <list>
#include <vector>

#include <Common/CEqObj.h>
#include <Common/DamageEntry.h>
#include <Common/EquipDescVector.h>
#include <Common/ID_String.h>

#include "GameObject.h"
#include "ServerFuse.h"

/*
 * EqObj.h
 *
 * The server's object of everything with equipment (a CEqObj): ships and
 * solars. On top of GameObject it has the server side of each piece of
 * equipment (ServerEquip), the fuses lit on it, the ships on their way to
 * its docks, and the damage model of the parts: hull, collision groups,
 * equipment, shields and energy. What the object loses becomes loot.
 *
 * Damage is collected by the process_* / damage_* / destroy_* functions into
 * a DamageList and applied by apply_damage_list, which tells the
 * controllers and the AI and lights or puts out the fuses the hit points
 * pass.
 */

class CArchGroup;
class CEquip;
class CEShield;
struct LootLaunch;
struct ServerEquip;

namespace Archetype
{
	struct Equipment;
}

struct EqObj : public GameObject
{
	// A ship on its way to one of the docks of this one (pub::SpaceObj::Dock):
	// it is watched until it reaches the dock.
	struct Docking
	{
		int dock;							// the index of the dock (CEqObj::launch_pos)
		unsigned int object;
	};

	EqObj();
	virtual ~EqObj();

	// IObjInspect
	virtual bool is_dying() const;

	// IObjAffect
	virtual int fire_weapons(const unsigned short* guns, unsigned int count, const Vector* target, int client);
	virtual int tractor_objects(const unsigned short& tractor, const std::vector<IObjRW*>& objects, int client);
	virtual int tractor_single(const unsigned short& tractor, IObjRW* object, int client);
	virtual int set_gun_target(const unsigned short& gun, IObjRW* target, unsigned short sub_obj, int client);
	virtual int toggle_item(const unsigned short& id, bool on, int client);
	virtual int use_item(unsigned short id, unsigned int count, int client);

	// GameObject
	virtual bool object_destroyed(DestroyType type, unsigned int killer);
	virtual void kill();
	virtual bool update(float delta);
	virtual void process_damage_hit(const DamageHit& hit, DamageList& damage);
	virtual void process_munition_impact(const MunitionImpact& impact, DamageList& damage);
	virtual void process_explosion_damage(const ExplosionDamageEvent& explosion, DamageList& damage);
	virtual void apply_damage_list(DamageList& damage);
	virtual void limit_damage(DamageList& damage, float relative_health);
	virtual bool damage_hull(float damage, DamageList& damage_list);

	// Lights a fuse at 'fuse_t' of its time line (or lights it again) on a part
	// of the object; 'lifetime' replaces the fuse's own unless it is -1.
	// False if the fuse is not known.
	virtual bool light_fuse(unsigned int inflictor, const ID_String& fuse, unsigned short sub_obj, float fuse_t, float lifetime);
	virtual void get_loot(EquipDescVector& loot);
	virtual void process_explosion_damage_hull(const ExplosionDamageEvent& explosion, DamageList& damage);

	// Once the CObject is made: the server side of the equipment, and the
	// fuses the hit points of the hull and the collision groups have passed.
	void init_equipment();

	// What the fuse actions do (relative: a part of the hit points; else down
	// to 'hit_pts'). False if there is no such group / hardpoint.
	void damage_root(float hit_pts, bool relative, DamageList& damage);
	bool damage_group(const char* group, float hit_pts, bool relative, DamageList& damage);
	bool destroy_group(const char* group, DamageEntry::SubObjFate fate, DamageList& damage);
	bool damage_hp_attachment(const char* hardpoint, float hit_pts, bool relative, DamageList& damage);
	bool destroy_hp_attachment(const char* hardpoint, DamageEntry::SubObjFate fate, DamageList& damage);
	bool dump_cargo(const char* hardpoint, DamageList& damage);
	bool destroy_shields(DamageList& damage);

	void connect_equipment();
	void disconnect_equipment();
	void create_server_equip(unsigned short id);
	ServerEquip* find_server_equip(unsigned short id);

	bool unlight_fuse(const ID_String& fuse, unsigned short sub_obj, float fuse_t);
	bool is_fuse_burning() const;

	// The object's explosion (its archetype's) and what it leaves.
	void explode();
	void drop_loot(const EquipDescVector& loot);

	// The damage of an explosion to the parts (the shields take it all if
	// one is up), and of a munition to a shield.
	void process_explosion_damage_external(const ExplosionDamageEvent& explosion, DamageList& damage);
	bool process_explosion_damage_shield(const ExplosionDamageEvent& explosion, DamageList& damage);
	void process_explosion_damage_energy(const ExplosionDamageEvent& explosion, DamageList& damage);
	void munition_hit_shield(CEShield* shield, const Archetype::Munition* munition, DamageList& damage);

	// The parts lose hit points (true: the part is destroyed; for a shield:
	// it went off- or online), or are destroyed with a fate.
	bool damage_equipment(const CEquip* equip, float damage, DamageList& damage_list);
	bool damage_shield(const CEquip* shield, float damage, DamageList& damage_list);
	bool damage_collision_group(const CArchGroup* group, float damage, DamageList& damage_list);
	bool damage_energy(float damage, DamageList& damage_list);
	void destroy_collision_group(const CArchGroup* group, DamageEntry::SubObjFate fate, DamageList& damage, bool contents);
	void destroy_equipment(const CEquip* equip, DamageEntry::SubObjFate fate, DamageList& damage);
	void destroy_cargo_pod(const CEquip* pod, DamageEntry::SubObjFate fate, DamageList& damage);
	void damage_linked_equipment(const CArchGroup* group, DamageList& damage);
	void destroy_group_contents(const CArchGroup* group, DamageList& damage);

	// apply_damage_list per kind of part.
	void apply_hull_damage(const DamageList& damage, const DamageEntry& entry);
	void apply_equipment_damage(const DamageList& damage, const DamageEntry& entry);
	void apply_energy_damage(const DamageList& damage, const DamageEntry& entry);
	void apply_group_damage(const DamageList& damage, DamageEntry& entry);

	// Loot of an item of the object (thrown off at random; the number of
	// loot objects made), of a piece of equipment that is shot off.
	int make_loot(const EquipDesc& item, std::vector<LootLaunch>& loot);
	bool make_equipment_loot(const CEquip* equip, LootLaunch& loot);

	void decay_cargo(float delta);

	// The consumables (the number used).
	int use_repair_kits(unsigned short id, const Archetype::Equipment* kit, int count);
	int use_shield_batteries(unsigned short id, const Archetype::Equipment* battery, int count);

	// Starts or stops an animation of the object (a dock opening ...): 0 none,
	// 1 it changed (CEqObj::activate).
	int activate(bool on, unsigned int index);

	// The ships on their way to the docks (the star system updates the object
	// while there are any). A ship that reaches the dock of a gate goes
	// through, one that reaches another dock lands or moors.
	void add_docking(int dock, unsigned int object);
	bool remove_docking(int dock, unsigned int object);
	void update_docking(float delta);
	bool is_docking(unsigned int object) const;

	CEqObj* ceqobj() const
	{
		return CObjectCast<CEqObj>(cobj);
	}

	unsigned int get_owner_player() const
	{
		return csimple()->GetOwnerPlayer();
	}

	std::list<Docking> dockings;
	float decayTimer;						// the time since the cargo last decayed
	std::list<ServerEquip*> equipment;		// the server side of the equipment (owned)
	std::list<ServerFuse> fuses;			// the fuses lit on the object
	bool dying;								// a death fuse is lit, or the object is destroyed
};

#endif // EQOBJ_H
