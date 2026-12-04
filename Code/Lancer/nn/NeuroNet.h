#pragma once

#ifndef LANCER_NN_NEURONET_H
#define LANCER_NN_NEURONET_H

#include <list>

#include <Common/BaseWatcher.h>
#include <x86math/3dMath.h>

#include "cmn/RGBA.h"
#include "space/GameObject.h"

/*
 * nn/NeuroNet.h
 *
 * The neural net: the interface's layer over the game (the main buttons and
 * their windows, the arrival text, the story star, the tool tips) - made
 * when the player enters a base or space and destroyed when the player
 * leaves. Also the colours and names the neural net and the HUD give the
 * objects, the objects the HUD watches, and the text buffers the neural
 * net's windows and the HUD share.
 */

struct Win3D;

// The neural net set up (once): the knowledge and infocard maps, the main
// buttons' window (createButtons), the voice lines.
void NeuroNet_Create(bool createButtons);
// The neural net closed: the main buttons' window, the trade window, the
// maps, the arrival text, the story star's objectives, the mission message.
void NeuroNet_Destroy();

// The neural net cannot be used now: a dialog is open, the mouse is not
// over the interface, the game is suspended, the location controller blocks
// it, or the player is in space without a ship.
bool NeuroNet_IsUnavailable();
// One of the main buttons' windows is open.
bool NeuroNet_IsWindowOpen();
// The open main button window closed (before another window opens).
void NeuroNet_CloseWindow();
// The main buttons' window: where the window of the id goes; the button of
// the id (nullptr without the main buttons).
void NeuroNet_SetWindowPosition(unsigned int id, const Vector& position);
Win3D* NeuroNet_GetButton(unsigned int id);

// A click on a character or a button: docked (the main buttons up, none of
// their windows open) a tip and the click's sound; in space the HUD's click.
void NeuroNet_OnClick(unsigned int message, unsigned int wParam, unsigned int lParam);

// Every frame, after the neural net's windows: the controls' batched wires
// and buttons drawn, the fonts' strings flushed.
void NeuroNet_FlushControls();

// ---- Colours and names --------------------------------------------------

// A gauge's colour by its share: light blue under a quarter, orange under a
// half, red to three quarters, blinking grey above.
RGBA NeuroNet_GetGaugeColor(float share);
// The object's attitude towards the player: -1 hostile, 1 friendly, 0
// neutral or not known.
int NeuroNet_GetAttitude(GameObject* player, GameObject* object);
// An object's colour for the player: purple when its player asks to trade,
// pink for a player of the player's group, else by the attitude.
RGBA NeuroNet_GetObjectColor(GameObject* player, GameObject* object);
// A reputation's colour: red hostile, green friendly, white otherwise.
RGBA NeuroNet_GetReputationColor(float reputation);
// A reputation's level: 0 hostile, 1 unfriendly, 2 neutral, 3 friendly, 4
// an ally.
int NeuroNet_GetReputationLevel(float reputation);
// An object type's name (a string resource; 0: none).
unsigned int NeuroNet_GetTypeName(unsigned int type);

// ---- Watched objects ----------------------------------------------------

// An object the HUD watches: Common's watcher, compared by the object.
struct WatchedObject : public Watcher<Simple>
{
	WatchedObject(Simple* object = nullptr) : Watcher<Simple>(object)
	{
	}

	bool operator==(const WatchedObject& other) const
	{
		return get() == other.get();
	}
};

// The objects watched (the contact list drops the ones that went away).
extern std::list<WatchedObject> watchedObjects;

// An object watched (once); no longer watched.
void NeuroNet_Watch(Simple* object);
void NeuroNet_Unwatch(Simple* object);

// ---- Shared state -------------------------------------------------------

// Set while the room's camera moves (gf/RoomControl) or the story's neural
// net opens: the open main button window is not closed then (by the main
// buttons, by the exit dialog).
extern bool interfaceMoving;

// Set when the player respawns from the story's screen: the story star keeps
// its objectives over the neural net's next set-up.
extern bool keepStoryObjectives;

// The text buffers of the neural net's windows and the HUD (4096 characters
// each; neuroNetBufferSize holds the count).
extern int neuroNetBufferSize;
extern unsigned short neuroNetBuffer[4096];
extern unsigned short neuroNetText[4096];

// The buffers as the interface's wide text.
inline wchar_t* NeuroNet_Buffer()
{
	return reinterpret_cast<wchar_t*>(neuroNetBuffer);
}

inline wchar_t* NeuroNet_Text()
{
	return reinterpret_cast<wchar_t*>(neuroNetText);
}

#endif // LANCER_NN_NEURONET_H
