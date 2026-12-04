#pragma once

#ifndef PROJECTILELAUNCH_H
#define PROJECTILELAUNCH_H

#include <x86math/3dMath.h>

#include <Common/Common.h>

/*
 * ProjectileLaunch.h
 *
 * What the star system makes new objects of: the projectiles a launcher
 * fired (the launchers fill one per projectile from the CELauncher's
 * ProjLaunchInfo) and loot (jettisoned cargo, what a destroyed object
 * leaves, mined goods).
 */

namespace Archetype
{
	struct CounterMeasure;
	struct Equipment;
	struct Mine;
	struct Munition;
}

struct MineLaunch
{
	MineLaunch() : ownerPlayer(0), ownerID(0), launcherID(SUBOBJ_ID_NONE), mine(nullptr)
	{
	}

	unsigned int ownerPlayer;
	unsigned int ownerID;					// the object that fired
	unsigned short launcherID;
	const Archetype::Mine* mine;
	Vector position;
	Matrix orientation;
	Vector velocity;
};

struct CounterMeasureLaunch
{
	CounterMeasureLaunch() : ownerPlayer(0), ownerID(0), launcherID(SUBOBJ_ID_NONE), counterMeasure(nullptr)
	{
	}

	unsigned int ownerPlayer;
	unsigned int ownerID;
	unsigned short launcherID;
	const Archetype::CounterMeasure* counterMeasure;
	Vector position;
	Matrix orientation;
	Vector velocity;
};

// A guided missile.
struct MunitionLaunch
{
	MunitionLaunch() : ownerPlayer(0), ownerID(0), launcherID(SUBOBJ_ID_NONE), munition(nullptr), targetID(0),
		targetSubObj(SUBOBJ_ID_NONE)
	{
	}

	unsigned int ownerPlayer;
	unsigned int ownerID;
	unsigned short launcherID;
	const Archetype::Munition* munition;
	Vector position;
	Matrix orientation;
	Vector velocity;
	unsigned int targetID;
	unsigned short targetSubObj;
};

// The bullets of a gun (a multiplayer server's).
struct ProjectileLaunch
{
	unsigned int ownerID;
	const Archetype::Munition* munition;
	unsigned short launcherID;
	Vector position;
	Matrix orientation;
	Vector velocity;
};

// One loot object.
struct LootLaunch
{
	LootLaunch() : id(0), crate(nullptr), hitPts(0.0f), contents(nullptr), contentsHitPts(0.0f), units(0), flag(0),
		infocard(0), canAITractor(true), temporary(false)
	{
	}

	unsigned int id;
	Archetype::Equipment* crate;			// the archetype of the loot object
	float hitPts;
	Archetype::Equipment* contents;
	float contentsHitPts;
	unsigned int units;
	unsigned int flag;						// a client the object is flagged for (0: none)
	unsigned int infocard;					// pub::SpaceObj::LootInfo's (CLoot::CreateParms::idsName)
	Vector velocity;
	Vector position;
	Matrix orientation;
	Vector angularVelocity;
	bool canAITractor;
	bool temporary;							// mission loot
};

#endif // PROJECTILELAUNCH_H
