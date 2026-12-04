#pragma once

#ifndef LANCER_SPACE_STARSYS_H
#define LANCER_SPACE_STARSYS_H

#include <list>

/*
 * space/StarSys.h
 *
 * The star system the player is in (space/StarSys.cpp): its file read when
 * it is entered (the background, the ambient light, the music, the dust, the
 * nebulae, the asteroid fields, the solars and what the system preloads),
 * everything let go when it is left, and each frame the nebulae, rings, dust
 * and asteroids moved and the music chosen - the system's space, danger or
 * battle music, or the mission's.
 *
 * The zones the objects are looked up in are the system's nebulae: an
 * object keeps the nebula it is in and how deep (its immersion, 0 - 1), and
 * its lights blend the system's ambient light with the nebula's.
 */

class Vector;
struct DamageList;
struct GameObject;
struct ICamera;
struct INebula;
struct RGB;

namespace Universe
{
	struct ISystem;
}

// ---- The system ------------------------------------------------------------

// The system entered: its file read, its solars made, the spatial index of
// the solars built. As shipped: an id that is no system is reported, then the
// null system is read all the same.
void StarSys_Load(unsigned int system);

// The system left: everything but 'keep' (the player's ship) let go.
void StarSys_Unload(GameObject* keep);

// Space left for good (the system's preloaded archetypes let go).
void StarSys_Shutdown();

// Each frame: the dust, nebulae, planet rings and asteroid fields moved, the
// music chosen.
void StarSys_Update(float dt);

// The current system's id (0: none) and its Universe entry.
unsigned int StarSys_GetSystem();
const Universe::ISystem* StarSys_GetCurrentSystem();

// The player's ship collides with nothing for that long (multiplayer: after
// its launch).
void StarSys_SetCollisionDelay(double seconds);

// ---- The background and the lights -----------------------------------------

// The star sphere drawn (space/Gamecam.cpp).
void StarSys_DrawBackground(ICamera* camera);

// The system's space_color, and its ambient light brightened by the
// brightness option.
const RGB& StarSys_GetBackgroundColor();
const RGB& StarSys_GetAmbient();

// The colour (red, green, blue) the screen is cleared with at the position:
// deep in a nebula its fog's.
void StarSys_GetClearColor(const Vector& position, unsigned char color[3]);

// The lights of an object at the position: the ambient light blended with
// its nebula's by the immersion, the nebula's fog and the strongest game
// lights near it ('all': the lights of every kind; up to 128 - Liberty's
// change, the shipped game took four).
void StarSys_LightObject(const Vector& position, float radius, ICamera* camera, INebula* zone, float immersion,
	bool all);

// ---- The nebulae -----------------------------------------------------------

// The system's nebulae.
std::list<INebula*>& StarSys_GetNebulae();

// The nebula the position is in ('first' tried first: the one it was in
// last) and how deep (null and 0: none; 'immersion' may be null).
INebula* StarSys_FindZone(const Vector& position, float* immersion, INebula* first);

// ---- The music -------------------------------------------------------------

// The damage the ship took: when the player hit a hostile or a hostile hit
// the player, the battle music starts.
void StarSys_OnShipDamaged(GameObject* ship, const DamageList* damage);

// The player fired: at a hostile target the battle music starts.
void StarSys_OnPlayerFired(unsigned int ship);

// The mission's music (0: the system's of that kind), its fade time (-1: the
// default) and whether it plays once; cleared again by
// StarSys_ClearMusicOverride.
void StarSys_SetMusicOverride(unsigned int space, unsigned int danger, unsigned int battle, unsigned int special,
	float fade, bool once);
void StarSys_ClearMusicOverride();

// A voice line kept loaded while the system is ([Archetype] voice), and
// whether one is.
void StarSys_PreloadVoiceLine(unsigned int voice, unsigned int line);
bool StarSys_IsVoiceLinePreloaded(unsigned int voice, unsigned int line);

#endif // LANCER_SPACE_STARSYS_H
