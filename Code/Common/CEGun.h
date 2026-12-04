#pragma once

#ifndef CEGUN_H
#define CEGUN_H

#include <cmath>

#include <x86math/3dMath.h>

#include "AnimDB.h"
#include "Archetype.h"
#include "BaseWatcher.h"
#include "CELauncher.h"
#include "CSimple.h"
#include "Common.h"

/*
 * CEGun.h
 *
 * A gun or a turret: a launcher of munitions with a target to aim at. A
 * turret turns its yaw and pitch joints towards the target through AnimDB
 * (JointChannel).
 */

namespace Archetype
{
	struct Gun;
	struct Munition;
}

class COMMON_DEC CEGun : public CELauncher
{
public:
	// One turret joint (a revolute joint of the gun's model) that AnimDB
	// turns towards its target angle (radians). Update and Init are out of
	// line.
	struct JointChannel : public AnimDB::VChannel
	{
		JointChannel() : gun(nullptr), joint(-1), limited(true), target(0.0f), current(0.0f), settled(true)
		{
		}

		virtual void Update(float delta);

		virtual INSTANCE_INDEX GetInstance() const
		{
			return joint;
		}

		void Init(CEGun* owner, INSTANCE_INDEX instance);

		// The joint leaves AnimDB's list and is cleared.
		void Lose()
		{
			if (joint != -1)
			{
				AnimDB::Rem(this);
			}

			gun = nullptr;
			joint = -1;
			limited = true;
			target = 0.0f;
			current = 0.0f;
			settled = true;
		}

		// A new target angle; the joint joins AnimDB's list when it has to
		// move more than a tenth of the aim tolerance.
		void SetTargetAngle(float angle);

		// Widens low / high by the joint's limits.
		void AddLimits(float& low, float& high) const;

		// The joint points at its target within the tolerance (the short way
		// round for an unlimited joint).
		bool IsAligned(float tolerance) const
		{
			if (joint != -1)
			{
				float difference = std::fabs(current - target);
				if (!limited && difference > PI)
				{
					difference = 2.0f * PI - difference;
				}

				return difference < tolerance;
			}

			return true;
		}

		CEGun* gun;
		INSTANCE_INDEX joint;							// the joint's engine instance (-1: none)
		bool limited;						// Init clears it for a joint whose limits span a full turn
		float target;						// the angle to turn to
		float current;
		bool settled;						// the last Update did not move the joint
	};

	CEGun(CEqObj* owner, unsigned short id, const Archetype::Gun* archetype, bool temporary);
	virtual ~CEGun();

	virtual bool Activate(bool on);
	bool CanPointAt(const Vector& position, float tolerance) const;
	bool CanSeeTargetObject(float tolerance) const;
	bool CanSeeTargetPoint(const Vector& position, float tolerance) const;
	bool ComputeTgtLeadPosition(Vector& position) const;
	static bool ComputeTimeToTgt(const Vector& position, const Vector& velocity, float speed, float& time);
	virtual bool Connect(const char* hardpoint);
	virtual void ConsumeFireResources();
	virtual FireResult Fire(const Vector& target);
	float GetMunitionRange() const;
	float GetSecondsTillLock() const;
	void GetTarget(CSimple*& target, unsigned short& sub_obj) const;
	Vector GetTurretOrigin() const;
	const Archetype::Gun* GunArch() const;
	bool IsJointInMotion() const;
	const Archetype::Munition* MunitionArch() const;
	bool SetTarget(CSimple* target, unsigned short sub_obj);
	void SetTargetPoint(const Vector& point);
	virtual bool Update(float delta, unsigned int flags);

	static CEGun* cast(CEquip* equip);
	static const CEGun* cast(const CEquip* equip);

	bool is_guided() const
	{
		return MunitionArch()->is_guided();
	}

protected:
	virtual FireResult CanFire(const Vector& target) const;
	virtual void ComputeLaunchInfo_OneBarrel(ProjLaunchInfo& launch, int barrel, const Vector& target) const;
	void ComputeTurretFrame();
	void DecomposeJointMotion(const Vector& direction, float& yaw, float& pitch) const;
	virtual void Disconnect();
	bool GetTargetObjectPos(Vector& position) const;
	bool IsMovable() const;
	void LocateJoints();
	void LoseJoints();

	static const float TARGET_POINT_VALID_TIME;

public:
	JointChannel joint1;					// the yaw joint (the model's root joint, if revolute)
	JointChannel joint2;					// the pitch joint (a revolute child of the root)
	Matrix turretFrame;						// ComputeTurretFrame (the constructor: identity)
	Watcher<CSimple> target;
	unsigned short targetSubObj;			// SUBOBJ_ID_NONE: the whole target
	Vector targetPoint;						// relative to the turret origin (SetTargetPoint)
	float targetPointAge;					// valid below TARGET_POINT_VALID_TIME
	float timeOnTarget;					// the time the target has been seen (the lock; ConsumeFireResources clears it)
};

#endif // CEGUN_H
