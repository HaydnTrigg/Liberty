#pragma once

#ifndef LANCER_SPACE_SPACE_H
#define LANCER_SPACE_SPACE_H

/*
 * space/Space.h
 *
 * The game in space (space/space.cpp): the environment the game flow switches
 * to while the player flies, with its cameras (the inside views, the script,
 * static, docking and death views) and the player's ship. What the other
 * objects ask of it: the player's ship and client id, which view is current,
 * the views set from the server's packets, the system switch or base that is
 * waiting for the next frame, and the key commands passed on to the view and
 * the ship.
 *
 * The functions that set a view switch to it only while space is up (it is
 * the game flow's current environment); otherwise the camera keeps its new
 * place for the next time.
 */

class Transform;
struct GameObject;
struct ICamera;
struct IEnvironment;
struct IObjRW;
struct ShipKeyCommand;

// ---- The player's ship -----------------------------------------------------

// The player's ship (null: none) and the player's client id.
GameObject* Space_GetPlayer();
unsigned int Space_GetClientID();

// Whether the id (without its two top bits: 0 is none) is the player's ship's,
// as the ship was made.
bool Space_IsPlayerShip(unsigned int id);

// (The server's REQUESTCREATESHIPRESP) the answer to the player's request for
// a ship, and that it has come.
extern bool createShipResponse;
extern bool createShipAnswered;

// (The server's LAUNCH) the player's ship has been launched.
extern bool shipLaunched;

// The player's ship has landed on the base: the player's base set, the
// location cleared, space ends.
void Space_Landed(const unsigned int& base);

// The player's ship has been destroyed: the death view - from where the view
// is, the third person's when it was the cockpit's - drifting away, slower
// when something is near; the ship's controls taken.
void Space_StartDeathView();

// For the next frame: the player's ship jumps to the system (its file loaded,
// the ship made physical in it, the server told), or it has docked with the
// base (the player's base set, space ends).
void Space_SetPendingSystem(const unsigned int& system, bool unused);
void Space_SetPendingBase(const unsigned int& base);

// Space is loading the system or the player's ship (the HUD is not drawn).
bool Space_IsLoading();

// ---- The views -------------------------------------------------------------

// The game flow's environment of space.
IEnvironment* Space_Get();

// The inside views: the cockpit's, the third person's and the turret's.
ICamera* Space_GetFirstPersonCamera();
ICamera* Space_GetThirdPersonCamera();
ICamera* Space_GetTurretCamera();

// The cockpit's view / the docking view is the current camera.
bool Space_IsInside();
bool Space_IsDockingView();

// The view by its camera's name (cameras.ini's, "player": the inside view
// chosen last).
void Space_SetCamera(const char* name);

// The script camera's script, the object it moves with and its frame
// (transform: null for the object's own).
void Space_SetScriptCamera(IObjRW* object, const Transform* transform, const char* script);

// A script camera has been set since space came up.
bool Space_IsScriptCameraSet();

// The static camera's / the docking camera's place in the world.
void Space_SetStaticCamera(const Transform& transform);
void Space_SetDockingCamera(const Transform& transform);

// The docking camera fades out before the time (seconds) is up; it must be the
// current view (an error otherwise, and the fade is set all the same).
void Space_FadeOutDockingCamera(float time);

// The current view has been cut (EngineCamera::cut set): what fades in
// with the view (nebula fog, asteroids, terrain) is shown at once.
void Space_SetCameraCut();

// ---- The keys --------------------------------------------------------------

// The status window's held keys (0x39, 0xBF) let go.
void Space_ReleaseStatusKeys();

// A command of the keys: to the view first; then, from 0x0F on, the ship the
// view looks at carries it out (EquippedObj::key_command). True: taken.
bool Space_KeyCommand(ShipKeyCommand* command);

#endif // LANCER_SPACE_SPACE_H
