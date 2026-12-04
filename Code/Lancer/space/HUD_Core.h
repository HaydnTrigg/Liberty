#pragma once

#ifndef LANCER_SPACE_HUD_CORE_H
#define LANCER_SPACE_HUD_CORE_H

/*
 * space/HUD_Core.h
 *
 * The helpers of the HUD's core gauges (space/HUD_Core.cpp) that the other
 * HUD items and the neural net's help window use: an object's shield points,
 * whether a solar has been visited, and the name of an object's type.
 */

struct CEqObj;
struct CSimple;

// The hit points of an object's shields above their offline thresholds: at
// most (capacity) and now (strength, the functioning shields'); *active
// (when not nullptr) set if one of them is active. None for the object of
// the id "Ku07_02".
void HUD_GetShieldPoints(CEqObj* object, float* capacity, float* strength, bool* active);

// The object is a solar the player has not visited.
bool HUD_IsUnvisitedSolar(CSimple* object);

// A solar's visit flags (its own and the player's visited state; bit 0:
// visited); 1 for an object that is not a solar.
unsigned char HUD_GetVisitFlags(CSimple* object);

// The string resource of the name of the object's type (moon, planet, sun,
// satellite, jump gate, trade lane ring, station; 0x4A7 for the others).
unsigned int HUD_GetTypeName(CSimple* object);

#endif // LANCER_SPACE_HUD_CORE_H
