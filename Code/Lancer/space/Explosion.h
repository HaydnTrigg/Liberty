#pragma once

#ifndef LANCER_SPACE_EXPLOSION_H
#define LANCER_SPACE_EXPLOSION_H

#include <Common/ExplosionArch.h>
#include <x86math/3dMath.h>

/*
 * space/Explosion.h
 *
 * The explosions of space: an explosion archetype's effects, its push of the
 * objects near it, its debris and the innards it throws out, run as an action
 * of the exploding object. The archetypes' resources are referenced while an
 * object or a weapon may set one off.
 */

struct IAction;
struct GameObject;

// The archetypes of the explosion's effects and innards held (loaded).
void Explosion_AddRef(Archetype::Explosion* explosion);

// The archetypes of the explosion's effects and innards let go.
void Explosion_Release(Archetype::Explosion* explosion);

// The action that sets the explosion off on the object at the position.
IAction* Explosion_CreateAction(Archetype::Explosion* explosion, GameObject* object, const Vector& position);

#endif // LANCER_SPACE_EXPLOSION_H
