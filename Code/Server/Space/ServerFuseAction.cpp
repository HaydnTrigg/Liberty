#include <stdlib.h>
#include <string.h>

#include <EngBase/IHardpoint.h>

#include <Common/Archetype.h>
#include <Common/CArchGroup.h>
#include <Common/CArchGroupManager.h>
#include <Common/CArchGrpTraverser.h>
#include <Common/CEqObj.h>
#include <Common/CEquipTraverser.h>
#include <Common/CExternalEquip.h>
#include <Common/CShip.h>
#include <Common/INI_Reader.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/EqObj.h"
#include "Space/ServerFuseAction.h"
#include "Space/SpaceDefs.h"

/*
 * ServerFuseAction.cpp
 *
 * The actions of the server's fuses: their values, what they do, and the
 * copy of their values.
 */

namespace
{
	// The name of the group / hardpoint that stands for a random one.
	const CacheString& RandomName()
	{
		static const CacheString random("random");
		return random;
	}

	// The damage list of a damage action, inflicted by the object that lit
	// the fuse.
	DamageList FuseDamage(unsigned int inflictor, unsigned int inflictor_player)
	{
		DamageList damage;
		damage.set_cause(DC_FUSE);
		damage.set_inflictor_id(inflictor);
		damage.set_inflictor_owner_player(inflictor_player);
		return damage;
	}

	// A random value between low and high.
	float RandomRange(float low, float high)
	{
		const int r = rand();
		return low + (high - low) * (r / 32768.0f);
	}

	// "absolute" damage types take the hit points as the value to leave.
	bool IsRelative(const char* value, bool ignore_case)
	{
		return (ignore_case ? _stricmp(value, "absolute") : strcmp(value, "absolute")) != 0;
	}

	// The fates a destroy action knows.
	void ReadFate(const char* value, DamageEntry::SubObjFate& fate, bool loot)
	{
		if (strcmp(value, "debris") == 0)
		{
			fate = DamageEntry::SOF_DEBRIS;
		}
		else if (strcmp(value, "disappear") == 0)
		{
			fate = DamageEntry::SOF_DISAPPEAR;
		}
		else if (loot && strcmp(value, "loot") == 0)
		{
			fate = DamageEntry::SOF_LOOT_SILENT;
		}
	}
}

//-----------------------------------------------------------------------------
// ServerFuseAction
//-----------------------------------------------------------------------------

GameObject* ServerFuseAction::FindInOwnerSystem(unsigned int id) const
{
	if (owner == nullptr || owner->starSystem == nullptr)
	{
		return nullptr;
	}
	return owner->starSystem->find(id, OBJ_SHIPS);
}

unsigned int ServerFuseAction::GetInflictorPlayer(unsigned int id) const
{
	GameObject* inflictor = FindInOwnerSystem(id);
	return inflictor != nullptr ? inflictor->csimple()->GetOwnerPlayer() : 0;
}

//-----------------------------------------------------------------------------
// DestroyRootAction
//-----------------------------------------------------------------------------

FuseAction* DestroyRootAction::Clone() const
{
	DestroyRootAction* action = new DestroyRootAction;
	action->FuseAction::CopyArchProperties(*this);
	return action;
}

bool DestroyRootAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		ReadFuseActionValue(ini);
	}
	return true;
}

void DestroyRootAction::Trigger(unsigned int object, unsigned short sub_obj)
{
	if (!IsTriggered())
	{
		owner->object_destroyed(FUSE, object);
	}
	FuseAction::Trigger(object, sub_obj);
}

//-----------------------------------------------------------------------------
// DamageRootAction
//-----------------------------------------------------------------------------

FuseAction* DamageRootAction::Clone() const
{
	DamageRootAction* action = new DamageRootAction;
	action->CopyArchProperties(*this);
	return action;
}

bool DamageRootAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ReadFuseActionValue(ini))
		{
			continue;
		}

		if (ini.is_value("damage_type"))
		{
			relative = IsRelative(ini.get_value_string(), true);
		}
		else if (ini.is_value("hitpoints"))
		{
			hitpoints = ini.get_value_int(0);
		}
	}
	return true;
}

void DamageRootAction::Trigger(unsigned int object, unsigned short sub_obj)
{
	if (!IsTriggered())
	{
		DamageList damage = FuseDamage(object, GetInflictorPlayer(object));
		owner->damage_root(static_cast<float>(hitpoints), relative, damage);
		owner->apply_damage_list(damage);
	}
	FuseAction::Trigger(object, sub_obj);
}

void DamageRootAction::CopyArchProperties(const DamageRootAction& other)
{
	FuseAction::CopyArchProperties(other);
	hitpoints = other.hitpoints;
	relative = other.relative;
}

//-----------------------------------------------------------------------------
// DestroyGroupAction
//-----------------------------------------------------------------------------

FuseAction* DestroyGroupAction::Clone() const
{
	DestroyGroupAction* action = new DestroyGroupAction;
	action->CopyArchProperties(*this);
	return action;
}

bool DestroyGroupAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ReadFuseActionValue(ini))
		{
			continue;
		}

		if (ini.is_value("group_name"))
		{
			groupName = CacheString(ini.get_value_string());
		}
		else if (ini.is_value("fate"))
		{
			ReadFate(ini.get_value_string(), fate, false);
		}
	}
	return true;
}

void DestroyGroupAction::Trigger(unsigned int object, unsigned short sub_obj)
{
	if (!IsTriggered())
	{
		if (_stricmp(groupName, RandomName()) == 0)
		{
			// One of the living groups takes the action's name. As shipped:
			// the pick counts from 1, so the first living group is never
			// taken and a pick of 0 takes none.
			CEqObj* eqobj = owner->ceqobj();
			const int living = eqobj->archGroupManager.NumLiving();
			if (living > 0)
			{
				const int pick = rand() * living / (RAND_MAX + 1);
				int count = 0;
				CArchGrpTraverser traverser;
				for (CArchGroup* group = eqobj->archGroupManager.Traverse(traverser); group != nullptr;
					group = eqobj->archGroupManager.Traverse(traverser))
				{
					if (group->state != 2 && group->state != 3 && ++count == pick)
					{
						groupName = group->Name();
						break;
					}
				}
			}
			else
			{
				groupName.clear();
			}
		}

		if (groupName.value[0] != 0)
		{
			DamageList damage = FuseDamage(object, GetInflictorPlayer(object));
			owner->destroy_group(groupName, fate, damage);
			owner->apply_damage_list(damage);
		}
	}
	FuseAction::Trigger(object, sub_obj);
}

void DestroyGroupAction::CopyArchProperties(const DestroyGroupAction& other)
{
	FuseAction::CopyArchProperties(other);
	groupName = other.groupName;
	fate = other.fate;
}

//-----------------------------------------------------------------------------
// DamageGroupAction
//-----------------------------------------------------------------------------

FuseAction* DamageGroupAction::Clone() const
{
	DamageGroupAction* action = new DamageGroupAction;
	action->CopyArchProperties(*this);
	return action;
}

bool DamageGroupAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ReadFuseActionValue(ini))
		{
			continue;
		}

		if (ini.is_value("group_name"))
		{
			groupName = CacheString(ini.get_value_string());
		}
		else if (ini.is_value("damage_type"))
		{
			relative = IsRelative(ini.get_value_string(), false);
		}
		else if (ini.is_value("hitpoints"))
		{
			hitpoints = ini.get_value_int(0);
		}
	}
	return true;
}

void DamageGroupAction::Trigger(unsigned int object, unsigned short sub_obj)
{
	if (!IsTriggered())
	{
		DamageList damage = FuseDamage(object, GetInflictorPlayer(object));
		owner->damage_group(groupName, static_cast<float>(hitpoints), relative, damage);
		owner->apply_damage_list(damage);
	}
	FuseAction::Trigger(object, sub_obj);
}

void DamageGroupAction::CopyArchProperties(const DamageGroupAction& other)
{
	FuseAction::CopyArchProperties(other);
	groupName = other.groupName;
	hitpoints = other.hitpoints;
	relative = other.relative;
}

//-----------------------------------------------------------------------------
// DestroyHardpointAttachmentAction
//-----------------------------------------------------------------------------

FuseAction* DestroyHardpointAttachmentAction::Clone() const
{
	DestroyHardpointAttachmentAction* action = new DestroyHardpointAttachmentAction;
	action->CopyArchProperties(*this);
	return action;
}

bool DestroyHardpointAttachmentAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ReadFuseActionValue(ini))
		{
			continue;
		}

		if (ini.is_value("hardpoint"))
		{
			hardpoint = CacheString(ini.get_value_string());
		}
		else if (ini.is_value("fate"))
		{
			ReadFate(ini.get_value_string(), fate, true);
		}
	}
	return true;
}

void DestroyHardpointAttachmentAction::Trigger(unsigned int object, unsigned short sub_obj)
{
	if (!IsTriggered())
	{
		if (_stricmp(hardpoint, RandomName()) == 0)
		{
			// One of the attached equipment that is not destroyed takes the
			// action's hardpoint. As shipped: the pick counts all attached
			// equipment from 1 (destroyed pieces too), and a pick of 0 takes
			// none.
			CEqObj* eqobj = owner->ceqobj();
			int count = 0;
			CEquipTraverser traverser(EQUIP_ATTACHED);
			for (CEquip* equip = eqobj->equipManager.Traverse(traverser); equip != nullptr;
				equip = eqobj->equipManager.Traverse(traverser))
			{
				if (!equip->IsDestroyed())
				{
					count++;
				}
			}

			if (count != 0)
			{
				const int pick = rand() * count / (RAND_MAX + 1);
				count = 0;
				traverser.Restart();
				for (CEquip* equip = eqobj->equipManager.Traverse(traverser); equip != nullptr;
					equip = eqobj->equipManager.Traverse(traverser))
				{
					if (++count == pick)
					{
						hardpoint = static_cast<CExternalEquip*>(equip)->GetParentHPName();
						break;
					}
				}
			}
			else
			{
				hardpoint.clear();
			}
		}

		if (hardpoint.value[0] != 0)
		{
			DamageList damage = FuseDamage(object, GetInflictorPlayer(object));
			owner->destroy_hp_attachment(hardpoint, fate, damage);
			owner->apply_damage_list(damage);
		}
	}
	FuseAction::Trigger(object, sub_obj);
}

void DestroyHardpointAttachmentAction::CopyArchProperties(const DestroyHardpointAttachmentAction& other)
{
	FuseAction::CopyArchProperties(other);
	hardpoint = other.hardpoint;
	fate = other.fate;
}

//-----------------------------------------------------------------------------
// DamageHardpointAttachmentAction
//-----------------------------------------------------------------------------

FuseAction* DamageHardpointAttachmentAction::Clone() const
{
	DamageHardpointAttachmentAction* action = new DamageHardpointAttachmentAction;
	action->CopyArchProperties(*this);
	return action;
}

bool DamageHardpointAttachmentAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ReadFuseActionValue(ini))
		{
			continue;
		}

		if (ini.is_value("hardpoint"))
		{
			hardpoint = CacheString(ini.get_value_string());
		}
		else if (ini.is_value("damage_type"))
		{
			relative = IsRelative(ini.get_value_string(), false);
		}
		else if (ini.is_value("hitpoints"))
		{
			hitpoints = ini.get_value_int(0);
		}
	}
	return true;
}

void DamageHardpointAttachmentAction::Trigger(unsigned int object, unsigned short sub_obj)
{
	if (!IsTriggered())
	{
		DamageList damage = FuseDamage(object, GetInflictorPlayer(object));
		owner->damage_hp_attachment(hardpoint, static_cast<float>(hitpoints), relative, damage);
		owner->apply_damage_list(damage);
	}
	FuseAction::Trigger(object, sub_obj);
}

void DamageHardpointAttachmentAction::CopyArchProperties(const DamageHardpointAttachmentAction& other)
{
	FuseAction::CopyArchProperties(other);
	hardpoint = other.hardpoint;
	hitpoints = other.hitpoints;
	relative = other.relative;
}

//-----------------------------------------------------------------------------
// IgniteFuseAction
//-----------------------------------------------------------------------------

FuseAction* IgniteFuseAction::Clone() const
{
	IgniteFuseAction* action = new IgniteFuseAction;
	action->CopyArchProperties(*this);
	return action;
}

bool IgniteFuseAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ReadFuseActionValue(ini))
		{
			continue;
		}

		if (ini.is_value("fuse"))
		{
			fuse.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("fuse_t"))
		{
			fuseT = ini.get_value_float(0);
		}
	}
	return true;
}

void IgniteFuseAction::Trigger(unsigned int object, unsigned short sub_obj)
{
	if (!IsTriggered())
	{
		owner->light_fuse(object, fuse, sub_obj, fuseT, -1.0f);
	}
	FuseAction::Trigger(object, sub_obj);
}

void IgniteFuseAction::UnTrigger(unsigned short sub_obj)
{
	FuseAction::UnTrigger(sub_obj);
	triggered = false;
	owner->unlight_fuse(fuse, sub_obj, fuseT);
}

void IgniteFuseAction::CopyArchProperties(const IgniteFuseAction& other)
{
	FuseAction::CopyArchProperties(other);
	fuse = other.fuse;
	fuseT = other.fuseT;
}

//-----------------------------------------------------------------------------
// ImpulseAction
//-----------------------------------------------------------------------------

FuseAction* ImpulseAction::Clone() const
{
	ImpulseAction* action = new ImpulseAction;
	action->CopyArchProperties(*this);
	return action;
}

bool ImpulseAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ReadFuseActionValue(ini))
		{
			continue;
		}

		if (ini.is_value("hardpoint"))
		{
			hardpoint = CacheString(ini.get_value_string());
		}
		else if (ini.is_value("force"))
		{
			force = ini.get_value_float(0);
		}
		else if (ini.is_value("radius"))
		{
			radius = ini.get_value_float(0);
		}
		else if (ini.is_value("damage"))
		{
			damage = ini.get_value_float(0);
		}
		else if (ini.is_value("pos_offset"))
		{
			posOffset = Vector(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
		}
	}
	return true;
}

void ImpulseAction::Trigger(unsigned int object, unsigned short sub_obj)
{
	if (!IsTriggered())
	{
		// An explosion of the action's values at the hardpoint (plus the
		// offset), caused by the object itself.
		GameObject* found;
		StarSystem* system;
		INSTANCE_INDEX parent = -1;
		HardpointInfo info;
		if (FindObject(owner->get_id(), found, system) && system != nullptr &&
			FindHardpoint_PS(owner->get_index(), hardpoint, parent, info))
		{
			HardpointToWorld(owner->get_index(), info);
			const Vector position = transpose_mul(info.orientation, posOffset) + info.point;

			Archetype::Explosion explosion(ID_String("FuseImpulse"));
			explosion.radius = radius;
			explosion.impulse = force;
			explosion.hullDamage = damage;

			ExplosionDamageEvent event;
			event.attackerID = owner->get_id();
			event.projectileID = owner->get_id();
			event.cause = DC_FUSE;
			event.position = position;
			event.explosion = &explosion;
			system->explosion(event);
		}
	}
	FuseAction::Trigger(object, sub_obj);
}

void ImpulseAction::CopyArchProperties(const ImpulseAction& other)
{
	FuseAction::CopyArchProperties(other);
	hardpoint = other.hardpoint;
	force = other.force;
	radius = other.radius;
	damage = other.damage;
	posOffset = other.posOffset;
}

//-----------------------------------------------------------------------------
// TumbleAction
//-----------------------------------------------------------------------------

FuseAction* TumbleAction::Clone() const
{
	TumbleAction* action = new TumbleAction;
	action->CopyArchProperties(*this);
	return action;
}

bool TumbleAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ReadFuseActionValue(ini))
		{
			continue;
		}

		if (ini.is_value("ang_drag_scale"))
		{
			angDragScale = ini.get_value_float(0);
		}
		else if (ini.is_value("turn_throttle_x"))
		{
			turnThrottleLow.x = ini.get_value_float(0);
			turnThrottleHigh.x = ini.get_value_float(1);
		}
		else if (ini.is_value("turn_throttle_y"))
		{
			turnThrottleLow.y = ini.get_value_float(0);
			turnThrottleHigh.y = ini.get_value_float(1);
		}
		else if (ini.is_value("turn_throttle_z"))
		{
			turnThrottleLow.z = ini.get_value_float(0);
			turnThrottleHigh.z = ini.get_value_float(1);
		}
		else if (ini.is_value("throttle"))
		{
			throttleLow = ini.get_value_float(0);
			throttleHigh = ini.get_value_float(1);
		}
		else if (ini.is_value("engine_kill"))
		{
			engineKill = ini.get_value_bool(0);
		}
	}
	return true;
}

void TumbleAction::Trigger(unsigned int object, unsigned short sub_obj)
{
	if (!IsTriggered())
	{
		// An AI ship without a behaviour tumbles: random turns and throttle,
		// its engine off if asked.
		CShip* ship = CObjectCast<CShip>(owner);
		if (owner->csimple()->GetOwnerPlayer() == 0 && ship != nullptr)
		{
			CEqObj* eqobj = owner->ceqobj();
			if (eqobj->get_behavior_interface() == nullptr)
			{
				ship->angularDragFactor = angDragScale;

				Vector turn;
				turn.x = RandomRange(turnThrottleLow.x, turnThrottleHigh.x);
				turn.y = RandomRange(turnThrottleLow.y, turnThrottleHigh.y);
				turn.z = RandomRange(turnThrottleLow.z, turnThrottleHigh.z);
				owner->set_axis_throttle(owner->get_transform().rotate(turn));
				owner->set_throttle(RandomRange(throttleLow, throttleHigh));

				if (engineKill)
				{
					// Every engine (the shipped fuse took the first, and
					// crashed on a ship without one).
					CEquipTraverser traverser(EQUIP_ENGINE);
					while (const CEquip* const engine = eqobj->equipManager.Traverse(traverser))
					{
						owner->toggle_item(engine->GetID(), false, 0);
					}
				}
			}
		}
	}
	FuseAction::Trigger(object, sub_obj);
}

void TumbleAction::CopyArchProperties(const TumbleAction& other)
{
	// As shipped: the turn throttles are not copied (a lit fuse turns
	// between 0 and 1).
	FuseAction::CopyArchProperties(other);
	angDragScale = other.angDragScale;
	throttleLow = other.throttleLow;
	throttleHigh = other.throttleHigh;
	engineKill = other.engineKill;
}

//-----------------------------------------------------------------------------
// MakeInvincibleAction
//-----------------------------------------------------------------------------

FuseAction* MakeInvincibleAction::Clone() const
{
	MakeInvincibleAction* action = new MakeInvincibleAction;
	action->CopyArchProperties(*this);
	return action;
}

bool MakeInvincibleAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (!ReadFuseActionValue(ini) && ini.is_value("turn_on"))
		{
			turnOn = ini.get_value_bool(0);
		}
	}
	return true;
}

void MakeInvincibleAction::Trigger(unsigned int object, unsigned short sub_obj)
{
	if (!IsTriggered())
	{
		Invulnerability invulnerability;
		invulnerability.id = 4;
		invulnerability.invulnerable = turnOn;
		invulnerability.playerProof = turnOn;
		invulnerability.maxHitPtsLoss = turnOn ? 0.0f : 1.0f;
		owner->set_invulnerability(invulnerability);
	}
	FuseAction::Trigger(object, sub_obj);
}

void MakeInvincibleAction::CopyArchProperties(const MakeInvincibleAction& other)
{
	FuseAction::CopyArchProperties(other);
	turnOn = other.turnOn;
}

//-----------------------------------------------------------------------------
// DumpCargoAction
//-----------------------------------------------------------------------------

FuseAction* DumpCargoAction::Clone() const
{
	DumpCargoAction* action = new DumpCargoAction;
	action->CopyArchProperties(*this);
	return action;
}

bool DumpCargoAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (!ReadFuseActionValue(ini) && ini.is_value("origin_hardpoint"))
		{
			originHardpoint = CacheString(ini.get_value_string(0));
		}
	}
	return true;
}

void DumpCargoAction::Trigger(unsigned int object, unsigned short sub_obj)
{
	if (!IsTriggered())
	{
		DamageList damage = FuseDamage(object, GetInflictorPlayer(object));
		owner->dump_cargo(originHardpoint, damage);
		owner->apply_damage_list(damage);
	}
	FuseAction::Trigger(object, sub_obj);
}

void DumpCargoAction::CopyArchProperties(const DumpCargoAction& other)
{
	FuseAction::CopyArchProperties(other);
	originHardpoint = other.originHardpoint;
}
