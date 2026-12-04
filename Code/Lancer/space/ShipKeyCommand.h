#pragma once

#ifndef LANCER_SPACE_SHIPKEYCOMMAND_H
#define LANCER_SPACE_SHIPKEYCOMMAND_H

#include <x86math/3dMath.h>

/*
 * space/ShipKeyCommand.h
 *
 * A command of the cockpit's keys to the ship: the input of space makes it
 * from a window message, the view and the HUD look at it first
 * (Space_KeyCommand), the ship the view looks at carries it out
 * (EquippedObj::key_command, Ship::key_command).
 *
 * The events EquippedObj knows: 0x18 fire (target: the gun, 0 all; position:
 * where to), 0x19 activate (target: the equipment; subTarget: off, on,
 * toggle, alone of its type on, all of its type alike), 0x1C target the
 * object (target; subTarget: the sub-object).
 */

// An activation's subTarget (USER_ACTIVATE_ITEM).
enum ActivateMode
{
	ACTIVATE_OFF = 0,
	ACTIVATE_ON = 1,
	ACTIVATE_TOGGLE = 2,
	ACTIVATE_ALONE = 3,					// it on, the others of its type off
	ACTIVATE_ALL_ALIKE = 4				// every one of its type as it is
};

struct ShipKeyCommand
{
	int event = 0;
	unsigned int message = 0;			// the window message, its wParam and lParam
	unsigned int wParam = 0;
	unsigned int lParam = 0;
	unsigned int target = 0;
	int subTarget = 0;
	Vector position = Vector(0.0f, 0.0f, 0.0f);
	unsigned char modifiers = 0;		// shift 1, control 2
	// A byte of the key's / button's state (up 0x100, down 0x200, double click
	// 0x400, the button 1 / 2 / 4): the key's always 0, the button's the
	// button only.
	unsigned char inputState = 0;
	bool unknown26 = true;
};

#endif // LANCER_SPACE_SHIPKEYCOMMAND_H
