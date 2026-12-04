#pragma once

#ifndef LANCER_SPACE_HUD_H
#define LANCER_SPACE_HUD_H

/*
 * space/HUD.h
 *
 * The HUD (space/HUD.cpp): its items read from HUD.ini and what is passed
 * on to them (space/HUDItem.h), whether it is shown, the mouse steering,
 * the interface state the server keeps, and the controls of the player's
 * ship's behaviour that the HUD's windows and cameras use.
 *
 * The HUD is shown while the neural net is open or it is not switched off
 * (HUD_ToggleHidden). The mouse steers the player's ship once the left
 * button has been held for a quarter of a second or the mouse has moved far
 * enough from where it went down (HUD_IsMouseSteering).
 */

class Vector;
struct GameObject;
struct ICamera;
struct IObjRW;
struct ShipKeyCommand;
struct ViewRect;

// ---- The items --------------------------------------------------------------

// The file HUD_Load reads the items from.
void HUD_SetFile(const char* name);

// HUD.ini read: [HUD]'s shapes and the comm window's static; every other
// section made into an item by the factory of its name. The HUD is shown
// again and the mouse steering is off.
void HUD_Load();

// The comm window's static let go, each item told (HUDItem::unload) and
// deleted, the shapes unloaded.
void HUD_Unload();

// To each item: the target watched, the camera's pane, a frame drawn (the
// material batcher's bin order turned meanwhile).
void HUD_SetTarget(IObjRW* object);
void HUD_SetPane(const ViewRect* pane);
void HUD_Render(ICamera* camera, float dt);

// A command / event of the keys, to each item until one takes it.
bool HUD_KeyCommand(ShipKeyCommand* command);
bool HUD_KeyEvent(const int* event);

// The player's ship told to target an object (its sub-object; SUBOBJ_ID_NONE:
// the whole), as the key command USER_SET_TARGET (Space_KeyCommand).
void HUD_TargetObject(unsigned int id, unsigned short subObj);

// The objects the HUD shows (the waypoint's solar; space/Gamecam.cpp).
int HUD_GetObjectCount();
GameObject* HUD_GetObject(int index);

// The screen rectangle between two points through the interface camera.
// A point that does not project leaves its two corners at 0.
ViewRect HUD_GetScreenRect(const Vector& from, const Vector& to);

// ---- Shown / hidden ---------------------------------------------------------

// The HUD shown: the neural net open or the HUD not switched off.
bool HUD_IsShown();
bool HUD_IsHidden();

// The HUD switched off / on (with its sound).
void HUD_ToggleHidden();

// The HUD's buttons shown (HUDCamera: while it is the view).
void HUD_SetButtonsShown(bool shown);

// ---- The mouse steering -----------------------------------------------------

// Each frame (space/space.cpp): the player's ship turned towards the mouse
// while the left button is held (or the HUD is switched off) and nothing
// holds the ship.
void HUD_UpdateMouseSteering();

// The mouse steers (the button held long enough).
bool HUD_IsMouseSteering();

// A window message (nn/NeuroNet.cpp): a left button press noted.
void HUD_WindowMessage(unsigned int message, unsigned int wParam, unsigned int lParam);

// ---- The interface state ----------------------------------------------------

// The bits of the interface state: which of the HUD's windows are open (the
// server keeps them with the character; both windows open at first).
enum InterfaceStateBits
{
	INTERFACE_TARGET_OPEN	= 0x01,		// the target window (space/HUD_Target.cpp)
	INTERFACE_STATUS_OPEN	= 0x02,		// the status window (space/HUD_Status.cpp)
	INTERFACE_WEAPON_LIST	= 0x04		// the status window's weapon list
};

// The interface state the server set (IClient's SETINTERFACESTATE).
void HUD_SetInterfaceState(int state);

// Whether one of the bits is set.
bool HUD_HasInterfaceState(int bits);

// Bits set or cleared, and the server told.
void HUD_SetInterfaceStateBits(int bits, bool on);

// The server's settings of the target and the status window (IClient's
// CFGINTERFACENOTIFICATION "target_window" / "status_window"; kept, not
// read).
void HUD_SetTargetWindowSetting(unsigned int value);
void HUD_SetStatusWindowSetting(unsigned int value);

// ---- The player's ship's behaviour ------------------------------------------

// The direction the behaviour turns to (not while the status window holds
// the controls - the turret or the rear view - unless it is none); reset.
void HUD_SetDirection(float x, float y, float z);
void HUD_ResetDirection();

void HUD_SetAfterburner(bool on);
void HUD_SetAutoLevel(bool on);
void HUD_SetAutoAvoidance(bool on);
void HUD_SetBrakeReverse(bool on);
void HUD_SetCruise(bool on);
void HUD_SetEngineEngaged(bool on);

// A strafe burst (StrafeDir).
void HUD_StrafeBurst(int direction);

// The throttle (-1 .. 1; 0 without a ship); set, clamped - 0 switches cruise
// off.
float HUD_GetThrottle();
void HUD_SetThrottle(float value);

// The player's engine in cruise / active.
bool HUD_IsCruiseEngaged();
bool HUD_IsEngineActive();

#endif // LANCER_SPACE_HUD_H
