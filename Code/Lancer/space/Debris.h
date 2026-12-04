#pragma once

#ifndef LANCER_SPACE_DEBRIS_H
#define LANCER_SPACE_DEBRIS_H

#include <float.h>

#include <Common/ID_String.h>
#include <x86math/3dMath.h>

/*
 * space/Debris.h
 *
 * The debris of space: the pieces an explosion breaks off an object, or the
 * innards it throws out, each with a debris type - a [Debris] section of the
 * debris files, kept by nickname id; a default one stands for the unknown.
 */

struct CObject;
struct GameObject;

namespace Archetype
{
	struct Root;
}

// A [Debris] section; the defaults are the constructor's.
struct DebrisArch
{
	// death_method: how the debris goes when its lifetime is over.
	enum DeathMethod
	{
		EXPLODING = 0,				// "exploding": its explosion (none: it vanishes)
		VANISHING = 1				// "vanishing" (the default): it vanishes - early once the camera has culled it
	};

	DebrisArch() : lifetimeMin(0.0f), lifetimeMax(FLT_MAX), deathMethod(VANISHING), linearDrag(0.0f), angularDrag(0.0f, 0.0f, 0.0f)
	{
	}

	float lifetimeMin;				// lifetime = min[, max] (seconds; the debris picks one between them)
	float lifetimeMax;
	int deathMethod;				// DeathMethod
	ID_String explosion;			// explosion (Archetype::Explosion)
	ID_String trail;				// trail (an effect, attached along the velocity)
	float linearDrag;				// linear_drag (divided by the mass: the damping)
	Vector angularDrag;				// angular_drag (divided by the moment of inertia)
};

// A part broken off (its Common.dll object given).
GameObject* Debris_Create(CObject* part, DebrisArch* type);

// A new object of the archetype at the position.
GameObject* Debris_Create(Archetype::Root* arch, DebrisArch* type, const Vector& position);

// Null: there is none.
DebrisArch* Debris_FindArch(const unsigned int& id);

DebrisArch* Debris_DefaultArch();

// The [Debris] sections of a file; the number of new types.
int Debris_Load(const char* file, bool quiet);

// Every type let go.
void Debris_Shutdown();

#endif // LANCER_SPACE_DEBRIS_H
