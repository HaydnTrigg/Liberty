#include <float.h>
#include <math.h>
#include <stdlib.h>

#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/JointInfo.h>

#include "AnimDB.h"
#include "Archetype.h"
#include "CEGun.h"
#include "CEqObj.h"
#include "CShip.h"
#include "Common.h"
#include "ProjLaunchInfo.h"

/*
 * CEGun.cpp
 *
 * A gun: a launcher on a turret of up to two revolute joints (yaw and pitch,
 * turned by AnimDB through JointChannel) that follows a target object
 * (leading it) or a target point, and locks on while it can see the target.
 */

namespace
{
	// A full turn.
	const float TWO_PI = 2.0f * PI;

	// How far (radians) a turret may point off its target and still see it.
	const float AIM_TOLERANCE = 3.0f * MUL_DEG_TO_RAD;

	// Brings both limits into one turn around 0.
	void wrap_limits(float& low, float& high)
	{
		while (low > 0.0)
		{
			low -= TWO_PI;
		}
		while (high < 0.0)
		{
			high += TWO_PI;
		}
	}
}

// How long a target point set by SetTargetPoint is aimed at instead of the
// target object.
const float CEGun::TARGET_POINT_VALID_TIME = 2.0f;

CEGun::CEGun(CEqObj* owner, unsigned short id, const Archetype::Gun* archetype, bool temporary) :
	CELauncher(GUN_TYPE, owner, id, archetype, temporary), targetSubObj(SUBOBJ_ID_NONE), targetPoint(0.0f, 0.0f, 0.0f),
	targetPointAge(FLT_MAX)
{
	turretFrame.set_identity();
	timeOnTarget = 0.0f;
}

CEGun::~CEGun()
{
	Destroy();
}

const Archetype::Gun* CEGun::GunArch() const
{
	return static_cast<const Archetype::Gun*>(archetype);
}

const Archetype::Munition* CEGun::MunitionArch() const
{
	return static_cast<const Archetype::Munition*>(projectileArch);
}

CEGun* CEGun::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == GUN_TYPE)
	{
		return static_cast<CEGun*>(equip);
	}
	return nullptr;
}

const CEGun* CEGun::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

// A gun switched on or off changes the ship's gun statistics.
bool CEGun::Activate(bool on)
{
	const bool was_active = IsActive();
	const bool result = CELauncher::Activate(on);
	if (was_active != result)
	{
		CShip* const ship = CShip::cast(owner);
		if (ship != nullptr)
		{
			ship->set_gun_stats_dirty();
		}
	}
	return result;
}

// The turret turns towards the target point while it is valid, else towards
// the target object (led); the time on target counts while a locking
// munition's gun can see the target.
bool CEGun::Update(float delta, unsigned int flags)
{
	if (!CELauncher::Update(delta, flags))
	{
		return false;
	}

	if (IsMovable())
	{
		float yaw;
		float pitch;
		targetPointAge += delta;
		if (targetPointAge < TARGET_POINT_VALID_TIME)
		{
			DecomposeJointMotion(targetPoint, yaw, pitch);
		}
		else if (target.get() != nullptr)
		{
			Vector lead;
			ComputeTgtLeadPosition(lead);
			DecomposeJointMotion(lead - GetTurretOrigin(), yaw, pitch);
		}
		else
		{
			yaw = 0.0f;
			pitch = 0.0f;
		}
		joint1.SetTargetAngle(-yaw);
		joint2.SetTargetAngle(pitch);
	}

	if (target.get() != nullptr && MunitionArch()->timeToLock > 0.0f)
	{
		if (CanSeeTargetObject(AIM_TOLERANCE))
		{
			timeOnTarget += delta;
		}
		else
		{
			timeOnTarget = 0.0f;
		}
	}
	return true;
}

bool CEGun::Connect(const char* hardpoint)
{
	if (CELauncher::Connect(hardpoint))
	{
		LocateJoints();
		return true;
	}
	return false;
}

void CEGun::Disconnect()
{
	LoseJoints();
	CELauncher::Disconnect();
}

FireResult CEGun::Fire(const Vector& target)
{
	return CELauncher::Fire(target);
}

// A gun fires only at what lies inside its muzzle cone, and not in cruise.
FireResult CEGun::CanFire(const Vector& target) const
{
	const FireResult result = CELauncher::CanFire(target);
	if (result != FIRE_SUCCESS)
	{
		return result;
	}
	if (!CanSeeTargetPoint(target, MUZZLE_CONE_ANGLE * MUL_DEG_TO_RAD))
	{
		return FIRE_GUN_ANGLE;
	}
	const CShip* const ship = CShip::cast(owner);
	if (ship != nullptr && ship->is_cruise_active())
	{
		return FIRE_CRUISE_ACTIVE;
	}
	return FIRE_SUCCESS;
}

// A shot ends the lock.
void CEGun::ConsumeFireResources()
{
	CELauncher::ConsumeFireResources();
	timeOnTarget = 0.0f;
}

// An unguided shot looks along its velocity with the owner's added; the
// dispersion turns the velocity by a random angle up to dispersion_angle; a
// locked munition gets the target.
void CEGun::ComputeLaunchInfo_OneBarrel(ProjLaunchInfo& launch, int barrel, const Vector& aim) const
{
	if (!is_guided())
	{
		const Vector owner_velocity = owner->get_velocity();
		Vector velocity;
		ComputeProjectilePosAndVelocity_OneBarrel(launch.position, velocity, barrel, aim);
		launch.velocity = owner_velocity + velocity;
		launch.orientation = LookMatrix(launch.velocity);
	}
	else
	{
		CELauncher::ComputeLaunchInfo_OneBarrel(launch, barrel, aim);
	}

	if (GunArch()->dispersionAngle > 0.0f)
	{
		Vector axis = cross_product(RandomVector(1.0f), launch.velocity);
		const float dispersion = GunArch()->dispersionAngle;
		const float speed = launch.velocity.magnitude();
		const float length = tanf((rand() / 32768.0f) * dispersion) * speed;
		axis.resize(length);
		launch.velocity += axis;
		launch.velocity.resize(speed);
		launch.orientation = LookMatrix(launch.velocity);
	}

	if (MunitionArch()->seeker == Archetype::Munition::SeekerType::Lock && GetSecondsTillLock() <= 0.0f && target.get() != nullptr)
	{
		launch.target = target.get();
		launch.targetSubObj = targetSubObj;
	}
}

// True when a joint moved in its last update.
bool CEGun::IsJointInMotion() const
{
	return !joint1.settled || !joint2.settled;
}

// The pitch joint's pivot (its position less its orientation applied to the
// joint's child point), else the yaw joint's position, else the gun's.
Vector CEGun::GetTurretOrigin() const
{
	if (joint2.joint != -1)
	{
		const Matrix orientation = DALib::Engine->get_orientation(joint2.joint);
		const Vector position = DALib::Engine->get_position(joint2.joint);
		const JointInfo* const info = DALib::Engine->get_joint_info(joint2.joint);
		return position - orientation * info->child_point;
	}
	if (joint1.joint != -1)
	{
		return DALib::Engine->get_position(joint1.joint);
	}
	return DALib::Engine->get_position(GetRootIndex());
}

// A gun with a joint turns.
bool CEGun::IsMovable() const
{
	return joint2.joint != -1 || joint1.joint != -1;
}

// The turret frame relative to the gun's parent: the pitch axis (the pitch
// joint's axis in its parent's frame, else the gun's x axis), the yaw axis
// (the yaw joint's, else the gun's y axis) and their cross product.
void CEGun::ComputeTurretFrame()
{
	const INSTANCE_INDEX root = GetRootIndex();
	const Matrix parent = DALib::Engine->get_orientation(GetParentConnector(false));

	Vector up;
	const JointInfo* const root_info = DALib::Engine->get_joint_info(root);
	if (joint1.joint != -1)
	{
		up = parent * root_info->axis;
	}
	else
	{
		up = parent * (root_info->rel_orientation * Vector(0.0f, 1.0f, 0.0f));
	}

	Vector right;
	if (joint2.joint != -1)
	{
		const Matrix orientation = DALib::Engine->get_orientation(DALib::Engine->get_instance_parent(joint2.joint));
		const JointInfo* const info = DALib::Engine->get_joint_info(joint2.joint);
		right = orientation * info->axis;
	}
	else
	{
		right = DALib::Engine->get_orientation(root) * Vector(1.0f, 0.0f, 0.0f);
	}

	const Matrix frame(right, up, cross_product(right, up));
	turretFrame = parent.get_transpose() * frame;
}

// The yaw (about the turret's y axis, from -z) and the pitch of a direction.
void CEGun::DecomposeJointMotion(const Vector& direction, float& yaw, float& pitch) const
{
	const Matrix parent = DALib::Engine->get_orientation(GetParentConnector(false));
	const Matrix frame = parent * turretFrame;
	const Vector local = frame.get_transpose() * direction;
	yaw = atan2(local.x, -local.z);
	pitch = atan(local.y / sqrt(local.x * local.x + local.z * local.z));
}

// The yaw joint is the model's root joint, the pitch joint a revolute child
// of it.
void CEGun::LocateJoints()
{
	const INSTANCE_INDEX root = GetRootIndex();
	if (DALib::Engine->get_joint_info(root)->type == JT_REVOLUTE)
	{
		joint1.Init(this, root);
	}
	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(root, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
		child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(root, EN_DONT_RECURSE, child))
	{
		const JointInfo* const info = DALib::Engine->get_joint_info(child);
		if (info != nullptr && info->type == JT_REVOLUTE)
		{
			joint2.Init(this, child);
		}
	}
	ComputeTurretFrame();
}

void CEGun::LoseJoints()
{
	joint1.Lose();
	joint2.Lose();
}

// A new target restarts the lock and turns the turret towards it at once
// (unless a target point is aimed at). True when the target changed.
bool CEGun::SetTarget(CSimple* new_target, unsigned short sub_obj)
{
	const bool changed = new_target != target.get() || sub_obj != targetSubObj;
	if (changed)
	{
		timeOnTarget = 0.0f;
		target = new_target;
		targetSubObj = sub_obj;
		if (IsMovable() && target.get() != nullptr && targetPointAge > TARGET_POINT_VALID_TIME)
		{
			Vector lead;
			ComputeTgtLeadPosition(lead);
			float yaw;
			float pitch;
			DecomposeJointMotion(lead - GetTurretOrigin(), yaw, pitch);
			joint1.SetTargetAngle(-yaw);
			joint2.SetTargetAngle(pitch);
		}
	}
	return changed;
}

void CEGun::GetTarget(CSimple*& current_target, unsigned short& sub_obj) const
{
	current_target = target.get();
	sub_obj = targetSubObj;
}

void CEGun::SetTargetPoint(const Vector& point)
{
	targetPoint = point - GetTurretOrigin();
	targetPointAge = 0.0f;
}

// The point lies within the angle of barrel 0's direction.
bool CEGun::CanSeeTargetPoint(const Vector& point, float angle) const
{
	Vector direction = point - GetBarrelPosWS(0);
	direction.normalize();
	return dot_product(GetBarrelDirWS(0), direction) > cosf(angle);
}

// A turret that aims at the target object sees it when both joints point at
// it; otherwise barrel 0 must point at the target's lead position.
bool CEGun::CanSeeTargetObject(float angle) const
{
	if (target.get() == nullptr)
	{
		return false;
	}
	if (IsMovable() && targetPointAge > TARGET_POINT_VALID_TIME)
	{
		return joint1.IsAligned(angle) && joint2.IsAligned(angle);
	}
	Vector lead;
	if (ComputeTgtLeadPosition(lead))
	{
		return CanSeeTargetPoint(lead, angle);
	}
	return false;
}

// The sub-object's centre of mass, else the target's.
bool CEGun::GetTargetObjectPos(Vector& position) const
{
	CSimple* const simple = target.get();
	if (simple == nullptr)
	{
		return false;
	}
	const CEqObj* const object = CEqObj::cast(simple);
	if (targetSubObj == SUBOBJ_ID_NONE || object == nullptr || !object->get_sub_obj_center_of_mass(targetSubObj, position))
	{
		position = simple->get_center_of_mass();
	}
	return true;
}

// The point's yaw and pitch lie within the joints' limits widened by the
// tolerance (a missing joint: the tolerance alone).
bool CEGun::CanPointAt(const Vector& point, float tolerance) const
{
	if (IsDestroyed())
	{
		return false;
	}
	float yaw;
	float pitch;
	DecomposeJointMotion(point - GetTurretOrigin(), yaw, pitch);

	float low = -tolerance;
	float high = tolerance;
	joint1.AddLimits(low, high);
	wrap_limits(low, high);
	if (!(low <= -yaw && -yaw <= high))
	{
		return false;
	}

	low = -tolerance;
	high = tolerance;
	joint2.AddLimits(low, high);
	wrap_limits(low, high);
	return low <= pitch && pitch <= high;
}

// Where the target will be when a projectile from the gun's first barrel
// (relative to the barrel's object, else the owner) reaches it; a guided
// munition counts as arriving at once.
bool CEGun::ComputeTgtLeadPosition(Vector& lead) const
{
	CSimple* const simple = target.get();
	if (simple == nullptr || IsDestroyed())
	{
		return false;
	}

	Vector position;
	Vector velocity;
	const CEqObj* const object = CEqObj::cast(simple);
	if (targetSubObj != SUBOBJ_ID_NONE && object != nullptr)
	{
		if (!object->get_sub_obj_center_of_mass(targetSubObj, position))
		{
			position = simple->get_center_of_mass();
		}
		if (!object->get_sub_obj_velocity(targetSubObj, velocity))
		{
			velocity = simple->get_velocity();
		}
	}
	else
	{
		position = simple->get_center_of_mass();
		velocity = simple->get_velocity();
	}

	const CObject* shooter = reinterpret_cast<const CObject*>(DALib::Engine->get_user_data(barrels[0].hardpoint));
	if (shooter == nullptr)
	{
		shooter = owner;
	}
	const Vector relative_position = position - shooter->get_position();
	const Vector relative_velocity = velocity - shooter->get_velocity();

	float speed = GunArch()->muzzleVelocity;
	if (MunitionArch()->seeker == Archetype::Munition::SeekerType::Lock)
	{
		speed = 1000000000.0f;
	}
	float time = 0.0f;
	if (ComputeTimeToTgt(relative_position, relative_velocity, speed, time))
	{
		lead = position + relative_velocity * time;
	}
	else
	{
		lead = position;
	}
	return true;
}

// A locking seeker's range when it has one (and a cone), else the gun
// archetype's.
float CEGun::GetMunitionRange() const
{
	if (IsDestroyed())
	{
		return 0.0f;
	}
	const Archetype::Munition* const munition = MunitionArch();
	if (munition->seeker == Archetype::Munition::SeekerType::Lock && munition->seekerRange > 0.0f && munition->seekerFovDeg < 1.0f)
	{
		return munition->seekerRange;
	}
	return GunArch()->get_munition_range();
}

float CEGun::GetSecondsTillLock() const
{
	if (MunitionArch()->seeker != Archetype::Munition::SeekerType::Lock)
	{
		return 0.0f;
	}
	const float seconds = MunitionArch()->timeToLock - timeOnTarget;
	return seconds < 0.0f ? 0.0f : seconds;
}

// The earliest positive time t at which |position + velocity t| = speed t.
bool CEGun::ComputeTimeToTgt(const Vector& position, const Vector& velocity, float speed, float& time)
{
	const float b = dot_product(position, velocity);
	const float a = velocity.magnitude_squared() - speed * speed;
	const float d = b * b - position.magnitude_squared() * a;
	if (d < 0.0)
	{
		return false;
	}
	const float root = sqrt(d);
	const float inverse = 1.0f / a;
	const float t1 = (root - b) * inverse;
	const float t2 = (-b - root) * inverse;
	if (t1 > 0.0 && t2 > 0.0)
	{
		time = t1 < t2 ? t1 : t2;
	}
	else if (t1 > 0.0)
	{
		time = t1;
	}
	else if (t2 > 0.0)
	{
		time = t2;
	}
	else
	{
		return false;
	}
	return true;
}

// The joint joins AnimDB's list when it has to move more than a tenth of the
// aim tolerance.
void CEGun::JointChannel::SetTargetAngle(float angle)
{
	if (joint != -1 && fabs(angle - current) > AIM_TOLERANCE * 0.1f)
	{
		AnimDB::Add(this);
	}
	target = angle;
}

// Widens low / high by the joint's limits (a missing joint: none).
void CEGun::JointChannel::AddLimits(float& low, float& high) const
{
	if (joint != -1)
	{
		const JointInfo* const info = DALib::Engine->get_joint_info(joint);
		low += info->min0;
		high += info->max0;
	}
}

// The joint's range and current angle from the engine.
void CEGun::JointChannel::Init(CEGun* owner_gun, INSTANCE_INDEX instance)
{
	gun = owner_gun;
	joint = instance;
	const JointInfo* const info = DALib::Engine->get_joint_info(joint);
	if (info != nullptr && fabs(info->min0 - info->max0) >= TWO_PI)
	{
		limited = false;
	}
	if (!DALib::Engine->get_joint_state(joint, IE_JST_BASIC, &current))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: ID(0x%X) Failed to get_joint_state() for gun.  Get Scott. ARCH(%s) FILE(%s)",
			__FILE__, __LINE__, gun->GetOwner()->id, gun->EquipArch()->archID.get_string(), gun->EquipArch()->archName.get_string());
	}
}

// AnimDB's step: towards the target angle at the gun's turn rate (the short
// way round for an unlimited joint), the angle kept within -pi .. pi.
void CEGun::JointChannel::Update(float delta)
{
	float difference = target - current;
	if (!limited)
	{
		if (difference > PI)
		{
			difference -= TWO_PI;
		}
		else if (difference < -PI)
		{
			difference += TWO_PI;
		}
	}
	float angle = current;
	const float step = (gun != nullptr ? gun->GunArch()->turnRate : 0.0f) * delta;
	if (fabs(difference) < step)
	{
		angle += difference;
	}
	else if (difference > 0.0)
	{
		angle = step + angle;
	}
	else
	{
		angle = angle - step;
	}
	if (angle > PI)
	{
		angle -= TWO_PI;
	}
	else if (angle < -PI)
	{
		angle += TWO_PI;
	}
	DALib::Engine->set_joint_state(joint, IE_JST_BASIC, &angle);
	DALib::Engine->get_joint_state(joint, IE_JST_BASIC, &angle);
	settled = fabs(current - angle) < 0.0001;
	current = angle;
}
