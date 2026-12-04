#pragma once

#ifndef LANCER_INTERFACE_COLORS_H
#define LANCER_INTERFACE_COLORS_H

#include "cmn/RGBA.h"

/*
 * Interface/Colors.h
 *
 * The colours of the interface, the HUD and the neural net, and the blinking
 * of what is selected or under the mouse (with the blink clock of
 * Interface/Win3D.cpp: Win3D_GetBlink, Win3D_GetBlinkTime).
 * Interface/Colors.cpp defines them.
 */

extern RGBA colorLightBlueAlpha;	// 135, 195, 224, 192
extern RGBA colorLightBlue;			// 135, 195, 224
extern RGBA colorGreen;				// 59, 191, 29
extern RGBA colorRed;				// 191, 29, 29
extern RGBA colorYellow;			// 245, 234, 82
extern RGBA colorOrange;			// 255, 166, 38
extern RGBA colorPurple;			// 136, 0, 194
extern RGBA colorBlue;				// 72, 72, 224
extern RGBA colorGrey;				// 128, 128, 128
extern RGBA colorLightGreen;		// 168, 251, 197
extern RGBA colorLightBlue2;		// 135, 195, 224
extern RGBA colorPink;				// 255, 126, 253
extern RGBA colorWhite;				// 255, 255, 255
extern RGBA waypointColor;			// 206, 90, 255

// The colour of what blinks: light blue, to grey, to yellow and back.
RGBA BlinkColor();
// A colour blinking: to a grey of its own brightness (taken half way to
// yellow), to yellow and back.
RGBA BlinkColor(RGBA color);

#endif // LANCER_INTERFACE_COLORS_H
