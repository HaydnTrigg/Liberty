#pragma once

#ifndef LANCER_SPACE_COLLIDE_H
#define LANCER_SPACE_COLLIDE_H

/*
 * space/Collide.h
 *
 * The client's collision pass (space/Collide.cpp), the counterpart of
 * Server.dll's: the bullets make their collisions, then every collision of
 * the system's last physics step goes to both objects
 * (GameObject::collide), the first with the normal and the impulse negated.
 */

// Each frame (space/space.cpp).
void Collide_Update();

#endif // LANCER_SPACE_COLLIDE_H
