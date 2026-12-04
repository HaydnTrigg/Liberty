#pragma once

#ifndef SERVERFUSEACTION_H
#define SERVERFUSEACTION_H

#include <x86math/3dMath.h>

#include <Common/CacheString.h>
#include <Common/DamageEntry.h>
#include <Common/FuseAction.h>
#include <Common/ID_String.h>

/*
 * ServerFuseAction.h
 *
 * The actions of the server's fuses: one class per action section of the
 * fuse files (ServerFuse::Read makes them). Each reads its values (Read),
 * does its work on the fuse's object when the fuse burns past its time
 * (Trigger) and copies its values into a new action of its kind (Clone, for
 * the copy of the fuse an object lights).
 */

class INI_Reader;
struct EqObj;
struct GameObject;

class ServerFuseAction : public FuseAction
{
public:
	ServerFuseAction() : owner(nullptr)
	{
	}

	EqObj* owner;							// ServerFuse::SetOwner

protected:
	// The object with this id in the owner's star system (null: none).
	GameObject* FindInOwnerSystem(unsigned int id) const;

	// The player who owns the object with this id (0: none): who inflicts
	// the damage of the action.
	unsigned int GetInflictorPlayer(unsigned int id) const;
};

class IgniteFuseAction : public ServerFuseAction
{
public:
	IgniteFuseAction() : fuseT(0.0f)
	{
	}

	virtual FuseAction* Clone() const;
	virtual bool Read(INI_Reader& ini);
	virtual void Trigger(unsigned int object, unsigned short sub_obj);
	virtual void UnTrigger(unsigned short sub_obj);

protected:
	void CopyArchProperties(const IgniteFuseAction& other);

	ID_String fuse;							// fuse
	float fuseT;							// fuse_t
};

class DestroyRootAction : public ServerFuseAction
{
public:
	virtual FuseAction* Clone() const;
	virtual bool Read(INI_Reader& ini);
	virtual void Trigger(unsigned int object, unsigned short sub_obj);
};

class DamageRootAction : public ServerFuseAction
{
public:
	DamageRootAction() : hitpoints(0), relative(true)
	{
	}

	virtual FuseAction* Clone() const;
	virtual bool Read(INI_Reader& ini);
	virtual void Trigger(unsigned int object, unsigned short sub_obj);

protected:
	void CopyArchProperties(const DamageRootAction& other);

	int hitpoints;							// hitpoints
	bool relative;							// damage_type (anything but "absolute")
};

class DestroyGroupAction : public ServerFuseAction
{
public:
	DestroyGroupAction() : fate(DamageEntry::SOF_ALIVE)
	{
	}

	virtual FuseAction* Clone() const;
	virtual bool Read(INI_Reader& ini);
	virtual void Trigger(unsigned int object, unsigned short sub_obj);

protected:
	void CopyArchProperties(const DestroyGroupAction& other);

	CacheString groupName;					// group_name ("random": one of the living groups)
	DamageEntry::SubObjFate fate;			// fate
};

class DamageGroupAction : public ServerFuseAction
{
public:
	DamageGroupAction() : hitpoints(0), relative(true)
	{
	}

	virtual FuseAction* Clone() const;
	virtual bool Read(INI_Reader& ini);
	virtual void Trigger(unsigned int object, unsigned short sub_obj);

protected:
	void CopyArchProperties(const DamageGroupAction& other);

	CacheString groupName;					// group_name
	int hitpoints;							// hitpoints
	bool relative;							// damage_type
};

class DestroyHardpointAttachmentAction : public ServerFuseAction
{
public:
	DestroyHardpointAttachmentAction() : fate(DamageEntry::SOF_ALIVE)
	{
	}

	virtual FuseAction* Clone() const;
	virtual bool Read(INI_Reader& ini);
	virtual void Trigger(unsigned int object, unsigned short sub_obj);

protected:
	void CopyArchProperties(const DestroyHardpointAttachmentAction& other);

	CacheString hardpoint;					// hardpoint ("random": one of the attached equipment)
	DamageEntry::SubObjFate fate;			// fate
};

class DamageHardpointAttachmentAction : public ServerFuseAction
{
public:
	DamageHardpointAttachmentAction() : hitpoints(0), relative(true)
	{
	}

	virtual FuseAction* Clone() const;
	virtual bool Read(INI_Reader& ini);
	virtual void Trigger(unsigned int object, unsigned short sub_obj);

protected:
	void CopyArchProperties(const DamageHardpointAttachmentAction& other);

	CacheString hardpoint;					// hardpoint
	int hitpoints;							// hitpoints
	bool relative;							// damage_type
};

class ImpulseAction : public ServerFuseAction
{
public:
	ImpulseAction() : force(0.0f), radius(0.0f), damage(0.0f), posOffset(0.0f, 0.0f, 0.0f)
	{
	}

	virtual FuseAction* Clone() const;
	virtual bool Read(INI_Reader& ini);
	virtual void Trigger(unsigned int object, unsigned short sub_obj);

protected:
	void CopyArchProperties(const ImpulseAction& other);

	CacheString hardpoint;					// hardpoint
	float force;							// force
	float radius;							// radius
	float damage;							// damage
	Vector posOffset;						// pos_offset
};

class TumbleAction : public ServerFuseAction
{
public:
	TumbleAction() : angDragScale(1.0f), turnThrottleLow(0.0f, 0.0f, 0.0f), turnThrottleHigh(1.0f, 1.0f, 1.0f),
		throttleLow(0.0f), throttleHigh(0.0f), engineKill(false)
	{
	}

	virtual FuseAction* Clone() const;
	virtual bool Read(INI_Reader& ini);
	virtual void Trigger(unsigned int object, unsigned short sub_obj);

protected:
	void CopyArchProperties(const TumbleAction& other);

	float angDragScale;						// ang_drag_scale
	Vector turnThrottleLow;					// turn_throttle_x / _y / _z: the ranges of the turns
	Vector turnThrottleHigh;
	float throttleLow;						// throttle
	float throttleHigh;
	bool engineKill;						// engine_kill
};

class MakeInvincibleAction : public ServerFuseAction
{
public:
	MakeInvincibleAction() : turnOn(true)
	{
	}

	virtual FuseAction* Clone() const;
	virtual bool Read(INI_Reader& ini);
	virtual void Trigger(unsigned int object, unsigned short sub_obj);

protected:
	void CopyArchProperties(const MakeInvincibleAction& other);

	bool turnOn;							// turn_on
};

class DumpCargoAction : public ServerFuseAction
{
public:
	virtual FuseAction* Clone() const;
	virtual bool Read(INI_Reader& ini);
	virtual void Trigger(unsigned int object, unsigned short sub_obj);

protected:
	void CopyArchProperties(const DumpCargoAction& other);

	CacheString originHardpoint;			// origin_hardpoint
};

#endif // SERVERFUSEACTION_H
