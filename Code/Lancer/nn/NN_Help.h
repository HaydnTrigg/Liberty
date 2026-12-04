#pragma once

#ifndef LANCER_NN_NN_HELP_H
#define LANCER_NN_NN_HELP_H

#include <x86math/3dMath.h>

#include "Interface/WinControl.h"

/*
 * nn/NN_Help.h
 *
 * The neural net's help window: the information of an object (the player's
 * target when it opens in space, an object the HUD picks): its name, type,
 * the base's trade, the mission's information. Also the base trade text the
 * nav map shows, and the solars missions create
 * (Universe\MissionCreatedSolars.ini).
 */

class RenderDisplayList;
class RichTextWin;
struct ButtonControl;
struct GameObject;
struct TextControl;

class NN_Help : public WinControl
{
public:
	// The window made: in space the player's target shown, docked the base's
	// names, infocard and trade.
	bool setup(Win3D* parent, MsgArg param) override;
	// 0xEF02 destroys the window.
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
	// The close button closes the neural net's windows.
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// An object's information shown.
	void show_object(GameObject* object);

	ButtonControl* closeButton;
	RichTextWin* text;						// the information
	TextControl* title;
};

// A base's trade appended to the display list: with ships its ships for
// sale, with goods its cheap commodities and its dear buyers, with
// equipment its equipment for sale.
void NN_Help_AppendBaseTrade(RenderDisplayList& list, unsigned int base, bool goods, bool equipment, bool ships);

// The position and infocard of the solar a mission creates for the base
// (false: none).
bool NN_Help_FindMissionSolar(unsigned int base, Vector& position, int& infocard);

#endif // LANCER_NN_NN_HELP_H
