#include <stdlib.h>

#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>
#include <EngBase/JointInfo.h>

#include "Archetype.h"
#include "CAttachedEquip.h"
#include "CECloakingDevice.h"
#include "CEqObj.h"
#include "CEquipmentObj.h"
#include "CNonPhysAttachment.h"
#include "CPhysAttachment.h"
#include "Common.h"
#include "PhyArch.h"
#include "PhySys.h"
#include "PhySysInternal.h"

/*
 * CAttachedEquip.cpp
 *
 * Equipment with a model of its own on a hardpoint of its owner
 * (CAttachedEquip), the two ways the model hangs on the owner (a part of the
 * owner's engine instance, CNonPhysAttachment, or a physical object of its
 * own, CPhysAttachment), and the cloaking device.
 *
 * An engine instance's user data is the CObject it belongs to.
 */

namespace
{
	// The child instance is jointed to the parent instance at the two
	// hardpoints. Two revolute hardpoints make a revolute joint whose limits
	// are those of the narrower range (a range of a full turn or more counts
	// as -pi .. pi); any other pair is connected by the hardpoint component.
	// The child's joint; null when a hardpoint is missing.
	const JointInfo* ConnectHardpoints(INSTANCE_INDEX parent, const char* parent_hardpoint, INSTANCE_INDEX child, const char* child_hardpoint)
	{
		const JointInfo* joint = nullptr;
		const ARCHETYPE_INDEX parent_arch = DALib::Engine->get_instance_archetype(parent);
		HardpointInfo parent_info;
		if (parent_arch != INVALID_ARCHETYPE_INDEX &&
			DALib::Hardpoint->retrieve_hardpoint_info(parent_arch, PartName(parent_hardpoint), parent_info))
		{
			const ARCHETYPE_INDEX child_arch = DALib::Engine->get_instance_archetype(child);
			HardpointInfo child_info;
			if (child_arch != INVALID_ARCHETYPE_INDEX &&
				DALib::Hardpoint->retrieve_hardpoint_info(child_arch, PartName(child_hardpoint), child_info))
			{
				if (child_info.type == JT_REVOLUTE && parent_info.type == JT_REVOLUTE)
				{
					JointInfo info(JT_REVOLUTE);
					info.parent_point = parent_info.point;
					info.child_point = child_info.point;
					info.rel_orientation = parent_info.orientation * child_info.orientation;
					info.axis = info.rel_orientation * child_info.axis;

					float parent_range = parent_info.max0 - parent_info.min0;
					if (parent_range >= 2 * PI)
					{
						parent_info.min0 = -PI;
						parent_info.max0 = PI;
					}
					else
					{
						while (parent_range < 0.0)
						{
							parent_range += 2.0 * PI;
						}
					}

					float child_range = child_info.max0 - child_info.min0;
					if (child_range >= 2 * PI)
					{
						child_info.min0 = -PI;
						child_info.max0 = PI;
					}
					else
					{
						while (child_range < 0.0)
						{
							child_range += 2.0 * PI;
						}
					}

					if (parent_range < child_range)
					{
						info.min0 = parent_info.min0;
						info.max0 = parent_info.max0;
					}
					else
					{
						info.min0 = child_info.min0;
						info.max0 = child_info.max0;
					}
					DALib::Engine->create_joint(parent, child, &info);
				}
				else
				{
					DALib::Hardpoint->connect(parent, PartName(parent_hardpoint), child, PartName(child_hardpoint));
				}
				joint = DALib::Engine->get_joint_info(child);
			}
			DALib::Engine->release_archetype(child_arch);
		}
		DALib::Engine->release_archetype(parent_arch);
		return joint;
	}

	void report_connect_failure(const CAttachedEquip* equipment)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: CAttachedEquip: Failed to connect %s on %s to %s (Ignorable)",
			__FILE__, __LINE__, equipment->AttachedEquipArch()->hpChild.value, equipment->EquipArch()->archName.get_string(),
			equipment->GetParentHPName().value);
	}

	void report_physics_failure(const CAttachedEquip* equipment)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: CAttachedEquip: Failed to create physics for [%s]: %s (Ignorable)",
			__FILE__, __LINE__, equipment->EquipArch()->archID.get_string(), equipment->EquipArch()->archName.get_string());
	}
}

// Destroyed if shot off (fate SOF_DESTROYED); the archetype is loaded and the
// hit points start at its maximum.
CAttachedEquip::CAttachedEquip(unsigned int type, CEqObj* owner, unsigned short id, const Archetype::Equipment* archetype,
	bool temporary) : CExternalEquip(type, owner, id, archetype, temporary), attachment(nullptr), debris_object(nullptr),
	hit_points(0.0f), fate(DamageEntry::SOF_DESTROYED), sphere_cached(false), sphere_radius(0.0f),
	sphere_centre(0.0f, 0.0f, 0.0f)
{
	const_cast<Archetype::Equipment*>(this->archetype)->load();
	hit_points = GetMaxHitPoints();
}

CAttachedEquip::~CAttachedEquip()
{
	if (debris_object != nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
			"Deleting equipment with un-retrieved debris object!");
		debris_object->Release();
		debris_object = nullptr;
	}
	delete attachment;
	const_cast<Archetype::Equipment*>(archetype)->Release();
}

CAttachedEquip* CAttachedEquip::cast(CEquip* equip)
{
	if (equip != nullptr && (equip->GetType() & ATTACHED_TYPES) != 0)
	{
		return static_cast<CAttachedEquip*>(equip);
	}
	return nullptr;
}

const CAttachedEquip* CAttachedEquip::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

const Archetype::AttachedEquipment* CAttachedEquip::AttachedEquipArch() const
{
	return static_cast<const Archetype::AttachedEquipment*>(archetype);
}

int CAttachedEquip::GetToughness() const
{
	return AttachedEquipArch()->toughness;
}

// Destroyed equipment stays while its debris object is not retrieved.
bool CAttachedEquip::Update(float delta, unsigned int flags)
{
	if (IsDestroyed() && debris_object != nullptr)
	{
		return true;
	}
	return CExternalEquip::Update(delta, flags);
}

float CAttachedEquip::GetHitPoints() const
{
	return hit_points;
}

void CAttachedEquip::SetHitPoints(float hit_pts)
{
	hit_points = hit_pts;
	CEquip::SetHitPoints(hit_pts);
}

void CAttachedEquip::SetFate(DamageEntry::SubObjFate sub_obj_fate)
{
	fate = sub_obj_fate;
}

bool CAttachedEquip::IsConnected() const
{
	if (CExternalEquip::IsConnected() && attachment != nullptr)
	{
		return attachment->GetRootIndex() != -1;
	}
	return false;
}

// A hardpoint the owner's physical part lists (the hardpoints without a
// physical body of their own) gets a model without physics, any other one a
// physical object of its own.
bool CAttachedEquip::Connect(const char* hardpoint)
{
	bool result = CExternalEquip::Connect(hardpoint);
	if (result)
	{
		const unsigned int crc = DACOM_CRC::GetCRC32(hardpoint);
		const CObject* const parent = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(parent_connector));
		const PhyArch::Part* const part = parent->surfaceExtents;
		if (part != nullptr && part->hardpoints.contains(crc))
		{
			attachment = new CNonPhysAttachment;
		}
		else
		{
			attachment = new CPhysAttachment;
		}
		result = attachment->Connect(this);
	}
	return result;
}

// Debris (SOF_DEBRIS) is split off as an object of its own and pushed away
// from the owner by the explosion's impulses; equipment that goes another way
// is taken off. The owner hears of both.
void CAttachedEquip::Disconnect()
{
	if (IsConnected())
	{
		if (fate == DamageEntry::SOF_DEBRIS)
		{
			Vector parent_impulse;
			Vector child_impulse;
			Vector point;
			ComputeExplosiveImpulses(GetRootIndex(), parent_impulse, child_impulse, point);
			parent_impulse *= AttachedEquipArch()->parentImpulse;
			child_impulse *= AttachedEquipArch()->childImpulse;
			debris_object = attachment->Disconnect(this, true);
			if (debris_object != nullptr)
			{
				debris_object->add_impulse(child_impulse, point);
				owner->notify(INotify::EQUIP_DEBRIS, this);
			}
			owner->add_impulse(parent_impulse, point);
		}
		else if (fate != DamageEntry::SOF_DESTROYED)
		{
			owner->notify(INotify::EQUIP_DETACHED, this);
			attachment->Disconnect(this, false);
			if (fate != DamageEntry::SOF_DISAPPEAR && fate != DamageEntry::SOF_LOOT)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
					"Disconnecting equipment with FATE_UNKNOWN, using FATE_DISAPPEAR");
			}
		}
		delete attachment;
		attachment = nullptr;
	}
	CExternalEquip::Disconnect();
}

// The velocity of the object the model is part of; false when not
// connected.
bool CAttachedEquip::GetVelocity(Vector& velocity) const
{
	velocity = Vector(0.0f, 0.0f, 0.0f);
	if (IsConnected())
	{
		const CObject* const object = attachment->GetPhysicsOwner();
		if (object != nullptr)
		{
			velocity = object->get_velocity();
			return true;
		}
	}
	return false;
}

// The centre of the bounding sphere in the world.
bool CAttachedEquip::GetCenterOfMass(Vector& center) const
{
	center = Vector(0.0f, 0.0f, 0.0f);
	if (!IsConnected())
	{
		return false;
	}
	if (!sphere_cached)
	{
		sphere_cached = true;
		ComputeBoundingSphere(sphere_radius, sphere_centre);
	}
	center = DALib::Engine->get_transform(attachment->GetRootIndex()) * sphere_centre;
	return true;
}

// The bounding sphere is computed the first time it is asked for.
bool CAttachedEquip::GetRadius(float& radius) const
{
	if (!IsConnected())
	{
		return false;
	}
	if (!sphere_cached)
	{
		sphere_cached = true;
		ComputeBoundingSphere(sphere_radius, sphere_centre);
	}
	radius = sphere_radius;
	return true;
}

// The instance is the model's root or one of its descendants.
bool CAttachedEquip::IsInstOnEquip(INSTANCE_INDEX instance) const
{
	if (instance == -1)
	{
		return false;
	}
	return instance == GetRootIndex() || IsDescendant(GetRootIndex(), instance);
}

INSTANCE_INDEX CAttachedEquip::GetRootIndex() const
{
	if (IsConnected())
	{
		return attachment->GetRootIndex();
	}
	return -1;
}

CObject* CAttachedEquip::GetPhysicsOwner() const
{
	if (IsConnected())
	{
		return attachment->GetPhysicsOwner();
	}
	return nullptr;
}

// The caller takes the debris object over.
CObject* CAttachedEquip::RetrieveDebrisObject()
{
	CObject* const object = debris_object;
	debris_object = nullptr;
	return object;
}

// The engine's bounding sphere of the root instance (in the instance's
// frame).
void CAttachedEquip::ComputeBoundingSphere(float& radius, Vector& center) const
{
	DALib::Engine->get_instance_bounding_sphere(GetRootIndex(), 0, &radius, &center);
}

CNonPhysAttachment::CNonPhysAttachment() : instance(-1), part(0), listed(false)
{
}

INSTANCE_INDEX CNonPhysAttachment::GetRootIndex() const
{
	return instance;
}

// The object the instance is part of.
CObject* CNonPhysAttachment::GetPhysicsOwner() const
{
	if (instance != -1)
	{
		return reinterpret_cast<CObject*>(DALib::Engine->get_user_data(instance));
	}
	return nullptr;
}

// The model takes part in the owner's collisions while it is in the owner's
// part list (its shield flag is kept while it is off the list).
void CNonPhysAttachment::EnableCollisions(bool on)
{
	if (on == listed || instance == -1)
	{
		return;
	}
	CObject* const owner = GetPhysicsOwner();
	if (on)
	{
		owner->parts.push_back(CObject::PartInstance{ part, instance, shield });
		listed = true;
	}
	else
	{
		for (std::vector<CObject::PartInstance>::iterator it = owner->parts.begin(); it != owner->parts.end(); ++it)
		{
			if (instance == it->inst)
			{
				shield = it->shield;
				owner->parts.erase(it);
				break;
			}
		}
		listed = false;
	}
}

// An instance of the equipment's archetype is connected to the owner's
// hardpoint and becomes a part of the owner's object (the user data of the
// instance and its children, the part list).
bool CNonPhysAttachment::Connect(CAttachedEquip* equipment)
{
	instance = equipment->EquipArch()->create_instance(nullptr);
	DALib::Engine->update_instance(instance, 0, 0.0f);
	if (instance == -1)
	{
		return false;
	}
	if (!ConnectHardpoints(equipment->GetParentConnector(false), equipment->GetParentHPName().get_string(), instance,
		equipment->AttachedEquipArch()->hpChild.get_string()))
	{
		report_connect_failure(equipment);
		return false;
	}

	part = DACOM_CRC::GetCRC32(equipment->GetParentHPName().get_string());
	CObject* const owner = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(equipment->GetParentConnector(false)));
	DALib::Engine->set_user_data(instance, reinterpret_cast<intptr_t>(owner));
	owner->parts.push_back(CObject::PartInstance{ part, instance, false });
	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, 0, -1); child != -1;
		child = DALib::Engine->get_instance_child_next(instance, 0, child))
	{
		DALib::Engine->set_user_data(child, reinterpret_cast<intptr_t>(owner));
	}
	listed = true;
	return true;
}

// As debris the instance leaves the owner's part list and becomes an
// equipment object of its own with the owner's velocity (null if its physics
// fail); otherwise the instance is destroyed.
CObject* CNonPhysAttachment::Disconnect(CAttachedEquip* equipment, bool explode)
{
	CObject* object = nullptr;
	CObject* const owner = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(instance));
	if (owner == nullptr)
	{
		// Not part of an object (its hardpoints failed to connect): nothing to
		// take it from, the instance just goes.
		DALib::Engine->destroy_instance(instance);
	}
	else if (explode)
	{
		for (std::vector<CObject::PartInstance>::iterator it = owner->parts.begin(); it != owner->parts.end(); ++it)
		{
			if (part == it->part)
			{
				owner->parts.erase(it);
				break;
			}
		}
		DALib::Engine->destroy_joint(DALib::Engine->get_instance_parent(instance), instance);
		object = CObject::Alloc(CObject::CEQUIPMENT_OBJECT);
		object->open(const_cast<Archetype::Equipment*>(equipment->EquipArch()));
		DALib::Engine->set_instance_handler(instance, object);

		PhySys::CreateParms parms;
		_itoa(equipment->GetOwner()->id, parms.collisionGroup, 24);
		parms.unmoveable = false;
		parms.animTechnique = 2;
		parms.system = owner->system;
		parms.mass = equipment->EquipArch()->mass;
		if (equipment->EquipArch()->hasRotationInertia)
		{
			parms.hasInertia = true;
			parms.momentOfInertia = equipment->EquipArch()->rotationInertia;
		}
		parms.linearDamping = 0.0f;
		parms.angularDamping = Vector(0.0f, 0.0f, 0.0f);
		parms.collisionState = true;
		PhySys::BuildIVP_Real(object, parms);
		if (object->physical != nullptr)
		{
			PhySys::AddToVelocity(object, PhySys::GetVelocity(owner));
		}
		else
		{
			report_physics_failure(equipment);
			object->Release();
			object = nullptr;
		}
	}
	else
	{
		PhySys::DestroyPart(GetRootIndex());
	}
	instance = -1;
	part = 0;
	listed = false;
	return object;
}

CPhysAttachment::CPhysAttachment() : object(nullptr)
{
}

CPhysAttachment::~CPhysAttachment()
{
	if (object != nullptr)
	{
		object->Release();
	}
}

INSTANCE_INDEX CPhysAttachment::GetRootIndex() const
{
	if (object != nullptr)
	{
		return object->get_index();
	}
	return -1;
}

CObject* CPhysAttachment::GetPhysicsOwner() const
{
	return object;
}

void CPhysAttachment::EnableCollisions(bool on)
{
	if (object != nullptr && PhySys::GetCollisionState(object) != on)
	{
		PhySys::SetCollisionState(object, on);
	}
}

// The equipment gets a physical object of its own (an equipment object; its
// collision group is the owner's id in base 24), connected to the owner's
// hardpoint and attached to the owner.
bool CPhysAttachment::Connect(CAttachedEquip* equipment)
{
	CEqObj* const owner = equipment->GetOwner();
	object = CObject::Alloc(CObject::CEQUIPMENT_OBJECT);
	object->open(const_cast<Archetype::Equipment*>(equipment->EquipArch()));
	equipment->EquipArch()->create_instance(object);
	DALib::Engine->update_instance(object->get_index(), 0, 0.0f);

	bool connected = false;
	if (ConnectHardpoints(equipment->GetParentConnector(false), equipment->GetParentHPName().get_string(), object->get_index(),
		equipment->AttachedEquipArch()->hpChild.get_string()))
	{
		PhySys::CreateParms parms;
		_itoa(owner->id, parms.collisionGroup, 24);
		parms.unmoveable = false;
		parms.animTechnique = 2;
		parms.system = owner->system;
		parms.collisionState = false;
		PhySys::BuildIVP_Real(object, parms);
		if (object->physical != nullptr)
		{
			PhySys::Attach(owner, object);
			object->enable_collisions_r(true);
			connected = true;
		}
		else
		{
			report_physics_failure(equipment);
		}
	}
	else
	{
		report_connect_failure(equipment);
	}

	if (connected)
	{
		object->AddRef();
	}
	else
	{
		object->Release();
		object = nullptr;
	}
	return connected;
}

// As debris the physical object is split off the owner (with the archetype's
// mass and rotation inertia); otherwise the instance is destroyed.
CObject* CPhysAttachment::Disconnect(CAttachedEquip* equipment, bool explode)
{
	CObject* debris = nullptr;
	if (explode)
	{
		PhySys::DetachParms parms;
		parms.mass = equipment->EquipArch()->mass;
		if (equipment->EquipArch()->hasRotationInertia)
		{
			parms.hasInertia = true;
			parms.inertia = equipment->EquipArch()->rotationInertia;
		}
		debris = PhySys::DetachPart(GetRootIndex(), parms);
	}
	else
	{
		PhySys::DestroyPart(GetRootIndex());
	}
	object->Release();
	object = nullptr;
	return debris;
}

CEquipmentObj::CEquipmentObj(CObject::Class object_class) : CObject(object_class)
{
}

// The device starts active, its timer at the archetype's cloak-out time.
CECloakingDevice::CECloakingDevice(CEqObj* owner, unsigned short id, const Archetype::CloakingDevice* archetype,
	bool temporary) : CAttachedEquip(CLOAKING_DEVICE_TYPE, owner, id, archetype, temporary), cloaking(false), cloaked(false)
{
	Activate(true);
	timer = CloakArch()->cloakoutTime;
}

CECloakingDevice::~CECloakingDevice()
{
	Destroy();
}

const Archetype::CloakingDevice* CECloakingDevice::CloakArch() const
{
	return static_cast<const Archetype::CloakingDevice*>(archetype);
}

CECloakingDevice* CECloakingDevice::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == CLOAKING_DEVICE_TYPE)
	{
		return static_cast<CECloakingDevice*>(equip);
	}
	return nullptr;
}

const CECloakingDevice* CECloakingDevice::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

// How far the device has cloaked (1: cloaked). While cloaking the timer runs
// over the archetype's cloak-out time, while uncloaking over the cloak-in
// time.
float CECloakingDevice::cloak_percent() const
{
	if (cloaking == cloaked)
	{
		return cloaked ? 1.0f : 0.0f;
	}
	if (cloaking)
	{
		const float time = CloakArch()->cloakoutTime;
		float percent = 1.0f;
		if (time > 0.001)
		{
			percent = timer / time;
		}
		return percent;
	}
	const float time = CloakArch()->cloakinTime;
	float percent = 0.0f;
	if (time > 0.001)
	{
		percent = timer / time;
	}
	return 1.0 - percent;
}

// The timer runs while the device changes state; the owner shows the cloak
// percentage.
bool CECloakingDevice::Update(float delta, unsigned int flags)
{
	if (!IsDestroyed() && cloaking != cloaked)
	{
		const float duration = cloaking ? CloakArch()->cloakoutTime : CloakArch()->cloakinTime;
		timer += delta;
		if (timer > duration)
		{
			cloaked = cloaking;
			timer = 0.0f;
		}
		if (owner != nullptr)
		{
			owner->cloakPercentage = cloak_percent();
		}
	}
	return CAttachedEquip::Update(delta, flags);
}

// A change of mind halfway turns the timer round, so that the percentage goes
// back from where it is.
bool CECloakingDevice::Activate(bool on)
{
	if (IsActive() == on)
	{
		return on;
	}
	const bool result = CEquip::Activate(on);
	if (cloaking != active)
	{
		if (cloaking == cloaked)
		{
			cloaking = active;
			timer = 0.0f;
		}
		else
		{
			const float percent = cloak_percent();
			if (cloaking)
			{
				timer = (1.0 - percent) * CloakArch()->cloakinTime;
			}
			else
			{
				timer = percent * CloakArch()->cloakoutTime;
			}
			cloaking = active;
		}
	}
	return result;
}
