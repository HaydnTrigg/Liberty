#pragma once

#ifndef LANCER_SPACE_SPACEDUST_H
#define LANCER_SPACE_SPACEDUST_H

#include <Common/CacheString.h>
#include <Common/Universe.h>

/*
 * space/SpaceDust.h
 *
 * The dust around the camera: the system's dust effect (its spacedust), or a
 * zone's where the camera is in one, faded over when the camera changes
 * zones; switched off with config option 25.
 */

struct ICamera;

// The system's dust.
void SpaceDust_SetSystem(const CacheString& dust);

// (The system left) the dust effects let go.
void SpaceDust_Shutdown();

// Each frame: the dust at the camera, by the system's zones there.
void SpaceDust_Update(const Universe::ISystem* system, ICamera* camera);

#endif // LANCER_SPACE_SPACEDUST_H
