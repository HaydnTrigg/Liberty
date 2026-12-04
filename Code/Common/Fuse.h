#pragma once

#ifndef FUSE_H
#define FUSE_H

#include <list>
#include <map>

#include "Common.h"
#include "ID_String.h"

/*
 * Fuse.h
 *
 * A fuse: a time line of actions (FuseAction) that runs on an object once
 * it is lit (IgniteAt) - explosions, damage, debris, the death of a ship.
 * Burn advances every ignition by the time burnt and triggers the actions
 * whose time it passes. The server and the client derive their fuses from
 * it. operator= is the implicit one.
 */

class FuseAction;
class INI_Reader;

// An ignition as IgniteAt is told it.
struct FuseBurn
{
	unsigned int unknown00;					// IgniteAt's first argument
	unsigned short id;
	float time;
	float unknown0C;
	float unknown10;
};

class COMMON_DEC Fuse
{
public:
	// One ignition: the object and sub-object it burns on and where on the
	// time line it is (Burn widens [low, high] by the time burnt).
	struct Burning
	{
		unsigned int id;					// handed to FuseAction::Trigger
		unsigned short subObj;
		float start;						// where it was lit (0 - 1)
		float low;
		float high;
	};

	virtual ~Fuse();
	virtual void FreeActions();

	Fuse(const ID_String& name = ID_String(""), float lifetime = -1.0f) : name(name), lifetime(lifetime), deathFuse(false), randomize(false)
	{
	}

	Fuse(const Fuse& other);

	int ActionCount() const
	{
		return static_cast<int>(actions.size());
	}

	void Burn(float time);
	bool IgniteAt(unsigned int id, unsigned short subObj, float t);

	bool IsBurning() const
	{
		return burnings.size() != 0;
	}

	bool IsDeathFuse() const
	{
		return deathFuse;
	}

	bool IsSpent() const;
	bool IsSpentAt(float t) const;

	float Lifetime() const
	{
		return lifetime;
	}

	void Load() const;

	const ID_String& Name() const
	{
		return name;
	}

	bool OverrideLifetime(float time);
	void RandomizeActions();
	bool UnBurn(unsigned short subObj, float t);
	void UnLoad() const;

protected:
	bool ReadFuseValues(INI_Reader& ini);

	typedef std::multimap<float, FuseAction*> ActionMap;

	ID_String name;
	float lifetime;
	bool deathFuse;							// death_fuse
	ActionMap actions;						// by trigger time (at_t)
	bool randomize;							// an action wants Randomize (RandomizeActions)
	std::list<Burning> burnings;
};

#endif // FUSE_H
