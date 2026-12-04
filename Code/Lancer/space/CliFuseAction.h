#pragma once

#ifndef LANCER_SPACE_CLIFUSEACTION_H
#define LANCER_SPACE_CLIFUSEACTION_H

#include <vector>

#include <Common/CacheString.h>
#include <Common/ExplosionArch.h>
#include <Common/FuseAction.h>
#include <Common/ID_String.h>
#include <x86math/3dMath.h>

#include "space/Effect.h"

/*
 * space/CliFuseAction.h
 *
 * The client's fuse actions (as the server's, Server\Space\ServerFuseAction.h),
 * one ini section each: start_explosion, start_cam_particles, start_effect,
 * impulse and ignite_fuse. ClientFuse::Read makes them, Clone copies them
 * (each with a CopyArchProperties of its own type, a virtual function after
 * FuseAction's). Common.dll's Fuse calls them through their vtables.
 */

class INI_Reader;
struct EffectArch;
struct EquippedObj;

class ClientFuseAction : public FuseAction
{
public:
	ClientFuseAction() : owner(nullptr)
	{
	}

	EquippedObj* owner;				// ClientFuse::SetOwner
};

// start_explosion: an explosion at a hardpoint of the object.
class StartExplosionAction : public ClientFuseAction
{
public:
	StartExplosionAction() : posOffset(0.0f, 0.0f, 0.0f), arch(nullptr)
	{
	}

	FuseAction* Clone() const override
	{
		StartExplosionAction* action = new StartExplosionAction;
		action->CopyArchProperties(*this);
		return action;
	}

	bool Read(INI_Reader& ini) override;
	int Load() override;
	int UnLoad() override;
	void Trigger(unsigned int id, unsigned short subObj) override;
	void UnTrigger(unsigned short subObj) override;

protected:
	virtual void CopyArchProperties(const StartExplosionAction& src);

	ID_String explosion;			// explosion
	CacheString hardpoint;			// hardpoint
	Vector posOffset;				// pos_offset
	Archetype::Explosion* arch;		// Load: the explosion (Explosion_AddRef)
};

// start_cam_particles: the camera's flash (cameraEffectFactory).
class StartCameraParticlesAction : public ClientFuseAction
{
public:
	StartCameraParticlesAction() : arch(nullptr)
	{
	}

	FuseAction* Clone() const override
	{
		StartCameraParticlesAction* action = new StartCameraParticlesAction;
		action->CopyArchProperties(*this);
		return action;
	}

	bool Read(INI_Reader& ini) override;
	int Load() override;
	int UnLoad() override;
	void Trigger(unsigned int id, unsigned short subObj) override;
	void UnTrigger(unsigned short subObj) override;

protected:
	virtual void CopyArchProperties(const StartCameraParticlesAction& src);

	ID_String effect;				// effect
	EffectArch* arch;				// Load: EffectArch_Find(effect)
};

// start_effect: an effect at the object's hardpoints (attached, or free
// where they are).
class StartEffectAction : public ClientFuseAction
{
public:
	// A hardpoint the effect starts on, with its ori_offset / pos_offset.
	struct Attachment
	{
		CacheString hardpoint;		// hardpoint
		Transform offset;			// ori_offset (the matrix), pos_offset (the translation)
	};

	StartEffectAction() : attached(false), arch(nullptr)
	{
	}

	virtual ~StartEffectAction();

	FuseAction* Clone() const override
	{
		StartEffectAction* action = new StartEffectAction;
		action->CopyArchProperties(*this);
		return action;
	}

	bool Read(INI_Reader& ini) override;
	int Load() override;
	int UnLoad() override;
	void Trigger(unsigned int id, unsigned short subObj) override;
	void UnTrigger(unsigned short subObj) override;

protected:
	virtual void CopyArchProperties(const StartEffectAction& src);

	ID_String effect;				// effect
	bool attached;					// attached
	std::vector<Attachment> attachments;	// hardpoint (with its ori_offset / pos_offset)
	EffectArch* arch;
	EffectInstance instance;
};

// impulse: a push at a point of the object.
class ClientImpulseAction : public ClientFuseAction
{
public:
	ClientImpulseAction() : force(0.0f), radius(0.0f), posOffset(0.0f, 0.0f, 0.0f)
	{
	}

	FuseAction* Clone() const override
	{
		ClientImpulseAction* action = new ClientImpulseAction;
		action->CopyArchProperties(*this);
		return action;
	}

	bool Read(INI_Reader& ini) override;
	void Trigger(unsigned int id, unsigned short subObj) override;

protected:
	virtual void CopyArchProperties(const ClientImpulseAction& src);

	CacheString hardpoint;			// hardpoint
	float force;					// force
	float radius;					// radius
	Vector posOffset;				// pos_offset
};

// ignite_fuse: another fuse lit on the object.
class ClientIgniteFuseAction : public ClientFuseAction
{
public:
	ClientIgniteFuseAction() : loaded(false)
	{
	}

	FuseAction* Clone() const override
	{
		ClientIgniteFuseAction* action = new ClientIgniteFuseAction;
		action->CopyArchProperties(*this);
		return action;
	}

	bool Read(INI_Reader& ini) override;

	// The fuse's own Load, once.
	int Load() override;
	int UnLoad() override;

protected:
	virtual void CopyArchProperties(const ClientIgniteFuseAction& src);

	ID_String fuse;					// fuse
	bool loaded;					// Load: the fuse is loaded
};

#endif // LANCER_SPACE_CLIFUSEACTION_H
