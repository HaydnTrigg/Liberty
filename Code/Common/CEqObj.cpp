#include <stdint.h>

#include <algorithm>
#include <vector>

#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/AnimTypes.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <EngBase/JointInfo.h>

#include "AnimDB.h"
#include "Archetype.h"
#include "CArchGroup.h"
#include "CArchGroupManager.h"
#include "CArchGrpTraverser.h"
#include "CEArmor.h"
#include "CEAttachedFX.h"
#include "CECargo.h"
#include "CECargoPod.h"
#include "CECloakingDevice.h"
#include "CECounterMeasureDropper.h"
#include "CEGun.h"
#include "CEInternalFX.h"
#include "CELightEquip.h"
#include "CEMineDropper.h"
#include "CEPower.h"
#include "CERepairDroid.h"
#include "CEScanner.h"
#include "CEShield.h"
#include "CEShieldGenerator.h"
#include "CEqObj.h"
#include "CEquipTraverser.h"
#include "CollisionGroupDesc.h"
#include "Common.h"
#include "DamageList.h"
#include "EquipDesc.h"
#include "EquipDescList.h"
#include "EquipDescVector.h"
#include "FmtStr.h"
#include "Geometry.h"
#include "IBehaviorManager.h"
#include "Reputation.h"
#include "SubObjectID.h"
#include "Universe.h"

/*
 * CEqObj.cpp
 *
 * The objects with equipment and collision groups (the base of ships and
 * solars): the equipment from its descriptions, the sub-objects, the docking
 * points and their animations, the explosion's sphere, the AI.
 */

CEqObj::CEqObj(Class object_class) : CSimple(object_class), vibe(-1), voiceID(0), cloakPercentage(0.0f), recovers(false),
	base(0), dockTarget(0), notifier(nullptr), explosionSphereValid(false), explosionRadius(0.0f),
	explosionCenter(0.0f, 0.0f, 0.0f), controlExclusion(0), behaviorManager(nullptr), power(0.0f), maxPower(0.0f)
{
	equipManager.Init(this);
	archGroupManager.Init(this);
}

// Out of the collision state first; every controller off and the AI gone,
// then the equipment and the groups.
CEqObj::~CEqObj()
{
	PhySys::SetCollisionState(this, false);

	CEquipTraverser traverser;
	while (CEquip* const equip = equipManager.Traverse(traverser))
	{
		equip->DisableController();
	}
	delete behaviorManager;
	behaviorManager = nullptr;
	equipManager.Clear();
	archGroupManager.Clear();
}

void CEqObj::connect(INotify* notify)
{
	notifier = notify;
}

// Whichever it is.
void CEqObj::disconnect(INotify*)
{
	notifier = nullptr;
}

void CEqObj::notify(INotify::Event event, void* data)
{
	if (notifier != nullptr)
	{
		notifier->notify(event, data);
	}
}

// The reputation, the comm appearance and the voice; the groups, then the
// equipment and the cargo; the shields are linked when there is a shield
// generator; the power is the capacity of the power plants, full.
void CEqObj::init(const CreateParms& parms)
{
	CSimple::init(parms);
	vibe = parms.vibe;
	commCostume = parms.costume;
	voiceID = parms.voiceID;
	load_arch_groups(parms.collisionGroups);
	load_equip_and_cargo(parms.equipment, true);
	if (equipManager.FindFirst(CEquip::SHIELD_GENERATOR_TYPE) != nullptr)
	{
		link_shields();
	}

	maxPower = 0.0f;
	CEquipTraverser traverser(CEquip::POWER_TYPE);
	while (const CEPower* const plant = static_cast<const CEPower*>(equipManager.Traverse(traverser)))
	{
		maxPower += plant->GetCapacity();
	}
	power = maxPower;
}

// A group of the archetype for each description at its health (killed
// without health); the dead ones go.
void CEqObj::load_arch_groups(const std::list<CollisionGroupDesc>& groups)
{
	for (const CollisionGroupDesc& desc : groups)
	{
		const Archetype::CollisionGroup* const arch = eqobjarch()->get_group_by_id(desc.id);
		CArchGroup* const group = new CArchGroup(*arch, this);
		group->SetRelativeHealth(desc.health);
		if (desc.health == 0.0)
		{
			group->Kill(DamageEntry::SOF_DISAPPEAR);
		}
		archGroupManager.AddNewArchGroup(group);
	}
	archGroupManager.DestroyDeadGroups();
}

void CEqObj::clear_arch_groups()
{
	archGroupManager.Clear();
}

// One description per group, appended.
void CEqObj::get_collision_group_description(std::list<CollisionGroupDesc>& groups) const
{
	CArchGrpTraverser traverser;
	while (const CArchGroup* const group = archGroupManager.Traverse(traverser))
	{
		CollisionGroupDesc desc;
		group->GetCollisionGroupDesc(desc);
		groups.push_back(desc);
	}
}

// The hardpoints of the damaged objects are cached strings: the set holds
// their pointers.
bool CEqObj::is_damaged_obj_attached(const CacheString& hardpoint) const
{
	return damagedObjs.find(hardpoint.value) != damagedObjs.end();
}

void CEqObj::attaching_damaged_obj(const CacheString& hardpoint)
{
	damagedObjs.insert(hardpoint.value);
}

void CEqObj::load_equip_and_cargo(const EquipDescVector& equipment, bool clear)
{
	if (clear)
	{
		clear_equip_and_cargo();
	}
	for (const EquipDesc& desc : equipment.equip)
	{
		add_item(desc);
	}
}

void CEqObj::clear_equip_and_cargo()
{
	equipManager.Clear();
}

bool CEqObj::add_item(const EquipDesc& item)
{
	if (item.is_equipped())
	{
		return add_equipped_item(item);
	}
	return add_cargo_item(item);
}

// alloc_equip makes it, at its share of the archetype's hit points; external
// equipment goes on its hardpoint.
bool CEqObj::add_equipped_item(const EquipDesc& item)
{
	Archetype::Equipment* const arch = Archetype::GetEquipment(item.get_arch_id());
	if (arch == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Object(%s) missing equipment archetype(%X)\n",
			__FILE__, __LINE__, get_archetype()->archID.get_string(), item.get_arch_id());
		return false;
	}
	CEquip* const equip = alloc_equip(item.get_id(), arch, item.get_temporary());
	if (equip == nullptr)
	{
		return false;
	}
	equip->SetHitPoints(item.get_status() * arch->hitPoints);
	if (!item.is_internal())
	{
		CExternalEquip* const external = CExternalEquip::cast(equip);
		if (external != nullptr)
		{
			external->Connect(item.get_hardpoint().get_string());
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Object(%s) tried to connect internal type(%s) to hardpoint(%s). Ignorable.",
				__FILE__, __LINE__, get_archetype()->archID.get_string(), arch->archID.get_string(), item.get_hardpoint().get_string());
		}
	}
	equipManager.AddNewEquipment(equip);
	return true;
}

// Cargo: a stack of the archetype.
bool CEqObj::add_cargo_item(const EquipDesc& item)
{
	const Archetype::Equipment* const arch = Archetype::GetEquipment(item.get_arch_id());
	if (arch == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Object(%s) missing equipment archetype(%X)\n",
			__FILE__, __LINE__, get_archetype()->archID.get_string(), item.get_arch_id());
		return false;
	}
	CECargo* const cargo = new CECargo(this, item.get_id(), arch, item.get_temporary());
	cargo->Init(item.get_status(), item.get_count(), item.get_hardpoint());
	equipManager.AddNewEquipment(cargo);
	return true;
}

// The cargo takes the list's counts and health (a stack the list does not
// have is emptied); the cargo of the list that is not aboard yet is added.
bool CEqObj::sync_cargo(const EquipDescList& list)
{
	CEquipTraverser traverser(CEquip::CARGO_TYPE);
	while (CECargo* const cargo = static_cast<CECargo*>(equipManager.Traverse(traverser)))
	{
		const EquipDesc* const desc = list.find_equipment_item(cargo->GetID());
		if (desc != nullptr)
		{
			cargo->SetCount(desc->get_count());
			cargo->SetHitPoints(desc->get_status() * cargo->GetMaxHitPoints());
		}
		else
		{
			cargo->SetCount(0);
		}
	}
	for (const EquipDesc& desc : list.equip)
	{
		if (!desc.is_equipped() && equipManager.FindByID(desc.get_id()) == nullptr)
		{
			add_cargo_item(desc);
		}
	}
	return true;
}

// The equipment class of the archetype's class; null for one that cannot be
// equipped.
CEquip* CEqObj::alloc_equip(unsigned short id, Archetype::Equipment* arch, bool temporary)
{
	switch (arch->get_class_type())
	{
	case Archetype::LIGHT:
		return new CELightEquip(this, id, static_cast<const Archetype::Light*>(arch), temporary);
	case Archetype::ATTACHED_FX_EQUIP:
		return new CEAttachedFX(this, id, static_cast<const Archetype::AttachedFXEquip*>(arch), temporary);
	case Archetype::INTERNAL_FX_EQUIP:
		return new CEInternalFX(this, id, static_cast<const Archetype::InternalFXEquip*>(arch), temporary);
	case Archetype::GUN:
		return new CEGun(this, id, static_cast<const Archetype::Gun*>(arch), temporary);
	case Archetype::MINE_DROPPER:
		return new CEMineDropper(this, id, static_cast<const Archetype::MineDropper*>(arch), temporary);
	case Archetype::COUNTER_MEASURE_DROPPER:
		return new CECounterMeasureDropper(this, id, static_cast<const Archetype::CounterMeasureDropper*>(arch), temporary);
	case Archetype::SHIELD_GENERATOR:
		return new CEShieldGenerator(this, id, static_cast<const Archetype::ShieldGenerator*>(arch), temporary);
	case Archetype::CARGO_POD:
		return new CECargoPod(this, id, static_cast<const Archetype::CargoPod*>(arch), temporary);
	case Archetype::POWER:
		return new CEPower(this, id, static_cast<const Archetype::Power*>(arch), temporary);
	case Archetype::SCANNER:
		return new CEScanner(this, id, static_cast<const Archetype::Scanner*>(arch), temporary);
	case Archetype::REPAIR_DROID:
		return new CERepairDroid(this, id, static_cast<const Archetype::RepairDroid*>(arch), temporary);
	case Archetype::CLOAKING_DEVICE:
		return new CECloakingDevice(this, id, static_cast<const Archetype::CloakingDevice*>(arch), temporary);
	case Archetype::ARMOR:
		return new CEArmor(this, id, static_cast<const Archetype::Armor*>(arch), temporary);
	default:
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: alloc_equip: Archetype[%s] not supported/equippable!",
			__FILE__, __LINE__, arch->archID.get_string());
		return nullptr;
	}
}

// Every piece of equipment that describes itself, appended.
void CEqObj::get_equip_desc_list(EquipDescVector& list) const
{
	EquipDesc desc;
	list.equip.reserve(list.equip.size() + equipManager.Size());
	CEquipTraverser traverser;
	while (const CEquip* const equip = equipManager.Traverse(traverser))
	{
		if (equip->GetEquipDesc(desc))
		{
			list.equip.push_back(desc);
		}
	}
}

// The AI gets the database too.
void CEqObj::connect(IObjDB* database)
{
	CSimple::connect(database);
	if (behaviorManager != nullptr)
	{
		behaviorManager->connect(objectDB);
	}
}

// Only from the database it is in; the scanner forgets what it held.
void CEqObj::disconnect(IObjDB* database)
{
	if (objectDB == nullptr || objectDB != database)
	{
		return;
	}
	if (behaviorManager != nullptr)
	{
		behaviorManager->connect(nullptr);
	}
	CSimple::disconnect(database);

	CEScanner* const scanner = static_cast<CEScanner*>(equipManager.FindFirst(CEquip::SCANNER_TYPE));
	if (scanner != nullptr)
	{
		scanner->scanList.reset();
		scanner->scannedCargo.clear();
	}
}

void CEqObj::enable_controllers()
{
	CEquipTraverser traverser;
	while (CEquip* const equip = equipManager.Traverse(traverser))
	{
		equip->EnableController();
	}
}

void CEqObj::disable_controllers()
{
	CEquipTraverser traverser;
	while (CEquip* const equip = equipManager.Traverse(traverser))
	{
		equip->DisableController();
	}
}

// The shields drop their intruder checkers first.
void CEqObj::unmake_physical()
{
	CEquipTraverser traverser(CEquip::SHIELD_TYPE);
	while (CEShield* const shield = CEShield::cast(equipManager.Traverse(traverser)))
	{
		shield->DestroyIntruderChecker();
	}
	CSimple::unmake_physical();
}

// Then the shields get their intruder checkers back.
void CEqObj::remake_physical(const PhySys::CreateParms& parms, float mass)
{
	CSimple::remake_physical(parms, mass);
	CEquipTraverser traverser(CEquip::SHIELD_TYPE);
	while (CEShield* const shield = CEShield::cast(equipManager.Traverse(traverser)))
	{
		shield->AttachIntruderChecker();
	}
}

// The AI goes with the object it flies.
void CEqObj::disconnect(IObjRW* object)
{
	if (behaviorManager != nullptr && behaviorManager->owner.get() == object)
	{
		delete behaviorManager;
		behaviorManager = nullptr;
	}
}

// The reputation's name.
unsigned int CEqObj::get_name() const
{
	FmtStr name;
	FmtStr info;
	const unsigned short* text = nullptr;
	Reputation::Vibe::GetName(vibe, name, info, text);
	return name.strid;
}

// The active equipment every update; the AI unless the object is a dead
// hull that comes back, the update is a dumb one or the controls are
// excluded (bit 0); then the docking animations.
int CEqObj::update(float delta, unsigned int flags)
{
	CObject::update(delta, flags);

	const bool dead = recovers && get_relative_health() <= 0.0;
	CEquipTraverser traverser(~CEquip::PASSIVE_TYPES);
	while (CEquip* const equip = equipManager.Traverse(traverser))
	{
		equip->Update(delta, flags);
	}
	if (behaviorManager != nullptr && !dead && (flags & CObject::NO_BEHAVIOR) == 0 && (controlExclusion & 1) == 0)
	{
		ToggleIceCap(true);
		behaviorManager->update(delta);
		ToggleIceCap(false);
	}
	update_docking_animations(delta);
	return 0;
}

// Both 0 when the reputations cannot tell.
void CEqObj::attitude_towards_symmetrical(float& attitude, const CEqObj* other, float& other_attitude) const
{
	if (Reputation::Vibe::AttitudeTowardsSymmetrical(vibe, other->vibe, attitude, other_attitude) != 0)
	{
		attitude = 0.0f;
		other_attitude = 0.0f;
	}
}

// 0 when the reputations cannot tell.
float CEqObj::attitude_towards(const CEqObj* other) const
{
	float attitude;
	if (Reputation::Vibe::AttitudeTowards(vibe, other->vibe, attitude) != 0)
	{
		return 0.0f;
	}
	return attitude;
}

// For a jointed part (revolute to spherical joints) the joint's position on
// the part, the direction of the joint's axis in the parent and the
// direction from the part's origin to the joint; for any other part its
// origin, the axis and its opposite.
void ComputeExplosiveImpulses(INSTANCE_INDEX instance, Vector& away, Vector& axis, Vector& point)
{
	const INSTANCE_INDEX parent = DALib::Engine->get_instance_parent(instance);
	const JointInfo* const joint = DALib::Engine->get_joint_info(instance);
	if (joint->type > JT_FIXED && joint->type <= JT_SPHERICAL)
	{
		point = DALib::Engine->get_orientation(instance) * joint->child_point;
		point.add(DALib::Engine->get_position(instance), point);
		axis = DALib::Engine->get_orientation(parent) * joint->parent_point;
		float length = axis.magnitude();
		if (length != 0.0f)
		{
			axis *= 1.0f / length;
		}
		away = subtract(point, DALib::Engine->get_position(instance));
		length = away.magnitude();
		if (length != 0.0f)
		{
			away *= 1.0f / length;
		}
	}
	else
	{
		point = DALib::Engine->get_position(instance);
		axis = DALib::Engine->get_orientation(parent) * joint->child_point;
		const float length = axis.magnitude();
		if (length != 0.0f)
		{
			axis *= 1.0f / length;
		}
		away = -axis;
	}
}

// On a docking point of the archetype: its hardpoint, turned half round its
// j axis. For any other index the object's own frame turned half round its j
// axis, and false.
bool CEqObj::launch_pos(Vector& position, Matrix& orientation, int dock) const
{
	if (dock != -1 && static_cast<unsigned int>(dock) < eqobjarch()->dockInfo.size())
	{
		HardpointPosition(get_index(), eqobjarch()->dockInfo[dock].hardpoint.get_string(), &position, &orientation);
		const Matrix rotation(Quaternion(orientation.get_j(), PI));
		orientation = rotation * orientation;
		return true;
	}
	position = get_position();
	orientation = get_orientation();
	orientation.y_rotate_left(PI);
	return false;
}

// A docking point that opens runs its script forward from the start, one
// that closes backward from the end; the other side is told when it starts.
// A script stopped halfway is started again where it is.
void CEqObj::update_docking_animations(float)
{
	for (DockAnimInfo& info : dockAnimations)
	{
		if (info.index == -1)
		{
			continue;
		}
		const float time = DALib::Anim->get_current_time(info.index);
		const float duration = DALib::Anim->get_duration(info.index);
		if (info.active)
		{
			if (time < duration)
			{
				if (time == 0.0f)
				{
					bool opening = true;
					notify(INotify::DOCK_ANIMATION, &opening);
					DALib::Anim->script_start(info.index, Animation::FORWARD, Animation::BEGIN, 1.0f, 0.0f, 1.0f, 1.0f, 0);
					AnimDB::Add(info.index);
				}
				else if (time <= info.time)
				{
					DALib::Anim->script_start(info.index, Animation::FORWARD, Animation::CUR, 1.0f, 0.0f, 1.0f, 1.0f, 0);
				}
			}
		}
		else if (time > 0.0f)
		{
			if (time >= duration)
			{
				bool opening = false;
				notify(INotify::DOCK_ANIMATION, &opening);
				DALib::Anim->script_start(info.index, Animation::BACKWARDS, Animation::END, 1.0f, 0.0f, 1.0f, 1.0f, 0);
				AnimDB::Add(info.index);
			}
			else if (time >= info.time)
			{
				DALib::Anim->script_start(info.index, Animation::BACKWARDS, Animation::CUR, 1.0f, 0.0f, 1.0f, 1.0f, 0);
			}
		}
		info.time = time;
	}
}

void CEqObj::flush_animations()
{
	for (const DockAnimInfo& info : dockAnimations)
	{
		if (info.index != -1)
		{
			AnimDB::Rem(info.index);
			DALib::Anim->release_script_inst(info.index);
		}
	}
	dockAnimations.clear();
}

// One animation per docking point of the archetype (its script, when it
// names one), each closed at the start.
void CEqObj::init_docking_points(unsigned int target)
{
	dockTarget = target;
	const std::vector<Archetype::DockHardpointInfo>& docks = eqobjarch()->dockInfo;
	dockAnimations.reserve(docks.size());

	DockAnimInfo info;
	for (const Archetype::DockHardpointInfo& dock : docks)
	{
		info.dockPoint = &dock;
		if (*dock.animation.get_string() != '\0')
		{
			info.index = DALib::Anim->create_script_inst(eqobjarch()->get_script_index(), get_index(), dock.animation.get_string());
			if (info.index == -1)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: failed to find animation (%s) in object (%s)\n",
					__FILE__, __LINE__, dock.animation.get_string(), archetype->archID.get_string());
			}
		}
		else
		{
			info.index = -1;
		}
		dockAnimations.push_back(info);
	}
}

// The name of the base it belongs to.
unsigned int CEqObj::get_base_name() const
{
	if ((base & 0x3FFFFFFF) != 0)
	{
		return Universe::get_base(base)->get_name();
	}
	return 0;
}

// A docking point opens or closes: 1 when that changed it, 2 when it already
// was; 0 for no docking point.
ObjActivateResult CEqObj::activate(bool on, unsigned int index)
{
	if (index == static_cast<unsigned int>(-1) || index >= eqobjarch()->dockInfo.size())
	{
		return static_cast<ObjActivateResult>(0);
	}
	DockAnimInfo& info = dockAnimations[index];
	const bool changed = on != info.active;
	info.active = on;
	return static_cast<ObjActivateResult>(changed ? 1 : 2);
}

// Each docking point's state, appended; true when one of them is open.
bool CEqObj::get_activate_state(std::vector<bool>& states)
{
	bool any = false;
	for (const DockAnimInfo& info : dockAnimations)
	{
		states.push_back(info.active);
		if (info.active)
		{
			any = true;
		}
	}
	return any;
}

// The velocity of external equipment or of a group, else the object's (and
// false).
bool CEqObj::get_sub_obj_velocity(unsigned short sub_obj, Vector& velocity) const
{
	velocity = get_velocity();
	Vector own;
	if (SubObjectID::IsEquipID(sub_obj))
	{
		const CExternalEquip* const external = CExternalEquip::cast(equipManager.FindByID(sub_obj));
		if (external != nullptr && external->GetVelocity(own))
		{
			velocity = own;
			return true;
		}
	}
	else if (SubObjectID::IsArchGroupID(sub_obj))
	{
		const CArchGroup* const group = archGroupManager.FindByID(sub_obj);
		if (group != nullptr && group->GetVelocity(own))
		{
			velocity = own;
			return true;
		}
	}
	return false;
}

// The centre of mass of external equipment or of a group; false otherwise.
bool CEqObj::get_sub_obj_center_of_mass(unsigned short sub_obj, Vector& center) const
{
	Vector own;
	if (SubObjectID::IsEquipID(sub_obj))
	{
		const CExternalEquip* const external = CExternalEquip::cast(equipManager.FindByID(sub_obj));
		if (external != nullptr && external->GetCenterOfMass(own))
		{
			center = own;
			return true;
		}
	}
	else if (SubObjectID::IsArchGroupID(sub_obj))
	{
		const CArchGroup* const group = archGroupManager.FindByID(sub_obj);
		if (group != nullptr && group->GetCenterOfMass(own))
		{
			center = own;
			return true;
		}
	}
	return false;
}

namespace
{
	// The equipment that counts towards an object's total health: the
	// attached equipment but the shields.
	const unsigned int HEALTH_EQUIP_TYPES = CEquip::ATTACHED_TYPES & ~CEquip::SHIELD_TYPE;
}

// The object's own hit points, the attached equipment's (shields excepted)
// and the living groups'.
float CEqObj::get_total_hit_pts() const
{
	float total = get_hit_pts();
	CEquipTraverser equip_traverser(HEALTH_EQUIP_TYPES);
	while (const CEquip* const equip = equipManager.Traverse(equip_traverser))
	{
		total += equip->GetHitPoints();
	}
	CArchGrpTraverser group_traverser;
	while (const CArchGroup* const group = archGroupManager.Traverse(group_traverser))
	{
		if (!group->IsDead())
		{
			total += group->GetHitPoints();
		}
	}
	return total;
}

float CEqObj::get_total_max_hit_pts() const
{
	float total = get_max_hit_pts();
	CEquipTraverser equip_traverser(HEALTH_EQUIP_TYPES);
	while (const CEquip* const equip = equipManager.Traverse(equip_traverser))
	{
		total += equip->GetMaxHitPoints();
	}
	CArchGrpTraverser group_traverser;
	while (const CArchGroup* const group = archGroupManager.Traverse(group_traverser))
	{
		if (!group->IsDead())
		{
			total += group->GetMaxHitPoints();
		}
	}
	return total;
}

// Both totals in one pass; 0 without a maximum.
float CEqObj::get_total_relative_health() const
{
	float hit_pts = get_hit_pts();
	float max_hit_pts = get_max_hit_pts();
	CEquipTraverser equip_traverser(HEALTH_EQUIP_TYPES);
	while (const CEquip* const equip = equipManager.Traverse(equip_traverser))
	{
		hit_pts += equip->GetHitPoints();
		max_hit_pts += equip->GetMaxHitPoints();
	}
	CArchGrpTraverser group_traverser;
	while (const CArchGroup* const group = archGroupManager.Traverse(group_traverser))
	{
		if (!group->IsDead())
		{
			hit_pts += group->GetHitPoints();
			max_hit_pts += group->GetMaxHitPoints();
		}
	}
	if (max_hit_pts <= 0.0f)
	{
		return 0.0f;
	}
	return hit_pts / max_hit_pts;
}

// 0 and false for an id that is neither equipment nor a group, or that is
// not there.
bool CEqObj::get_sub_obj_hit_pts(unsigned short sub_obj, float& hit_pts) const
{
	hit_pts = 0.0f;
	if (SubObjectID::IsEquipID(sub_obj))
	{
		if (const CEquip* const equip = equipManager.FindByID(sub_obj))
		{
			hit_pts = equip->GetHitPoints();
			return true;
		}
	}
	else if (SubObjectID::IsArchGroupID(sub_obj))
	{
		if (const CArchGroup* const group = archGroupManager.FindByID(sub_obj))
		{
			hit_pts = group->GetHitPoints();
			return true;
		}
	}
	return false;
}

bool CEqObj::set_sub_obj_hit_pts(unsigned short sub_obj, float hit_pts)
{
	if (SubObjectID::IsEquipID(sub_obj))
	{
		if (CEquip* const equip = equipManager.FindByID(sub_obj))
		{
			equip->SetHitPoints(hit_pts);
			return true;
		}
	}
	else if (SubObjectID::IsArchGroupID(sub_obj))
	{
		if (CArchGroup* const group = archGroupManager.FindByID(sub_obj))
		{
			group->SetHitPoints(hit_pts);
			return true;
		}
	}
	return false;
}

bool CEqObj::get_sub_obj_max_hit_pts(unsigned short sub_obj, float& hit_pts) const
{
	hit_pts = 0.0f;
	if (SubObjectID::IsEquipID(sub_obj))
	{
		if (const CEquip* const equip = equipManager.FindByID(sub_obj))
		{
			hit_pts = equip->GetMaxHitPoints();
			return true;
		}
	}
	else if (SubObjectID::IsArchGroupID(sub_obj))
	{
		if (const CArchGroup* const group = archGroupManager.FindByID(sub_obj))
		{
			hit_pts = group->GetMaxHitPoints();
			return true;
		}
	}
	return false;
}

// As get_sub_obj_hit_pts; the root is the object itself.
bool CEqObj::get_sub_obj_relative_health(unsigned short sub_obj, float& health) const
{
	health = 0.0f;
	if (SubObjectID::IsEquipID(sub_obj))
	{
		if (const CEquip* const equip = equipManager.FindByID(sub_obj))
		{
			health = equip->GetRelativeHealth();
			return true;
		}
	}
	else if (SubObjectID::IsArchGroupID(sub_obj))
	{
		if (const CArchGroup* const group = archGroupManager.FindByID(sub_obj))
		{
			health = group->GetRelativeHealth();
			return true;
		}
	}
	else if (sub_obj == SUBOBJ_ID_ROOT)
	{
		health = get_relative_health();
		return true;
	}
	return false;
}

// The root for the object's own instance and for one that is neither
// equipment nor a group.
unsigned short CEqObj::inst_to_subobj_id(INSTANCE_INDEX instance) const
{
	if (instance == get_index())
	{
		return SUBOBJ_ID_ROOT;
	}
	unsigned short id = equipManager.InstToSubObjID(instance);
	if (id == SUBOBJ_ID_NONE)
	{
		id = archGroupManager.InstToSubObjID(instance);
		if (id == SUBOBJ_ID_NONE)
		{
			id = SUBOBJ_ID_ROOT;
		}
	}
	return id;
}

// -1 for a missing sub-object and for equipment that is not attached.
INSTANCE_INDEX CEqObj::sub_obj_id_to_inst(unsigned short sub_obj) const
{
	if (SubObjectID::IsEquipID(sub_obj))
	{
		const CEquip* const equip = equipManager.FindByID(sub_obj);
		if (equip == nullptr)
		{
			return -1;
		}
		const CAttachedEquip* const attached = CAttachedEquip::cast(equip);
		if (attached == nullptr)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
				"Tried to get inst for non-attached equipment.");
			return -1;
		}
		return attached->GetRootIndex();
	}
	if (SubObjectID::IsArchGroupID(sub_obj))
	{
		const CArchGroup* const group = archGroupManager.FindByID(sub_obj);
		return group != nullptr ? group->GetRootIndex() : -1;
	}
	if (sub_obj == SUBOBJ_ID_ROOT)
	{
		return get_index();
	}
	return -1;
}

// The equipment, then the groups.
void CEqObj::destroy_sub_objs(const DamageList& damage, bool explode)
{
	destroy_equipment(damage, explode);
	archGroupManager.DestroyGroups(damage, explode);
}

int CEqObj::enumerate_sub_objs() const
{
	return archGroupManager.Size() + equipManager.Size();
}

// Each destroyed piece of equipment of the list goes with its fate (debris
// disappears unless debris is wanted; decay is announced first). A destroyed
// group is told to every piece of equipment.
void CEqObj::destroy_equipment(const DamageList& damage, bool explode)
{
	for (const DamageEntry& entry : damage.damageEntries)
	{
		if (entry.fate == DamageEntry::SOF_ALIVE)
		{
			continue;
		}
		if (SubObjectID::IsEquipID(entry.subObj))
		{
			CEquip* const equip = equipManager.FindByID(entry.subObj);
			if (equip == nullptr)
			{
				continue;
			}
			if (damage.get_cause() == DC_DECAY)
			{
				void* const id = reinterpret_cast<void*>(static_cast<uintptr_t>(entry.subObj));
				notify(equip->GetType() == CEquip::CARGO_TYPE ? INotify::CARGO_DECAYED : INotify::EQUIP_DECAYED, id);
			}
			CAttachedEquip* const attached = CAttachedEquip::cast(equip);
			if (attached != nullptr)
			{
				if (entry.fate == DamageEntry::SOF_DEBRIS && !explode)
				{
					attached->SetFate(DamageEntry::SOF_DISAPPEAR);
				}
				else
				{
					attached->SetFate(entry.fate);
				}
			}
			equip->Destroy();
		}
		else if (SubObjectID::IsArchGroupID(entry.subObj))
		{
			CEquipTraverser traverser;
			while (CEquip* const equip = equipManager.Traverse(traverser))
			{
				equip->NotifyArchGroupDestroyed(entry.subObj);
			}
		}
	}
}

// One shield per shield link of the archetype, made when one of its
// hardpoints holds a shield generator that feeds none; every such generator
// feeds it. A missing shield archetype is reported and ends the linking.
void CEqObj::link_shields()
{
	for (const Archetype::ShieldLink& link : eqobjarch()->shieldLinks)
	{
		CEShield* shield = nullptr;
		for (const CacheString& hardpoint : link.linkedHardpoints)
		{
			CEShieldGenerator* const generator = CEShieldGenerator::cast(equipManager.FindByHardpoint(hardpoint));
			if (generator == nullptr || generator->IsLinked())
			{
				continue;
			}
			if (shield == nullptr)
			{
				const Archetype::Shield* const shield_arch =
					static_cast<const Archetype::Shield*>(Archetype::GetEquipmentByName(link.shieldArch));
				if (shield_arch == nullptr)
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Failed to create shield(%s) on hardpoint(%s). (Ignorable)",
						__FILE__, __LINE__, link.shieldArch.get_string(), link.hardpoint.get_string());
					return;
				}
				shield = new CEShield(this, link.shieldID, shield_arch, false);
				shield->Connect(link.hardpoint.get_string());
				equipManager.AddNewEquipment(shield);
			}
			generator->LinkShield(shield);
		}
	}
}

// Computed once; the centre in the world.
bool CEqObj::get_explosion_dmg_bounding_sphere(float& radius, Vector& center) const
{
	if (!explosionSphereValid)
	{
		explosionSphereValid = true;
		compute_explosion_dmg_bounding_sphere(explosionRadius, explosionCenter);
	}
	radius = explosionRadius;
	center = get_transform() * explosionCenter;
	return true;
}

// The box round the root's sphere and the spheres of the parts that belong to
// the root: its centre, and half its longest side grown to take the root's
// and each part's sphere. The centre in the object's frame.
void CEqObj::compute_explosion_dmg_bounding_sphere(float& radius, Vector& center) const
{
	const INSTANCE_INDEX root = get_index();
	float root_radius;
	Vector root_center;
	DALib::Engine->get_instance_bounding_sphere(root, EN_DONT_RECURSE, &root_radius, &root_center);
	root_center = get_transform() * root_center;

	float min_x = root_center.x - root_radius;
	float max_x = root_center.x + root_radius;
	float min_y = root_center.y - root_radius;
	float max_y = root_center.y + root_radius;
	float min_z = root_center.z - root_radius;
	float max_z = root_center.z + root_radius;
	std::vector<Geometry::Sphere> spheres;

	for (INSTANCE_INDEX instance = DALib::Engine->get_instance_child_next(root, 0, -1); instance != -1;
		instance = DALib::Engine->get_instance_child_next(root, 0, instance))
	{
		if (inst_to_subobj_id(instance) != SUBOBJ_ID_ROOT)
		{
			continue;
		}
		float part_radius;
		Vector part_center;
		DALib::Engine->get_instance_bounding_sphere(instance, EN_DONT_RECURSE, &part_radius, &part_center);
		const Geometry::Sphere sphere(DALib::Engine->get_transform(instance) * part_center, part_radius);
		spheres.push_back(sphere);
		min_x = (std::min)(min_x, sphere.center.x - sphere.radius);
		max_x = (std::max)(max_x, sphere.center.x + sphere.radius);
		min_y = (std::min)(min_y, sphere.center.y - sphere.radius);
		max_y = (std::max)(max_y, sphere.center.y + sphere.radius);
		min_z = (std::min)(min_z, sphere.center.z - sphere.radius);
		max_z = (std::max)(max_z, sphere.center.z + sphere.radius);
	}
	center = Vector(max_x + min_x, max_y + min_y, max_z + min_z) * 0.5f;
	radius = (std::max)((std::max)(max_x - min_x, max_y - min_y), max_z - min_z) * 0.5f;

	float reach = (center - root_center).magnitude() + root_radius;
	if (reach > radius)
	{
		radius = reach;
	}
	for (const Geometry::Sphere& sphere : spheres)
	{
		reach = (sphere.center - center).magnitude() + sphere.radius;
		if (reach > radius)
		{
			radius = reach;
		}
	}
	center = get_transform().inverse_rotate_translate(center);
}

IBehaviorManager* CEqObj::get_behavior_interface()
{
	return behaviorManager;
}

// Made once, for the object given; it gets the object's database and the
// state graph each time.
IBehaviorManager* CEqObj::create_behavior_interface(IObjRW* object, int state_graph)
{
	if (behaviorManager == nullptr)
	{
		behaviorManager = new IBehaviorManager(object);
	}
	behaviorManager->connect(objectDB);
	behaviorManager->set_state_graph(state_graph, false);
	return behaviorManager;
}

void CEqObj::set_control_exclusion(unsigned int flags)
{
	controlExclusion = flags;
}

bool CEqObj::is_control_excluded(unsigned int flags) const
{
	return (controlExclusion & flags) != 0;
}

// The switch of the IceCAP profiler of the debug build; nothing here.
void ToggleIceCap(bool)
{
}
